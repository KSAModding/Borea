using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Borea.Composition;
using Borea.Core.Game;
using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.ModLoaders;
using Borea.Core.Mods;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// Rates the loader version that starts the active instance against its game and offers a release
/// that fits, newer or for a kept build also older, on Home, before Play, on the instance page and
/// in the settings. Each recorded loader is rated too, for the instance page and the settings. Borea never updates a loader on its own, and
/// an update goes beside the installed versions, so it changes no other instance.
/// </summary>
public partial class MainViewModel
{
    private Task _loaderUpdateCheck = Task.CompletedTask;

    private int _loaderUpdateCheckGeneration;

    private IReadOnlyDictionary<string, LoaderUpdate> _loaderUpdates = new Dictionary<string, LoaderUpdate>(ModIds.Comparer);

    private string _loaderUpdateName = string.Empty;

    /// <summary>The kept build of the instance that the banners rate, which they name in place of the build of the settings. Null on the settings build.</summary>
    private string? _loaderUpdateKeptBuild;

    /// <summary>The instance that the banners rate, which the banner for a kept build names.</summary>
    private (Guid Id, string Name) _loaderUpdateInstance = (Guid.Empty, string.Empty);

    /// <summary>The current name of the rated instance, because a rename does not change the rating and starts no check.</summary>
    private string LoaderUpdateInstanceName => _activeInstanceEntity is { } active && active.InstanceId == _loaderUpdateInstance.Id
        ? active.Name
        : _loaderUpdateInstance.Name;

    private string? _dismissedLoaderUpdate;

    /// <summary>The pinned version of the active instance that is missing or does not support the game, or null.</summary>
    private PinnedLoaderProblem? _pinnedLoaderProblem;

    /// <summary>The active instance, its loader setting and its kept build when the last check started, so a change of any of them rates again.</summary>
    private (Guid? InstanceId, LoaderSetting? Setting, GameVersion? GameBuild) _loaderUpdateRated;

    private (Guid? InstanceId, LoaderSetting? Setting, GameVersion? GameBuild) ActiveLoaderRating =>
        (_activeInstanceEntity?.InstanceId, _activeInstanceEntity?.Loader, _activeInstanceEntity?.GameBuild);

    /// <summary>
    /// The update the Home banner shows for an active instance that chooses its version automatically: the version
    /// that starts it when it does not support the game, else an offer that its mods accept. Null shows no such banner.
    /// </summary>
    [ObservableProperty]
    private LoaderUpdate? _loaderUpdate;

    /// <summary>The banners hide while a setup task runs, because the task already shows its progress.</summary>
    public bool ShowUrgentLoaderUpdateBanner => !IsSetupBusy && (_pinnedLoaderProblem is not null || IsBroken(LoaderUpdate));

    public bool ShowLoaderUpdateBanner => !IsSetupBusy
        && _pinnedLoaderProblem is null
        && !IsBroken(LoaderUpdate)
        && LoaderUpdate is { InstalledVersion: not null, Offer: not null } update
        && !string.Equals(DismissKey(update), _dismissedLoaderUpdate ?? _appPreferences.DismissedLoaderUpdate, StringComparison.Ordinal);

    public string? LoaderUpdateBannerText => (_pinnedLoaderProblem, LoaderUpdate) switch
    {
        ({ IsIncompatible: true } pin, _) => Localization.FormatLoaderPinnedIncompatible(_loaderUpdateName, pin.Version.ToString(), pin.InstanceName, _loaderUpdateKeptBuild ?? InstalledVersionText ?? string.Empty),
        ({ } pin, _) => Localization.FormatLoaderPinnedMissing(_loaderUpdateName, pin.Version.ToString(), pin.InstanceName),
        (null, { InstalledVersion: { } installed, Offer: { } offer } update) when IsBroken(update) && _loaderUpdateKeptBuild is { } kept =>
            Localization.FormatLoaderUpdateUrgentKept(LoaderUpdateInstanceName, kept, _loaderUpdateName, installed.ToString(), offer.Version.ToString()),
        (null, { } update) when IsBroken(update) => LoaderIncompatibleText(_loaderUpdateName, update, _loaderUpdateKeptBuild),
        (null, { InstalledVersion: not null, Offer: { } offer }) => Localization.FormatLoaderUpdateAvailable(_loaderUpdateName, offer.Version.ToString()),
        _ => null,
    };

