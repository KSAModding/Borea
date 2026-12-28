using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Borea.Core.Game;
using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.ModLoaders;
using Borea.Core.Mods;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// The Mod loader section of the instance page: the loader version that starts the instance, how the
/// instance chooses it, which versions the mods accept, and whether that version is installed.
/// </summary>
public partial class MainViewModel
{
    /// <summary>The section of the shown instance. Null until an instance is open.</summary>
    [ObservableProperty]
    private InstanceLoaderSection? _instanceLoader;

    /// <summary>What the launch would start for the shown instance, with the id of that instance. Null when no listings could be read.</summary>
    private (Guid InstanceId, InstanceLoaderResolution Resolution)? _instanceLoaderResolution;

    private int _instanceLoaderGeneration;

    /// <summary>The release that a Mod loader row installs, so a row that the page builds again during the install still shows it. Null while no row installs.</summary>
    private (string LoaderId, ModVersion Version)? _rowLoaderInstall;

    /// <summary>
    /// Chooses the loader version of the shown instance the way Play does, then builds the section again.
    /// A later call wins over an earlier one that is still reading.
    /// </summary>
    private async Task LoadInstanceLoaderAsync()
    {
        var generation = ++_instanceLoaderGeneration;
        (Guid, InstanceLoaderResolution)? found = null;
        if (_services is { } services && _selectedInstanceEntity is { } instance)
        {
            try
            {
                found = (instance.InstanceId, await ResolveLaunchLoaderAsync(services, instance));
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or HttpRequestException or TaskCanceledException)
            {
                // without listings the section shows only what the mods ask for, and Play says why it cannot start
            }
        }

        if (generation != _instanceLoaderGeneration)
            return;

        _instanceLoaderResolution = found;
        RefreshInstanceLoader();
    }

    private void RefreshInstanceLoader()
    {
        if (_services is not { } services || _selectedInstanceEntity is not { } instance)
        {
            InstanceLoader = null;
            return;
        }

        var need = LoaderNeed.For(instance);
        var names = _content.ToDictionary(item => item.ModId, item => item.Name, ModIds.Comparer);
        var resolution = _instanceLoaderResolution is { } found && found.InstanceId == instance.InstanceId ? found.Resolution : null;
        var keptBuildMissing = SelectedInstance is { } shown && shown.InstanceId == instance.InstanceId && shown.GameBuildProblem != KeptBuildProblem.None;
        var rows = new List<InstanceLoaderRow>();

        // the loader that starts the instance comes first, also when no mod needs it or it is not installed yet
        if (resolution?.Version is { } version)
            rows.Add(Row(version.LoaderId, version));

        // the other loaders the mods name, which this launch does not start
        foreach (var loader in need.Loaders.Where(loader => !ModIds.Equals(loader.LoaderId, resolution?.Version?.LoaderId)))
            rows.Add(Row(loader.LoaderId, version: null));

        InstanceLoader = new InstanceLoaderSection(this, need, rows);

        InstanceLoaderRow Row(string loaderId, LoaderVersionResolution? version) => new(
            this,
            loaderId,
            need.Loaders.FirstOrDefault(loader => ModIds.Equals(loader.LoaderId, loaderId)),
            _listings.FirstOrDefault(listing => listing.Type == ContentType.ModLoader && ModIds.Equals(listing.ModId, loaderId)),
            services.Settings.LoaderInstallations.FirstOrDefault(entry => ModIds.Equals(entry.Key, loaderId)).Value,
            LoaderUpdateFor(loaderId),
            id => names.TryGetValue(id, out var name) ? name : id,
            version,
            instance.Loader,
            KeptBuildTextOf(instance),
            keptBuildMissing);
    }

    /// <summary>"0.4.5 to 0.8.0" or "0.4.5 or newer", the versions one mod accepts.</summary>
    internal string LoaderBoundsText(ModVersion min, ModVersion? max) => max is { } upper
        ? Localization.FormatInstanceLoaderBoundsRange(min.ToString(), upper.ToString())
        : Localization.FormatInstanceLoaderBoundsMinimum(min.ToString());

