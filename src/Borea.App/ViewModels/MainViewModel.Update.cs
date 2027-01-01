using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Borea.App.Localization;
using Borea.Core.History;
using Borea.Core.Mods;
using Borea.Core.Planning;
using Borea.Core.Preferences;
using Borea.Core.Updates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// The notice that a newer Borea release exists, and its release notes. The release check runs at start,
/// and again when the update channel changes or the check is turned on.
/// </summary>
public partial class MainViewModel
{
    private Task _updateCheck = Task.CompletedTask;

    private int _updateCheckGeneration;

    /// <summary>Set when the latest check answered while a self-update ran, so a stopped update checks again.</summary>
    private bool _checkAfterSelfUpdate;

    /// <summary>
    /// Set when a stopped self-update could not put this build back. The banner then keeps the only
    /// instruction that repairs the folder, so later checks do not change it.
    /// </summary>
    private bool _selfUpdateRestoreFailed;

    private bool? _checkForUpdatesAtStart;

    private BoreaUpdateChannel? _updateChannel;

    private IReadOnlyList<BoreaUpdateChannelOption>? _updateChannelOptions;

    private IReadOnlyList<BoreaRelease> _releases = [];

    private ModVersion? _dismissedBoreaRelease;

    /// <summary>Whether this build may replace itself, read once when the check finds a release. Null while it is unknown.</summary>
    private SelfUpdateReadiness? _selfUpdateReadiness;

    /// <summary>
    /// Set while the new build takes the place of this one. A process that ends inside that step
    /// leaves the folder with no program file, so a close waits for it to end.
    /// </summary>
    private TaskCompletionSource? _selfUpdateInstall;

    /// <summary>Where the new build is started after the window closed. Null in the designer and in tests.</summary>
    internal PendingHandover? PendingHandover { get; init; }

    /// <summary>The newer release, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAvailableUpdate))]
    [NotifyPropertyChangedFor(nameof(AvailableUpdateVersion))]
    [NotifyPropertyChangedFor(nameof(AvailableUpdateText))]
    [NotifyPropertyChangedFor(nameof(AvailableUpdateUrl))]
    [NotifyPropertyChangedFor(nameof(ShowReleaseBanner))]
    [NotifyPropertyChangedFor(nameof(ReleaseBannerText))]
    [NotifyPropertyChangedFor(nameof(SelfUpdateActionText))]
    private BoreaRelease? _availableUpdate;

    /// <summary>Why the self-update stopped, or what is left to do after it. Null while there is nothing to say.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReleaseBannerText))]
    private string? _selfUpdateStatus;

    /// <summary>True from "Update now" until the update stopped or the new build is in place, also while the downloaded build waits for the restart.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelfUpdateActionText))]
    [NotifyPropertyChangedFor(nameof(ShowReleaseBanner))]
    private bool _isSelfUpdating;

    /// <summary>The downloaded build that waits for the restart, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowReleaseBanner))]
    [NotifyPropertyChangedFor(nameof(ReleaseBannerText))]
    [NotifyPropertyChangedFor(nameof(HasStagedSelfUpdate))]
    [NotifyPropertyChangedFor(nameof(SelfUpdateReadyText))]
    [NotifyPropertyChangedFor(nameof(IsSelfUpdateQuestionOpen))]
    [NotifyCanExecuteChangedFor(nameof(InstallSelfUpdateCommand))]
    private StagedSelfUpdate? _stagedSelfUpdate;

    /// <summary>Set when the player answered the question with "Later".</summary>
    private bool _isSelfUpdateLater;

    public bool HasStagedSelfUpdate => StagedSelfUpdate is not null;

    public string? SelfUpdateReadyText => StagedSelfUpdate is { } staged ? Localization.FormatSelfUpdateReady(staged.Version.ToString()) : null;

    /// <summary>Whether Borea asks to restart into the downloaded build. The question stays while that build takes the place of this one.</summary>
    public bool IsSelfUpdateQuestionOpen => HasStagedSelfUpdate && (IsInstallingSelfUpdate || (!_isSelfUpdateLater && CanInstallSelfUpdate()));