    public string? LoaderUpdateActionText => _pinnedLoaderProblem is { } pinned
        ? pinned.Install is { } install
            ? Localization.FormatLoaderInstallAction(_loaderUpdateName, install.Version.ToString())
            : Localization.LoaderChangeAction
        : LoaderUpdate is { Offer: { } release } update
            ? IsOlderOffer(release, update.InstalledVersion)
                ? Localization.FormatLoaderInstallAction(_loaderUpdateName, release.Version.ToString())
                : Localization.FormatLoaderUpdateAction(_loaderUpdateName, release.Version.ToString())
            : null;

    partial void OnLoaderUpdateChanged(LoaderUpdate? value) => RefreshLoaderUpdateText();

    partial void OnIsSetupBusyChanged(bool value) => RefreshLoaderUpdateText();

    /// <summary>True when the index says the installed release does not support the game, with or without a release to update to.</summary>
    private static bool IsBroken(LoaderUpdate? update) =>
        update is { InstalledCompatibility: GameCompatibility.Incompatible, InstalledVersion: not null };

    /// <summary>
    /// True when <paramref name="offer"/> is older than the installed version, which only a kept build asks for. It
    /// installs beside the installed version, so the texts say Install, not Update.
    /// </summary>
    internal static bool IsOlderOffer(ModVersionMetadata offer, ModVersion? installed) => installed is { } known && offer.Version < known;

    /// <summary>
    /// Why the installed release does not fit the game, and the next step: the
    /// release to update to, a KSA update, or no step yet.
    /// </summary>
    /// <param name="game">The build that the release was rated against. Null names the build of the settings.</param>
    internal string LoaderIncompatibleText(string loaderName, LoaderUpdate update, string? game = null)
    {
        var installed = update.InstalledVersion?.ToString() ?? string.Empty;
        game ??= InstalledVersionText ?? string.Empty;
        return update.Offer is { } offer
            ? Localization.FormatLoaderUpdateUrgent(loaderName, installed, game, offer.Version.ToString())
            : update.InstalledNeedsNewerGame
                ? Localization.FormatLoaderNeedsNewerGame(loaderName, installed, game)
                : Localization.FormatLoaderUpdateNone(loaderName, installed, game);
    }

    /// <summary>The kept build that <paramref name="instance"/> starts, for the texts that rate its loader, or null on the build of the settings.</summary>
    private string? KeptBuildTextOf(Instance instance) =>
        instance.GameBuild is { } kept ? _services?.InstanceGames.Resolve(instance).Version?.RawVersion ?? kept.ToString() : null;

    /// <summary>True when the mods of <paramref name="instance"/> accept <paramref name="version"/> of the loader, or do not ask for that loader.</summary>
    private static bool AcceptsLoader(Instance instance, string loaderId, ModVersion version) =>
        LoaderNeed.For(instance).Loaders.FirstOrDefault(loader => ModIds.Equals(loader.LoaderId, loaderId)) is not { } needed
        || needed.HasConflict
        || needed.Accepts(version);

    /// <summary>True while the game or an instance runs, when the loader folder is in use and a replace would fail halfway, and the game can still write a file that a share reads.</summary>
    internal bool IsGameRunning(BoreaServices services) =>
        services.IsGameProcessRunning() || Instances.Any(instance => services.Launcher.IsRunning(instance.InstanceId));

    private void RefreshLoaderUpdateText()
    {
        OnPropertyChanged(nameof(ShowUrgentLoaderUpdateBanner));
        OnPropertyChanged(nameof(ShowLoaderUpdateBanner));
        OnPropertyChanged(nameof(LoaderUpdateBannerText));
        OnPropertyChanged(nameof(LoaderUpdateActionText));
    }

    private static string DismissKey(LoaderUpdate update) => $"{update.LoaderId} {update.Offer?.Version}";

    /// <summary>What a launch of one instance skips the prompt for after "Play anyway", until the installed or the offered release changes.</summary>
    private static string PlayAnywayKey(Guid instanceId, LoaderUpdate update) => $"{instanceId} {update.LoaderId} {update.InstalledVersion} {update.Offer?.Version}";

    /// <summary>The last check's answer for one loader, or null before a check answered.</summary>
    internal LoaderUpdate? LoaderUpdateFor(string loaderId) => _loaderUpdates.GetValueOrDefault(loaderId);

    /// <summary>Runs in the background after the index or the game changed. A later check stops the earlier one.</summary>
    private void StartLoaderUpdateCheck()
    {
        _loaderUpdateCheck = Chain(_loaderUpdateCheck, RefreshLoaderUpdatesAsync(++_loaderUpdateCheckGeneration));
    }

    /// <summary>Completes when the loader update checks have finished.</summary>
    internal Task WhenLoaderUpdatesCheckedAsync() => _loaderUpdateCheck;