    /// <summary>
    /// Installs one release of a loader beside the installed versions, as the usual loader install task, and tells the
    /// player when it fails. False when it did not install.
    /// </summary>
    /// <param name="replaced">The version that an update replaces, which Borea removes when no instance starts it, or null for an install.</param>
    internal async Task<bool> InstallLoaderVersionAsync(string loaderId, ModVersionMetadata release, ModVersion? replaced = null)
    {
        if (await UpdateLoaderToAsync(loaderId, release, replaced))
            return true;

        // the modal shows the error itself, a row has no place for it, and a running game already got its toast from the update
        if (SetupError is { } error && error != Localization.LoaderUpdateGameRunning && !IsLoaderSettingModalOpen && !IsLoaderPromptOpen)
            ShowErrorToast(() => Localization.FormatToastInstallFailed($"{loaderId} {release.Version}"), error);
        return false;
    }

    partial void OnSetupProgressChanged(double value) => RefreshLoaderRowProgress();

    partial void OnSetupProgressStatusChanged(string? value) => RefreshLoaderRowProgress();

    partial void OnSetupProgressDetailChanged(string? value) => RefreshLoaderRowProgress();

    partial void OnLoaderInstallRunChanged(InstallRun? value) => RefreshLoaderRowProgress();

    private void RefreshLoaderRowProgress()
    {
        foreach (var row in InstanceLoader?.Rows ?? [])
            row.RefreshProgress();
    }

    /// <summary>True while a Mod loader row installs <paramref name="release"/> of the loader.</summary>
    internal bool IsRowInstalling(string loaderId, ModVersionMetadata? release) =>
        _rowLoaderInstall is { } running && release is not null && ModIds.Equals(running.LoaderId, loaderId) && running.Version == release.Version;

    /// <summary>
    /// Installs <paramref name="release"/> for a Mod loader row, and the rows show the install until it ends. False when
    /// it did not install.
    /// </summary>
    /// <param name="replaced">The version that an update replaces, or null for an install.</param>
    internal async Task<bool> InstallLoaderFromRowAsync(string loaderId, ModVersionMetadata release, ModVersion? replaced)
    {
        _rowLoaderInstall = (loaderId, release.Version);
        RefreshInstanceLoader();
        try
        {
            return await InstallLoaderVersionAsync(loaderId, release, replaced);
        }
        finally
        {
            EndRowLoaderInstall();
        }
    }

    /// <summary>
    /// The rows no longer show an install. The end of the run calls it before the pages load again, because without a
    /// run the progress would look as if the install starts anew.
    /// </summary>
    private void EndRowLoaderInstall()
    {
        _rowLoaderInstall = null;
        RefreshInstanceLoader();
    }
}

/// <summary>The Mod loader section of one instance.</summary>
public sealed partial class InstanceLoaderSection
{
    private readonly MainViewModel _owner;
    private readonly LoaderNeed _need;

    public IReadOnlyList<InstanceLoaderRow> Rows { get; }

    public InstanceLoaderSection(MainViewModel owner, LoaderNeed need, IReadOnlyList<InstanceLoaderRow> rows)
    {
        _owner = owner;
        _need = need;
        Rows = rows;
    }

    public string Title => _owner.Localization.InstanceLoaderTitle;

    /// <summary>
    /// The line for an instance whose mods need no loader, when Borea could not read which loader starts it.
    /// Otherwise the row of that loader says it.
    /// </summary>
    public string? NoneText => _need.IsNone && Rows.Count == 0 ? _owner.Localization.InstanceLoaderNone : null;

    /// <summary>The line when the mods need more than one loader, which one launch cannot start.</summary>
    public string? DifferentText => _need.NeedsDifferentLoaders
        ? _owner.Localization.FormatInstanceLoaderDifferent(string.Join(", ", _need.Loaders.Select(loader => Rows.FirstOrDefault(row => row.IsFor(loader.LoaderId))?.Name ?? loader.LoaderId)))
        : null;

    /// <summary>Opens the modal that changes which loader version starts the instance.</summary>
    [RelayCommand]
    private Task ChangeAsync() => _owner.SelectedInstance is { } instance ? _owner.BeginEditLoaderSettingAsync(instance) : Task.CompletedTask;
}

public enum InstanceLoaderState
{
    /// <summary>Installed, in a version every mod accepts.</summary>
    Installed,

    /// <summary>Installed, and Borea does not know which version it is.</summary>
    VersionUnknown,

    /// <summary>Installed, in a release that the index says does not support the game.</summary>
    GameIncompatible,

    /// <summary>Installed, in a version outside what the mods accept.</summary>
    WrongVersion,