    public bool HasAvailableUpdate => AvailableUpdate is not null;

    public string? AvailableUpdateVersion => AvailableUpdate?.Version.ToString();

    public string? AvailableUpdateText => AvailableUpdate is null ? null : $"{Localization.UpdateAvailable} {AvailableUpdateVersion}";

    public string? AvailableUpdateUrl => AvailableUpdate?.PageUrl;

    /// <summary>The Home banner names the release, why this build cannot replace itself, and what the update came to.</summary>
    public string? ReleaseBannerText
    {
        get
        {
            if (SelfUpdateStatus is { } status)
                return status;

            if (SelfUpdateReadyText is { } ready)
                return ready;

            if (AvailableUpdateText is not { } text)
                return null;

            return _selfUpdateReadiness is { CanUpdate: false } block ? $"{text} {BlockText(block)}" : text;
        }
    }

    /// <summary>The "Update now" action of the Home banner, or null when this build cannot replace itself.</summary>
    public string? SelfUpdateActionText
        => AvailableUpdate is not null && !IsSelfUpdating && _selfUpdateReadiness is { CanUpdate: true } ? Localization.SelfUpdateNow : null;

    /// <summary>
    /// The Home banner shows until the player closes it, and it is back at the next start,
    /// because it holds the only "Update now". While the update downloads, its task takes the place of the banner.
    /// </summary>
    public bool ShowReleaseBanner => AvailableUpdate is { } release && !(_dismissedBoreaRelease >= release.Version) && (!IsSelfUpdating || HasStagedSelfUpdate);

    [ObservableProperty]
    private bool _isReleaseNotesOpen;

    /// <summary>The newer releases, newest first, and the installed one last.</summary>
    [ObservableProperty]
    private IReadOnlyList<BoreaReleaseNotesItem> _releaseNotes = [];

    /// <summary>Whether the release notes show only the installed version, as after an update and from the About settings.</summary>
    [ObservableProperty]
    private bool _isWhatsNew;

    private Task _releaseNotesAtStart = Task.CompletedTask;

    private bool _releaseNotesAtStartChecked;

    /// <summary>The switch in the General settings. Turning it on checks for a Borea release and a newer game build at once.</summary>
    public bool CheckForUpdatesAtStart
    {
        get => _checkForUpdatesAtStart ?? _appPreferences.CheckForUpdatesAtStart;
        set
        {
            if (value == CheckForUpdatesAtStart)
                return;

            _checkForUpdatesAtStart = value;
            OnPropertyChanged();
            QueuePreferenceSave(preferences => preferences.WithCheckForUpdatesAtStart(value));
            if (!value)
                return;

            CheckForUpdateAgain();
            StartGameBuildCheck();
        }
    }

    public IReadOnlyList<BoreaUpdateChannelOption> UpdateChannelOptions
        => _updateChannelOptions ??= Enum.GetValues<BoreaUpdateChannel>().Select(channel => new BoreaUpdateChannelOption(Localization, channel)).ToArray();

    private BoreaUpdateChannel UpdateChannel => _updateChannel ?? _appPreferences.UpdateChannel;

    /// <summary>The update channel in the General settings. A change checks the releases of the new channel at once.</summary>
    public BoreaUpdateChannelOption SelectedUpdateChannel
    {
        get => UpdateChannelOptions.First(option => option.Channel == UpdateChannel);
        set
        {
            if (value is null || value == SelectedUpdateChannel)
                return;

            _updateChannel = value.Channel;
            OnPropertyChanged();
            QueuePreferenceSave(preferences => preferences.WithUpdateChannel(value.Channel));
            CheckForUpdateAgain();
        }
    }

    /// <summary>Starts the release check once per start, in the background.</summary>
    private void StartUpdateCheck()
    {
        if (_updateCheckGeneration == 0)
            CheckForUpdateAgain();
    }

    /// <summary>Starts a release check in the background. Only the answer of the latest check is shown, whichever answers last.</summary>
    private void CheckForUpdateAgain()
    {
        _updateCheck = Chain(_updateCheck, CheckForUpdateAsync(++_updateCheckGeneration));
    }