    private async Task RefreshLoaderUpdatesAsync(int generation)
    {
        if (_services is not { } services)
            return;

        // also a check that fails counts, so a reload without the index does not start the next one
        _loaderUpdateRated = ActiveLoaderRating;
        var found = new Dictionary<string, LoaderUpdate>(ModIds.Comparer);
        LoaderUpdate? shown = null;
        PinnedLoaderProblem? pinned = null;
        var name = string.Empty;
        string? keptBuild = null;
        var ratedInstance = (Guid.Empty, string.Empty);
        try
        {
            foreach (var (loaderId, installation) in services.Settings.LoaderInstallations.OrderBy(entry => entry.Key, ModIds.Comparer))
                found[loaderId] = await FindLoaderUpdateAsync(services, loaderId, installation);

            // Home's Play starts the active instance, so the banners rate it. Without one they rate an instance
            // with no mods and the Automatic setting, which every new instance starts with.
            var active = await services.Instances.GetActiveInstanceIdAsync() is { } activeId ? await services.Instances.GetByIdAsync(activeId) : null;
            var instance = active ?? new Instance(nameof(Instance), InstanceSource.Custom.Value);
            keptBuild = KeptBuildTextOf(instance);
            ratedInstance = (instance.InstanceId, instance.Name);
            var resolution = await ResolveLaunchLoaderAsync(services, instance);
            if (resolution.Version is { IsPinned: true } pin)
                pinned = PinnedLoaderProblemOf(instance, pin, resolution.Start);
            else if (resolution is { Start: { } start, Version: { } version })
                shown = await RateLoaderStartAsync(services, instance, version, start, found);

            if ((pinned?.LoaderId ?? shown?.LoaderId) is { } shownId)
                name = (await services.Mods.GetListingAsync(shownId))?.Name ?? shownId;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException or TaskCanceledException)
        {
            // without the index there is nothing to rate or to offer
        }

        if (generation != _loaderUpdateCheckGeneration || !ReferenceEquals(services, _services))
            return;

        _loaderUpdates = found;
        _loaderUpdateName = name;
        _loaderUpdateKeptBuild = keptBuild;
        _loaderUpdateInstance = ratedInstance;
        _pinnedLoaderProblem = pinned;
        LoaderUpdate = shown;
        RefreshLoaderUpdateText();

        // the page that is open rates its loader again, because the build or the index that it was rated against changed
        await LoadInstanceLoaderAsync();
    }

    /// <summary>The banners follow the active instance, so another active instance, a new loader setting or another kept build rates again.</summary>
    partial void OnActiveInstanceChanged(InstanceItem? value)
    {
        // the first check waits until the start has refreshed the index
        if (_loaderUpdateCheckGeneration > 0 && _loaderUpdateRated != ActiveLoaderRating)
            StartLoaderUpdateCheck();

        // a rename rates nothing again, but the banner for a kept build names the instance
        OnPropertyChanged(nameof(LoaderUpdateBannerText));
    }

    /// <summary>The Error banner for a pinned version that is missing or that the index rates incompatible with the game, else null.</summary>
    private static PinnedLoaderProblem? PinnedLoaderProblemOf(Instance instance, LoaderVersionResolution version, InstalledLoaderVersion? start)
    {
        if (instance.Loader.Version is not { } pin)
            return null;

        if (start is null)
            return new PinnedLoaderProblem(instance.InstanceId, instance.Name, version.LoaderId, pin, version.Missing, IsIncompatible: false);

        return version.StartCompatibility == GameCompatibility.Incompatible
            ? new PinnedLoaderProblem(instance.InstanceId, instance.Name, version.LoaderId, pin, Install: null, IsIncompatible: true)
            : null;
    }