    /// <summary>Not installed.</summary>
    NotInstalled,

    /// <summary>The mods ask for versions that do not overlap.</summary>
    Conflict,

    /// <summary>The kept build of the instance is gone or holds another build, so Borea cannot rate the version.</summary>
    KeptBuildMissing,
}

/// <summary>
/// One loader of the instance. The first row is the loader version that starts it, chosen as Play chooses it.
/// Further rows are other loaders the mods name, which that launch does not start.
/// </summary>
public sealed partial class InstanceLoaderRow : ObservableObject, IInstallProgress
{
    private readonly MainViewModel _owner;
    private readonly string _loaderId;
    private readonly NeededLoader? _loader;
    private readonly DiscoverItem? _listing;
    private readonly Func<string, string> _nameOf;
    private readonly ModVersion? _version;
    private readonly ModVersionMetadata? _offer;
    private readonly ModVersionMetadata? _missing;
    private readonly LoaderUpdate? _update;
    private readonly LoaderVersionResolution? _resolution;
    private readonly LoaderSetting? _setting;
    private readonly string? _keptBuild;

    /// <summary>A row for a loader the mods need, rated from the recorded installation as the update check rates it.</summary>
    /// <param name="update">The last loader update check's answer for this loader, or null before it answered.</param>
    /// <param name="nameOf">The display name of a mod id, as its row on the page shows it.</param>
    public InstanceLoaderRow(MainViewModel owner, NeededLoader loader, DiscoverItem? listing, LoaderInstallation? installation, LoaderUpdate? update, Func<string, string> nameOf)
        : this(owner, loader.LoaderId, loader, listing, installation, update, nameOf, resolution: null, setting: null)
    {
    }

    /// <param name="loader">What the mods accept of this loader, or null when no mod needs it.</param>
    /// <param name="update">The last loader update check's answer for this loader, or null before it answered.</param>
    /// <param name="nameOf">The display name of a mod id, as its row on the page shows it.</param>
    /// <param name="resolution">The version that starts the instance, or null for a loader that this launch does not start.</param>
    /// <param name="setting">The loader setting of the instance, which names a pinned version also when it is not installed.</param>
    /// <param name="keptBuild">The kept build that <paramref name="resolution"/> was rated against, or null on the build of the settings.</param>
    /// <param name="keptBuildMissing">True when the kept build is not found, so no rating of this row is about the build that the instance starts on.</param>
    public InstanceLoaderRow(MainViewModel owner, string loaderId, NeededLoader? loader, DiscoverItem? listing, LoaderInstallation? installation, LoaderUpdate? update, Func<string, string> nameOf, LoaderVersionResolution? resolution, LoaderSetting? setting, string? keptBuild = null, bool keptBuildMissing = false)
    {
        _owner = owner;
        _loaderId = loaderId;
        _loader = loader;
        _listing = listing;
        _nameOf = nameOf;
        _resolution = resolution;
        _setting = setting;
        _keptBuild = keptBuild;
        Name = listing?.Name ?? loaderId;
        Icon = listing?.Icon;

        if (resolution is not null)
        {
            var start = resolution.Start;

            // the update check reads the version of a recorded folder from its files when the settings do not know it
            _version = start is null ? null : start.Version ?? (start.IsRecorded ? update?.InstalledVersion : null);
            State = StateOf(loader, start is not null, _version, resolution.StartCompatibility, keptBuildMissing);

            // the update check rated the recorded version against the build of the settings, so its answer explains only that one there
            _update = start is { IsRecorded: true } && update is not null && keptBuild is null
                ? update
                : new LoaderUpdate(loaderId, _version, resolution.StartCompatibility, resolution.Offer);
            if (State is not (InstanceLoaderState.Conflict or InstanceLoaderState.KeptBuildMissing))
            {
                _offer = start is null ? null : resolution.Offer;
                _missing = start is null ? resolution.Missing : null;
            }

            return;
        }

        _update = update;
        _version = installation is null ? null : installation.Version ?? update?.InstalledVersion;
        State = StateOf(loader, installation is not null, _version, update?.InstalledCompatibility ?? GameCompatibility.Unknown, keptBuildMissing);

        // like a mod row, an update shows in place when the mods accept the new release
        if (State is InstanceLoaderState.Installed or InstanceLoaderState.GameIncompatible && update?.Offer is { } offer && (loader is null || loader.Accepts(offer.Version)))
            _offer = offer;
    }