    /// <summary>Completes when the release checks have finished.</summary>
    internal Task WhenUpdateCheckedAsync() => _updateCheck;

    private async Task CheckForUpdateAsync(int generation)
    {
        if (_services is not { } services || !CheckForUpdatesAtStart)
            return;

        try
        {
            var channel = UpdateChannel;
            var releases = await services.ReleaseCheck.GetReleasesAsync(channel);

            // A failed check answers with no release, so the releases of the last answer that this channel offers stay.
            if (releases.Count == 0)
                releases = _releases.Where(release => channel.Includes(release.Version)).ToList();

            var newest = releases.FirstOrDefault() is { } first && first.IsNewerThan(BoreaInformationalVersion) ? first : null;
            SelfUpdateReadiness? readiness = null;

            // The readiness reads files, so it is read here and not in the getters the banner binds to.
            if (newest is not null && _selfUpdateReadiness is null)
                readiness = await Task.Run(services.SelfUpdater.GetReadiness);

            if (generation != _updateCheckGeneration || _selfUpdateRestoreFailed)
                return;

            // A running self-update keeps the release it replaces this build with in the banner, and it checks again when it stops.
            if (IsSelfUpdating)
            {
                _checkAfterSelfUpdate = true;
                return;
            }

            _selfUpdateReadiness ??= readiness;
            _releases = releases;
            if (AvailableUpdate?.Version != newest?.Version)
                SelfUpdateStatus = null;

            AvailableUpdate = newest;
            OnPropertyChanged(nameof(SelfUpdateActionText));
            OnPropertyChanged(nameof(ReleaseBannerText));
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or ObjectDisposedException)
        {
            // a failed check shows nothing
        }
    }

    /// <summary>
    /// Downloads the release the banner offers, as one more install of the queue. The download is checked against
    /// the checksums of the same release and unpacked, and then Borea asks when it may restart.
    /// </summary>
    [RelayCommand]
    private async Task SelfUpdateAsync()
    {
        if (_services is null || IsSelfUpdating || AvailableUpdate is not { } release)
            return;

        SelfUpdateStatus = null;
        var readiness = Readiness();
        if (!readiness.CanUpdate)
        {
            SelfUpdateStatus = BlockText(readiness);
            return;
        }

        IsSelfUpdating = true;
        _isSelfUpdateLater = false;
        _selfUpdateRestoreFailed = false;
        var (_, end) = await RunInstallAsync(Installs.Of(InstallTarget.Borea), () => StartTask(TaskKind.BoreaUpdate, "Borea", version: release.Version.ToString()), async (services, run) =>
        {
            await _installQueue.EnterAsync(run);
            try
            {
                var staged = await run.InstallStop.RunAsync(
                    (reports, token) => services.SelfUpdater.StageAsync(release, new SelfUpdateReport(release.Version, reports), token),
                    run.Follow());

                // a stop that came after the download, from a window that closes
                run.InstallStop.Token.ThrowIfCancellationRequested();
                StagedSelfUpdate = staged;
                return InstallEnd.Done;
            }
            catch (SelfUpdateFailedException exception)
            {
                services.Log.Write("The self-update stopped.", exception);
                return InstallEnd.Failed(FailureText(exception, null));
            }
        });
        SelfUpdateStatus = end.Error;

        // after a cancel the banner offers the update again
        if (!HasStagedSelfUpdate)
            EndSelfUpdate();
    }

    /// <summary>The restart does not wait for other work, so it is offered once no task runs.</summary>
    private bool CanInstallSelfUpdate() => StagedSelfUpdate is not null && !Tasks.IsBusy;