    /// <summary>
    /// The update for the version that starts an Automatic instance, rated the way the update check rates a recorded
    /// loader, with an offer that the mods of the instance accept. Null when there is nothing to show.
    /// </summary>
    /// <param name="resolution">The version choice that <paramref name="start"/> comes from.</param>
    private static async Task<LoaderUpdate?> RateLoaderStartAsync(BoreaServices services, Instance instance, LoaderVersionResolution resolution, InstalledLoaderVersion start, IReadOnlyDictionary<string, LoaderUpdate> recorded)
    {
        var loaderId = start.LoaderId;

        // the check of the recorded folder reads a version that the settings do not know from its files
        var version = start.Version ?? (start.IsRecorded ? recorded.GetValueOrDefault(loaderId)?.InstalledVersion : null);
        var need = LoaderNeed.For(instance).Loaders.FirstOrDefault(loader => ModIds.Equals(loader.LoaderId, loaderId));
        var update = await LoaderUpdate.FindAsync(
            services.Mods,
            services.Settings.ReleaseChannel,
            loaderId,
            new LoaderInstallation(start.DirectoryPath, version, start.RawVersion, start.IsAdopted),
            services.InstanceGames.Resolve(instance).Version?.Version,
            need: need);

        // A KSA update does not change a kept build, so the banner offers what Play offers, also an older release. It
        // never offers the version that it rates, which the index offers when Borea knows it only from the files.
        if (instance.GameBuild is not null)
        {
            var offer = resolution.Offer is { } fitting && (IsBroken(update) || version is not { } known || fitting.Version > known) ? fitting : null;
            update = update with { Offer = offer, InstalledNeedsNewerGame = false };
        }

        return IsBroken(update) || update is { InstalledVersion: not null, Offer: not null } ? update : null;
    }

    /// <summary>
    /// The version that starts an instance on a kept build, rated against that build before a launch, or null when
    /// there is nothing to show or no index to read.
    /// </summary>
    private async Task<LoaderUpdate?> RateKeptLoaderStartAsync(BoreaServices services, Instance instance, LoaderVersionResolution resolution, InstalledLoaderVersion start)
    {
        try
        {
            return await RateLoaderStartAsync(services, instance, resolution, start, _loaderUpdates);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException or TaskCanceledException)
        {
            // without the index there is nothing to rate, so the launch asks nothing, the same as before the update check answered
            return null;
        }
    }

    /// <summary>
    /// The update for one loader. A recorded loader whose version is unknown is
    /// read from its files first, and the settings stay as they are.
    /// </summary>
    private static async Task<LoaderUpdate> FindLoaderUpdateAsync(BoreaServices services, string loaderId, LoaderInstallation? installation)
    {
        if (installation is { Version: null } unknown && await InspectLoaderAsync(services, loaderId, unknown.DirectoryPath) is { Version: { } read })
            installation = new LoaderInstallation(unknown.DirectoryPath, read, unknown.RawVersion, unknown.IsAdopted);

        return await LoaderUpdate.FindAsync(services.Mods, services.Settings.ReleaseChannel, loaderId, installation, services.InstalledVersion.GetInstalledVersion()?.Version);
    }