    public string Name { get; }

    public ListingImage? Icon { get; }

    /// <summary>True when this row is about <paramref name="loaderId"/>.</summary>
    internal bool IsFor(string loaderId) => ModIds.Equals(_loaderId, loaderId);

    /// <summary>Whether the row links to the loader's page, like a mod row does. A loader the index does not list has none.</summary>
    public bool CanOpen => _listing is not null;

    /// <summary>Why the row has no link, for the tooltip of its icon and name, the way a mod row says it. Null when it links.</summary>
    public string? NoPageText => CanOpen ? null : _owner.Localization.InstanceLoaderNotInIndex;

    /// <summary>Opens the loader's page with the way back to this instance, the way a mod row opens its page.</summary>
    [RelayCommand]
    private Task OpenAsync() => _listing is null ? Task.CompletedTask : _owner.OpenContentFromInstanceAsync(_listing);

    public InstanceLoaderState State { get; }

    /// <summary>True when the setting of the instance keeps an exact version of this loader.</summary>
    public bool IsPinned => _resolution?.IsPinned == true;

    /// <summary>
    /// "Automatic: 0.4.8", the version that the instance starts or would start once it is installed, or "Pinned at 0.4.7".
    /// Null on a row that does not start the instance, and when Automatic has no version to name.
    /// </summary>
    public string? ModeText
    {
        get
        {
            if (_resolution is null)
                return null;

            if (_resolution.IsPinned)
            {
                var pinned = _setting?.Version ?? _version ?? _resolution.Missing?.Version;
                return pinned is { } version ? _owner.Localization.FormatInstanceLoaderPinned(version.ToString()) : null;
            }

            return (_version ?? _missing?.Version) is { } automatic ? _owner.Localization.FormatInstanceLoaderAutomatic(automatic.ToString()) : null;
        }
    }

    /// <summary>
    /// "Needs 0.4.5 or newer", or "Needs 0.4.5 to 0.8.0". On a conflict the combined bounds hold no version,
    /// so the line names what each mod asks for instead. Null when no mod needs the loader.
    /// </summary>
    public string? RangeText => _loader is not { } loader
        ? null
        : IsConflict
            ? string.Join("; ", loader.Requirements.Select(requirement =>
                _owner.Localization.FormatInstanceLoaderModNeeds(_nameOf(requirement.ModId), _owner.LoaderBoundsText(requirement.MinVersion, requirement.MaxVersion))))
            : loader.MaxVersion is { } max
                ? _owner.Localization.FormatInstanceLoaderRange(loader.MinVersion.ToString(), max.ToString())
                : _owner.Localization.FormatInstanceLoaderMinimum(loader.MinVersion.ToString());

    /// <summary>The mods that need the loader. Null on a conflict, where the range line already names them, and when no mod needs it.</summary>
    public string? NeededByText => _loader is not { } loader || IsConflict
        ? null
        : _owner.Localization.FormatInstanceLoaderNeededBy(string.Join(", ", loader.NeededBy.Select(_nameOf)));

    /// <summary>
    /// The line for a loader that no mod needs. The instance still starts through it,
    /// because only a loader points the game at an instance.
    /// </summary>
    public string? NoneText => _loader is null ? _owner.Localization.InstanceLoaderNone : null;

    /// <summary>A short label, so the chip keeps the size of the other chips on the page.</summary>
    public string StatusText => State switch
    {
        InstanceLoaderState.Installed => _owner.Localization.FormatInstanceLoaderInstalled(_version!.Value.ToString()),
        InstanceLoaderState.VersionUnknown => _owner.Localization.InstanceLoaderVersionUnknown,
        InstanceLoaderState.GameIncompatible => _owner.Localization.FormatInstanceLoaderIncompatible(_version!.Value.ToString()),
        InstanceLoaderState.WrongVersion => _owner.Localization.FormatInstanceLoaderWrongVersion(_version!.Value.ToString()),
        InstanceLoaderState.NotInstalled => _owner.Localization.InstanceLoaderNotInstalled,
        InstanceLoaderState.KeptBuildMissing => _owner.Localization.CompatibilityUnknown,
        _ => _owner.Localization.InstanceLoaderConflictShort,
    };