    /// <summary>
    /// Replaces this build with the downloaded one. The new build takes the place of this one while the window
    /// stands, so the player reads what a failed step did, and it starts once that window has closed.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanInstallSelfUpdate))]
    private async Task InstallSelfUpdateAsync()
    {
        if (_services is not { } services || StagedSelfUpdate is not { } staged)
            return;

        // From here a close waits, because the folder holds no program file for a moment.
        _selfUpdateInstall = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RefreshSelfUpdateInstall();
        try
        {
            await Task.Run(staged.Install);
            if (PendingHandover is null)
            {
                SelfUpdateStatus = Localization.FormatSelfUpdateStartAgain(staged.Version.ToString());
                IsSelfUpdating = false;
                StagedSelfUpdate = null;
                return;
            }

            PendingHandover.Run = staged.HandOver;
            PendingHandover.Describe = failure => FailureText(failure, staged);

            // The window may go now, and it has to go before the new build starts, which reads the task history.
            await Tasks.WhenSavedAsync();
            EndSelfUpdateInstall();
            EndApp?.Invoke();
        }
        catch (SelfUpdateFailedException exception)
        {
            services.Log.Write("The self-update stopped.", exception);
            SelfUpdateStatus = FailureText(exception, staged);
            _selfUpdateRestoreFailed = exception.Reason == SelfUpdateFailure.Restore;
            StagedSelfUpdate = null;
            Tasks.End(StartTask(TaskKind.BoreaUpdate, "Borea", version: staged.Version.ToString()), TaskState.Failed, SelfUpdateStatus);
            EndSelfUpdate();
        }
        finally
        {
            EndSelfUpdateInstall();
        }
    }

    private bool CanPostponeSelfUpdate() => !IsInstallingSelfUpdate;

    /// <summary>Closes the question. The Home banner keeps the restart.</summary>
    [RelayCommand(CanExecute = nameof(CanPostponeSelfUpdate))]
    private void PostponeSelfUpdate()
    {
        _isSelfUpdateLater = true;
        RefreshSelfUpdateQuestion();
    }

    /// <summary>Shows the banner of a self-update that stopped or failed again, and the release that a check found meanwhile.</summary>
    private void EndSelfUpdate()
    {
        // a banner that was closed while the build waited comes back, because it says what happened
        _dismissedBoreaRelease = null;
        IsSelfUpdating = false;
        CheckForUpdateAfterSelfUpdate();
    }