    /// <summary>The release that the files of a loader folder match, read the way <c>borea loader adopt</c> reads it. Null when the folder does not hold the loader.</summary>
    private static async Task<LoaderAdoptionResult?> InspectLoaderAsync(BoreaServices services, string loaderId, string directory)
    {
        try
        {
            if (await services.Mods.GetListingAsync(loaderId) is not { } listing)
                return null;

            // the history keeps a release whose download is gone, so an installed copy of it still gets its version
            var releases = await services.Mods.GetReleaseHistoryAsync(loaderId);
            return await services.LoaderAdopter.InspectAsync(listing, releases, directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>The action of the banner: install a missing pin, change a pin that does not fit, or update the version that starts.</summary>
    [RelayCommand]
    private Task UpdateLoaderAsync()
    {
        if (_pinnedLoaderProblem is { } pinned)
        {
            return pinned.Install is { } install
                ? UpdateLoaderToAsync(pinned.LoaderId, install)
                : ChangeLoaderOfAsync(pinned.InstanceId);
        }

        return LoaderUpdate is { Offer: { } offer } update
            ? UpdateLoaderToAsync(update.LoaderId, offer, update.InstalledVersion)
            : Task.CompletedTask;
    }

    [RelayCommand]
    private void DismissLoaderUpdateBanner()
    {
        if (LoaderUpdate is not { Offer: not null } update)
            return;

        var key = _dismissedLoaderUpdate = DismissKey(update);
        OnPropertyChanged(nameof(ShowLoaderUpdateBanner));
        QueuePreferenceSave(preferences => preferences.WithDismissedLoaderUpdate(key));
    }

    /// <summary>Why no loader can be installed now, or null.</summary>
    private string? LoaderInstallRefusal(BoreaServices services)
        => IsGameRunning(services) ? Localization.LoaderUpdateGameRunning
            : IsChangingLibraryFolder ? Localization.LibraryFolderBusy
            : null;

    /// <summary>
    /// Installs <paramref name="release"/> beside the installed versions of the loader,
    /// as the usual loader install task. False when it did not install.
    /// </summary>
    /// <param name="replaced">
    /// The version that the update replaces, or null for an install. Borea removes it after the install of a newer
    /// release when Borea created it and no instance starts it any more, so a player who only updates keeps one folder,
    /// as before. An older release, which a kept build can need, goes beside it.
    /// </param>
    internal async Task<bool> UpdateLoaderToAsync(string loaderId, ModVersionMetadata release, ModVersion? replaced = null)
    {
        if (_services is not { } services || IsSetupBusy)
            return false;

        if (LoaderInstallRefusal(services) is { } refusal)
        {
            SetupError = refusal;

            // an open modal shows the error itself
            if (!IsLoaderPromptOpen)
                ShowErrorToast(() => refusal);
            return false;
        }

        await RunSetupAsync(async current =>
        {
            var message = await InstallLoaderReleaseAsync(current, loaderId, release);

            // the removal runs inside the task, so the services that the task builds again already see it
            if (replaced is { } old && old < release.Version)
                await RemoveReplacedLoaderVersionAsync(current, loaderId, old, release.Version);
            return message;
        });

        // a failed task has its own toast, so this one is for what went wrong before or after it
        if (SetupError is { } error && !IsLoaderPromptOpen && Tasks.History.FirstOrDefault()?.FailureReason != error)
            ShowErrorToast(() => Localization.FormatToastInstallFailed($"{loaderId} {release.Version}"), error);

        // the version goes beside the others, and the record moves to it only by the record rule, so the store says whether it is there
        return SetupError is null
            && _services is { } installed
            && InstalledLoaderVersion.Find(await installed.LoaderVersions.ListAsync(), loaderId, release.Version) is not null;
    }

    /// <summary>
    /// Removes the version that an update replaced, when the new version is in place, Borea created the old folder,
    /// no instance starts it, and no game runs. Any failure keeps the folder, and the settings can remove it later.
    /// </summary>
    private async Task RemoveReplacedLoaderVersionAsync(BoreaServices services, string loaderId, ModVersion replaced, ModVersion updated)
    {
        try
        {
            var installed = await services.LoaderVersions.ListAsync();
            if (InstalledLoaderVersion.Find(installed, loaderId, updated) is null
                || InstalledLoaderVersion.Find(installed, loaderId, replaced) is not { IsAdopted: false } old
                || IsGameRunning(services))
            {
                return;
            }

            // the same rule as the launch decides which version each instance starts
            var uses = await LoaderVersionUse.UsedByAsync(
                await services.Instances.GetAllAsync(),
                installed,
                services.OfflineContentIndex,
                services.ContentIndex,
                await HeldLoaderReleasesAsync(services),
                services.Settings.ReleaseChannel,
                instance => services.InstanceGames.Resolve(instance).Version?.Version);
            if (uses.Any(use => ReferenceEquals(use.Version, old) && use.IsUsed))
                return;

            var result = await services.LoaderUninstaller.UninstallVersionAsync(loaderId, replaced);
            services.Log.Write(result.DirectoryRemoved
                ? $"Removed {loaderId} {replaced} after the update to {updated}, because no instance starts it."
                : $"Kept {loaderId} {replaced} after the update to {updated}: {result.Failure}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            services.Log.Write($"Kept {loaderId} {replaced} after the update to {updated}, because it could not be removed.", exception);
        }
    }

    /// <summary>
    /// Drops the answer for a loader that was just installed, until the next check
    /// rates the new release. A check that is still running rated the old one, so its answer is dropped too.
    /// </summary>
    private void ForgetLoaderUpdate(string loaderId)
    {
        ++_loaderUpdateCheckGeneration;
        _loaderUpdates = _loaderUpdates.Where(entry => !ModIds.Equals(entry.Key, loaderId)).ToDictionary(entry => entry.Key, entry => entry.Value, ModIds.Comparer);
        if (_pinnedLoaderProblem is { } pinned && ModIds.Equals(pinned.LoaderId, loaderId))
        {
            _pinnedLoaderProblem = null;
            RefreshLoaderUpdateText();
        }

        if (LoaderUpdate is { } shown && ModIds.Equals(shown.LoaderId, loaderId))
            LoaderUpdate = null;
    }

    /// <summary>A pinned version of the active instance that the Home banner names.</summary>
    /// <param name="Install">The release that the banner installs, or null when Borea cannot install the pin or it is installed.</param>
    /// <param name="IsIncompatible">True when the pin is installed and the index rates it incompatible with the game.</param>
    private sealed record PinnedLoaderProblem(Guid InstanceId, string InstanceName, string LoaderId, ModVersion Version, ModVersionMetadata? Install, bool IsIncompatible);
}