    /// <summary>The sentence behind a short chip. Null where the chip says it all.</summary>
    public string? StatusToolTip => State switch
    {
        InstanceLoaderState.Conflict => _owner.Localization.InstanceLoaderConflict,
        InstanceLoaderState.GameIncompatible when _update is not null => _owner.LoaderIncompatibleText(Name, _update, _keptBuild),
        _ => null,
    };

    public bool IsInstalled => State == InstanceLoaderState.Installed;

    public bool IsWarning => State is InstanceLoaderState.WrongVersion or InstanceLoaderState.NotInstalled;

    public bool IsConflict => State == InstanceLoaderState.Conflict;

    /// <summary>A conflict or a release that does not support the game shows as a danger.</summary>
    public bool IsDanger => State is InstanceLoaderState.Conflict or InstanceLoaderState.GameIncompatible;

    /// <summary>
    /// "Update to 0.4.8" when a newer release that fits the game and the mods is offered, or "Install 0.4.6" for an
    /// older release that a kept build needs, which goes beside the installed one. Else null.
    /// </summary>
    public string? UpdateText => _offer is not { } offer
        ? null
        : MainViewModel.IsOlderOffer(offer, _version)
            ? _owner.Localization.FormatInstanceLoaderInstall(offer.Version.ToString())
            : _owner.Localization.FormatSetupUpdateLoader(offer.Version.ToString());

    /// <summary>The button hides while the row installs, because the progress takes its place.</summary>
    public bool CanUpdate => _offer is not null && !IsInstalling;

    /// <summary>"Install 0.4.8" when the version that would start the instance is not installed and the index offers it, else null.</summary>
    public string? InstallText => _missing is { } missing ? _owner.Localization.FormatInstanceLoaderInstall(missing.Version.ToString()) : null;

    public bool CanInstall => _missing is not null && !IsInstalling;

    /// <summary>True while a row of this loader installs the release that this row offers, so the row shows the progress of the install.</summary>
    public bool IsInstalling => _owner.IsRowInstalling(_loaderId, _missing ?? _offer);

    /// <summary>
    /// "Installing MyLoader 0.4.7..." while this row installs, until the install reports its own progress text. A row
    /// offers either an update or a missing version, never both, so the text names the release that it installs.
    /// </summary>
    public string? InstallingText => IsInstalling && (_missing ?? _offer) is { } release
        ? _owner.Localization.FormatInstanceLoaderInstalling($"{Name} {release.Version}")
        : null;

    /// <summary>What the install of this row is doing, in the line under the name as on a mod row. Null while this row does not install.</summary>
    public string? ProgressStatus => IsInstalling ? _owner.SetupProgressStatus ?? InstallingText : null;

    /// <summary>The size and the time left of the download, beside <see cref="ProgressStatus"/>.</summary>
    public string? ProgressDetail => IsInstalling ? _owner.SetupProgressDetail : null;

    public double Progress => _owner.SetupProgress;

    public InstallRun? Run => _owner.LoaderInstallRun;

    /// <summary>Reads the install of the owner again.</summary>
    internal void RefreshProgress()
    {
        OnPropertyChanged(nameof(ProgressStatus));
        OnPropertyChanged(nameof(ProgressDetail));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(Run));
    }

    [RelayCommand]
    private async Task UpdateAsync()
    {
        if (_offer is { } offer)
            await _owner.InstallLoaderFromRowAsync(_loaderId, offer, _version);
    }

    [RelayCommand]
    private async Task InstallMissingAsync()
    {
        if (_missing is { } missing)
            await _owner.InstallLoaderFromRowAsync(_loaderId, missing, replaced: null);
    }

    private static InstanceLoaderState StateOf(NeededLoader? loader, bool isInstalled, ModVersion? version, GameCompatibility compatibility, bool keptBuildMissing = false)
    {
        if (loader?.HasConflict == true)
            return InstanceLoaderState.Conflict;
        if (keptBuildMissing)
            return InstanceLoaderState.KeptBuildMissing;
        if (!isInstalled)
            return InstanceLoaderState.NotInstalled;
        if (version is not { } known)
            return InstanceLoaderState.VersionUnknown;
        if (compatibility == GameCompatibility.Incompatible)
            return InstanceLoaderState.GameIncompatible;
        return loader is null || loader.Accepts(known) ? InstanceLoaderState.Installed : InstanceLoaderState.WrongVersion;
    }
}