    private void RefreshSelfUpdateQuestion()
    {
        OnPropertyChanged(nameof(IsSelfUpdateQuestionOpen));
        InstallSelfUpdateCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Checks again after a stopped self-update when the latest check answered while it ran, because that
    /// answer was not shown and the channel may have changed since the update started.
    /// </summary>
    private void CheckForUpdateAfterSelfUpdate()
    {
        if (!_checkAfterSelfUpdate || _selfUpdateRestoreFailed)
            return;

        _checkAfterSelfUpdate = false;
        CheckForUpdateAgain();
    }

    /// <summary>Whether the new build is taking the place of this one right now.</summary>
    internal bool IsInstallingSelfUpdate => _selfUpdateInstall is not null;

    /// <summary>Completes when the new build is in place, and at once while none is being put in place.</summary>
    internal Task WhenSelfUpdateInstalledAsync() => _selfUpdateInstall?.Task ?? Task.CompletedTask;

    /// <summary>Lets a close go on, because the new build is in place or the update stopped.</summary>
    private void EndSelfUpdateInstall()
    {
        var install = _selfUpdateInstall;
        _selfUpdateInstall = null;
        install?.TrySetResult();
        RefreshSelfUpdateInstall();
    }

    private void RefreshSelfUpdateInstall()
    {
        CloseNowCommand.NotifyCanExecuteChanged();
        PostponeSelfUpdateCommand.NotifyCanExecuteChanged();
        RefreshSelfUpdateQuestion();
    }

    /// <summary>
    /// Read once, because the answer is about this build and cannot change while it runs. The banner
    /// takes the value the update check read, so this only fills it in when the command runs first.
    /// </summary>
    private SelfUpdateReadiness Readiness()
        => _selfUpdateReadiness ??= _services?.SelfUpdater.GetReadiness() ?? new SelfUpdateReadiness(SelfUpdateBlock.NotAReleaseBuild);

    private string BlockText(SelfUpdateReadiness readiness) => readiness.Block switch
    {
        SelfUpdateBlock.PackageManaged when readiness.PackageManager is { } manager => Localization.FormatSelfUpdatePackageManaged(manager),
        SelfUpdateBlock.PackageManaged => Localization.SelfUpdatePackageManaged,
        SelfUpdateBlock.ReadOnlyLocation => Localization.SelfUpdateReadOnly,
        SelfUpdateBlock.UnsupportedPlatform => Localization.SelfUpdateUnsupportedPlatform,
        _ => Localization.SelfUpdateNotAReleaseBuild,
    };

    /// <summary>
    /// The failures up to the new build being in place. A new build that does not start is not one of
    /// them, because the window is gone by the time it is started, so that failure goes to the log.
    /// </summary>
    private string FailureText(SelfUpdateFailedException exception, StagedSelfUpdate? staged) => exception.Reason switch
    {
        SelfUpdateFailure.Blocked => BlockText(Readiness()),
        SelfUpdateFailure.NoArchive => Localization.SelfUpdateUnsupportedPlatform,
        SelfUpdateFailure.Download => Localization.SelfUpdateDownloadFailed,
        SelfUpdateFailure.Checksum => Localization.SelfUpdateChecksumFailed,
        SelfUpdateFailure.Unpack => Localization.SelfUpdateUnpackFailed,
        SelfUpdateFailure.Restore when staged is not null
            => Localization.FormatSelfUpdateRestoreFailed(Path.GetFileName(staged.ReplacedProgramPath), Path.GetFileName(staged.ProgramPath)),
        _ => Localization.SelfUpdateInstallFailed,
    };

    [RelayCommand]
    private void OpenReleaseNotes()
    {
        var notes = _releases
            .Where(release => release.IsNewerThan(BoreaInformationalVersion))
            .Select(release => new BoreaReleaseNotesItem(release.Version, release, isInstalled: false))
            .ToList();
        if (ModVersion.TryParse(BoreaInformationalVersion, out var running))
        {
            var installed = _releases.FirstOrDefault(release => release.Version.CompareTo(running) == 0);
            notes.Add(new BoreaReleaseNotesItem(running, installed, isInstalled: true));
        }

        ReleaseNotes = notes;
        IsWhatsNew = false;
        IsReleaseNotesOpen = true;
    }

    [RelayCommand]
    private void CloseReleaseNotes() => IsReleaseNotesOpen = false;

    /// <summary>
    /// Shows the notes of the installed version once, at the first start after an update. A new install
    /// only records its version, because the player has not used an older one. A start whose release check
    /// did not return the installed release records nothing, so the next start tries again.
    /// </summary>
    private void StartReleaseNotesAtStart()
    {
        if (_releaseNotesAtStartChecked)
            return;

        _releaseNotesAtStartChecked = true;
        if (!ModVersion.TryParse(BoreaInformationalVersion, out var running)
            || PreferencesLoadStatus is not (AppPreferencesLoadStatus.Loaded or AppPreferencesLoadStatus.NotFound))
        {
            return;
        }

        if (ModVersion.TryParse(_appPreferences.LastSeenBoreaVersion, out var seen) && seen >= running)
            return;

        // The first start records FirstStartedAt, so preferences without it come from a new install.
        if (_appPreferences.FirstStartedAt is null)
        {
            RecordSeenBoreaVersion(running);
            return;
        }

        _releaseNotesAtStart = ShowReleaseNotesAfterUpdateAsync(running);
    }

    /// <summary>Completes when the start has shown the notes of an update, or decided not to.</summary>
    internal Task WhenReleaseNotesAtStartShownAsync() => _releaseNotesAtStart;

    private async Task ShowReleaseNotesAfterUpdateAsync(ModVersion running)
    {
        await _updateCheck;
        if (InstalledRelease(_releases, running) is not { } installed)
            return;

        RecordSeenBoreaVersion(running);
        if (installed.Notes is not null)
            ShowInstalledReleaseNotes(running, installed);
    }

    private void RecordSeenBoreaVersion(ModVersion version)
    {
        var text = version.ToString();
        QueuePreferenceSave(preferences => preferences.WithLastSeenBoreaVersion(text));
    }

    /// <summary>
    /// The "What's new" action of the About settings. When the release check did not return the installed
    /// release, because it is off or the update channel does not offer that release, it asks once for every release.
    /// </summary>
    [RelayCommand]
    private async Task OpenWhatsNewAsync()
    {
        if (!ModVersion.TryParse(BoreaInformationalVersion, out var running))
            return;

        var installed = InstalledRelease(_releases, running);
        if (installed is null && _services is { } services)
        {
            try
            {
                installed = InstalledRelease(await services.ReleaseCheck.GetReleasesAsync(BoreaUpdateChannel.Dev), running);
            }
            catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or ObjectDisposedException)
            {
                // the window then says that the notes could not be loaded
            }
        }

        IsSettingsOpen = false;
        ShowInstalledReleaseNotes(running, installed);
    }

    private static BoreaRelease? InstalledRelease(IReadOnlyList<BoreaRelease> releases, ModVersion running)
        => releases.FirstOrDefault(release => release.Version.CompareTo(running) == 0);

    private void ShowInstalledReleaseNotes(ModVersion running, BoreaRelease? installed)
    {
        ReleaseNotes = [new BoreaReleaseNotesItem(running, installed, isInstalled: true)];
        IsWhatsNew = true;
        IsReleaseNotesOpen = true;
    }

    [RelayCommand]
    private void DismissReleaseBanner()
    {
        if (AvailableUpdate is not { } release)
            return;

        _dismissedBoreaRelease = release.Version;
        OnPropertyChanged(nameof(ShowReleaseBanner));
    }
}

/// <summary>Reports the steps of a self-update as those of an install, so that its task pauses, stops and shows like one.</summary>
internal sealed class SelfUpdateReport(ModVersion version, IProgress<InstallProgress>? progress) : IProgress<SelfUpdateProgress>
{
    public void Report(SelfUpdateProgress value) => progress?.Report(new InstallProgress(
        "Borea",
        version,
        value.Phase switch
        {
            SelfUpdatePhase.Downloading => InstallPhase.Downloading,
            SelfUpdatePhase.Unpacking => InstallPhase.Extracting,
            _ => InstallPhase.Finishing,
        },
        value.Phase == SelfUpdatePhase.Downloading ? new DownloadProgress(value.BytesDownloaded, value.TotalBytes, value.IsPaused) : null));
}

/// <summary>One Borea update channel, as the General settings name it.</summary>
public sealed class BoreaUpdateChannelOption : ObservableObject
{
    private readonly LocalizationService _localization;

    public BoreaUpdateChannel Channel { get; }

    public string Text => Channel switch
    {
        BoreaUpdateChannel.Testing => _localization.UpdateChannelTesting,
        BoreaUpdateChannel.Dev => _localization.UpdateChannelDev,
        _ => _localization.UpdateChannelStable,
    };

    public BoreaUpdateChannelOption(LocalizationService localization, BoreaUpdateChannel channel)
    {
        _localization = localization;
        Channel = channel;
    }

    internal void RefreshText() => OnPropertyChanged(nameof(Text));
}

/// <summary>One Borea release in the release notes. The installed version shows even when the check did not return it.</summary>
public sealed class BoreaReleaseNotesItem : ObservableObject
{
    private readonly BoreaRelease? _release;

    public string Version { get; }

    public bool IsInstalled { get; }

    public bool IsPreRelease { get; }

    public string? Notes => _release?.Notes;

    public bool HasNoNotes => _release is not null && _release.Notes is null;

    /// <summary>Whether the release check did not return the installed release, so its notes are not known.</summary>
    public bool HasUnknownNotes => IsInstalled && _release is null;

    public string? PageUrl => IsInstalled ? null : _release?.PageUrl;

    public string? DateText => _release?.PublishedAt is { } at ? MainViewModel.DateText(at) : null;

    public BoreaReleaseNotesItem(ModVersion version, BoreaRelease? release, bool isInstalled)
    {
        _release = release;
        Version = version.ToString();
        IsInstalled = isInstalled;
        IsPreRelease = version.PreRelease is not null;
    }

    internal void RefreshText() => OnPropertyChanged(nameof(DateText));
}
