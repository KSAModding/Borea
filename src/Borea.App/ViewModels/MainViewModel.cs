using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Borea.App.Formatting;
using Borea.App.Localization;
using Borea.Composition;
using Borea.Core.Game;
using Borea.Core.Index;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.Core.Preferences;
using Borea.Core.Screenshots;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    /// <summary>
    /// The themes App.axaml defines. Borealis is the dark palette from the design in #8.
    /// </summary>
    internal static IReadOnlyCollection<string> BundledThemeNames { get; } = ["Borealis", "Light"];

    internal const string DefaultThemeName = "Borealis";

    private readonly IAppPreferencesRepository? _appPreferencesRepository;
    private BoreaServices? _services;
    private readonly Func<Task<BoreaServices>> _rebuildServices;
    private IInstanceRepository? _instances;
    private readonly SemaphoreSlim _preferenceSaveLock = new(1, 1);
    private AppPreferences _appPreferences;

    // the culture of the last language change, because the service raises the same event when the marks change
    private string _shownCultureName;

    public LocalizationService Localization { get; }

    public RegionalFormatService RegionalFormat { get; }

    /// <summary>The switch under the language. It shows every text that falls back to English as "** English text **".</summary>
    public bool MarkUntranslatedTexts
    {
        get => Localization.MarkUntranslatedTexts;
        set
        {
            if (value == MarkUntranslatedTexts)
                return;

            Localization.MarkUntranslatedTexts = value;
            OnPropertyChanged();
            QueuePreferenceSave(preferences => preferences.WithMarkUntranslatedTexts(value));
        }
    }

    public RegionalFormatOption SelectedRegionalFormat
    {
        get => RegionalFormat.SelectedFormat;
        set
        {
            if (value is null)
                return;

            RegionalFormat.SelectedFormat = value;
            OnPropertyChanged();
            QueuePreferenceSave(preferences => preferences.WithRegionalCultureName(RegionalFormat.SelectedCultureName));
        }
    }

    [ObservableProperty]
    private string? _preferenceSaveError;

    /// <summary>
    /// An exception no page expected. Shown at the bottom of the window until
    /// dismissed, instead of ending the process.
    /// </summary>
    [ObservableProperty]
    private string? _unexpectedError;

    [RelayCommand]
    private void DismissUnexpectedError() => UnexpectedError = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHomeSection))]
    private bool _currentWindowHome = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDiscoverSection))]
    private bool _currentWindowDiscover = false;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLibrarySection))]
    private bool _currentWindowLibrary = false;
    /// <summary>The task drawer opens over the current page, which stays as it is.</summary>
    [ObservableProperty]
    private bool _isTasksOpen;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLibrarySection))]
    private bool _currentWindowInstance = false;

    /// <summary>
    /// The library rail item stays lit on the instance page too, and on a
    /// content page opened from an instance.
    /// </summary>
    public bool IsLibrarySection => CurrentWindowLibrary || CurrentWindowInstance || IsContentFromInstance;

    /// <summary>
    /// The home rail item stays lit on a content page opened from a Home card.
    /// </summary>
    public bool IsHomeSection => CurrentWindowHome || IsContentFromHome;

    /// <summary>
    /// The discover rail item stays lit on a content, pack or listing page too,
    /// unless that content page belongs to Home or to an instance.
    /// </summary>
    public bool IsDiscoverSection => CurrentWindowDiscover || (CurrentWindowContent && !IsContentFromInstance && !IsContentFromHome) || CurrentWindowPack || CurrentWindowListing;
    [RelayCommand]
    public void SetMainWindowHome()
    {
        LeaveContentPage();
        LeavePackPage();
        HomeInstance = ActiveInstance;
        CurrentWindowHome = true;
        CurrentWindowDiscover = false;
        CurrentWindowLibrary = false;
        IsTasksOpen = false;
        CurrentWindowInstance = false;
        CurrentWindowContent = false;
        CurrentWindowPack = false;
    }
    [RelayCommand]
    public void SetMainWindowDiscover()
    {
        LeaveContentPage();
        UpdateIndexRefreshStatus();
        LeavePackPage();
        _ = EnsureDiscoverLoadedAsync();
        StartIndexCheck();
        CurrentWindowHome = false;
        CurrentWindowDiscover = true;
        CurrentWindowLibrary = false;
        IsTasksOpen = false;
        CurrentWindowInstance = false;
        CurrentWindowContent = false;
        CurrentWindowPack = false;
    }
    [RelayCommand]
    public void SetMainWindowLibrary()
    {
        LeaveContentPage();
        LeavePackPage();
        StartIndexCheck();
        CurrentWindowHome = false;
        CurrentWindowDiscover = false;
        CurrentWindowLibrary = true;
        IsTasksOpen = false;
        CurrentWindowInstance = false;
        CurrentWindowContent = false;
        CurrentWindowPack = false;
    }
    [RelayCommand]
    private void ToggleTasks() => IsTasksOpen = !IsTasksOpen;

    // the queue shows ages, which an opened drawer brings up to date
    partial void OnIsTasksOpenChanged(bool value)
    {
        if (value)
            Tasks.RefreshText();
    }

    [RelayCommand]
    private void CloseTasks() => IsTasksOpen = false;
    /// <summary>
    /// Settings open as a modal over the current page (modal: settings in #8).
    /// </summary>
    [RelayCommand]
    public void SetMainWindowSettings()
    {
        IsTasksOpen = false;
        IsSettingsOpen = true;

        // Settings open again on the tab they closed on, and an instance can have kept, cleared or gone since then
        _gameTabReopenRefresh = RefreshGameTabAfterBuildChangeAsync();
    }

    [RelayCommand]
    private void CloseSettings() => IsSettingsOpen = false;

    [ObservableProperty]
    private bool _isSettingsOpen;

    /// <summary>
    /// The installed build as KSA reports it, or null when no game directory is set
    /// or the version file could not be read.
    /// </summary>
    [ObservableProperty]
    private string? _installedVersionText;

    /// <summary>
    /// The row of the active instance, shared with the library list. Null when
    /// none is active.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveInstance), nameof(EnableActiveInstance), nameof(EnableHomeLaunch))]
    private InstanceItem? _activeInstance;

    public bool HasActiveInstance => ActiveInstance is not null;

    public bool EnableActiveInstance => ActiveInstance is not null && !IsLaunching;

    /// <summary>
    /// The row the Current Install card shows. Home takes the active instance when it
    /// is shown, so an instance switched off on the card stays there until the next visit.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHomeInstance))]
    [NotifyPropertyChangedFor(nameof(GameBuildKeepHintText))]
    [NotifyPropertyChangedFor(nameof(GameBuildKeepActionText))]
    private InstanceItem? _homeInstance;

    public bool HasHomeInstance => HomeInstance is not null;

    /// <summary>
    /// The mods of the content index with the most recent newest release,
    /// newest first.
    /// </summary>
    public ObservableCollection<RecentItem> RecentItems => _recentlyUpdated.Items;

    private readonly HomeGroup _recentlyUpdated;

    private readonly HomeGroup _newMods;

    private readonly HomeGroup _newVehicles;

    private readonly HomeGroup _mostDownloaded;

    /// <summary>The groups of tiles in the order Home shows them. A group without tiles stays hidden.</summary>
    public IReadOnlyList<HomeGroup> HomeGroups { get; }

    public ObservableCollection<InstanceItem> Instances { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameModalOpen), nameof(CanPickGameSettingsPreset), nameof(CanPickGameBuild))]
    private bool _isCreatingInstance;

    /// <summary>The row the name modal renames. Null while the modal creates an instance or is closed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameModalOpen), nameof(NameModalTitle), nameof(NameModalConfirmText))]
    private InstanceItem? _renamingInstance;

    /// <summary>The save or vehicle the name modal renames. Null while the modal is for an instance or closed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameModalOpen), nameof(NameModalTitle), nameof(NameModalConfirmText), nameof(NameModalPlaceholder), nameof(ShowsGameSaveNameRules))]
    private GameSaveItem? _renamingGameSave;

    /// <summary>Why the name modal asks for a rename before a share. Null when the player opened the rename.</summary>
    [ObservableProperty]
    private string? _gameSaveRenameReason;

    partial void OnRenamingGameSaveChanged(GameSaveItem? value)
    {
        if (value is null)
        {
            GameSaveRenameReason = null;
            _afterShareRename = null;
            _nameTheShareCannotKeep = null;
        }
    }

    /// <summary>The name the modal creates or renames an instance, a save or a vehicle with.</summary>
    [ObservableProperty]
    private string _modalInstanceName = string.Empty;

    public bool IsNameModalOpen => IsCreatingInstance || RenamingInstance is not null || RenamingGameSave is not null || NamingPackContent is not null;

    public string NameModalTitle => NamingPackContent is { } naming ? Localization.FormatPackContentNameTitle(naming.Name)
        : RenamingGameSave is { } save
        ? save.IsVehicle ? Localization.GameSaveRenameVehicleTitle : Localization.GameSaveRenameSaveTitle
        : RenamingInstance is not null ? Localization.ModalRenameInstanceTitle : IsImportingSharedProfile ? Localization.SharedProfileModalTitle : Localization.ModalCreateInstanceTitle;

    public string NameModalConfirmText => NamingPackContent is not null ? Localization.PackContentNameConfirm
        : _afterShareRename is not null ? Localization.GameSaveRenameContinue
        : RenamingInstance is null && RenamingGameSave is null ? Localization.LibraryCreate : Localization.LibrarySave;

    public string? NameModalPlaceholder => RenamingGameSave is null && NamingPackContent is null ? Localization.LibraryNewInstancePlaceholder : null;

    /// <summary>The row the delete modal asks about. Null while the modal is closed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeleteModalOpen), nameof(DeleteModalText), nameof(DeleteModalKeptBuildText), nameof(DeleteModalScreenshotsText), nameof(DeleteModalKeepScreenshotsTip))]
    private InstanceItem? _deletingInstance;

    public bool IsDeleteModalOpen => DeletingInstance is not null;

    public string? DeleteModalText => DeletingInstance is { } item ? Localization.FormatModalDeleteInstanceText(item.Name) : null;

    /// <summary>
    /// The copy of a build that only this instance keeps stays on the disk after the delete, so the modal names it and its size.
    /// It reads the rows of Settings, Game, which the open of the modal loads again.
    /// </summary>
    public string? DeleteModalKeptBuildText => DeletingInstance is { } item
        && LastKeptBuildOf(item) is { } build
        && KeptGameBuilds.FirstOrDefault(row => row.Version == build) is { IsGameFolderOfSettings: false } row
            ? Localization.FormatModalDeleteInstanceKeptBuild(build.ToString(), row.SizeText)
            : null;

    private GameVersion? LastKeptBuildOf(InstanceItem item)
        => item.Instance.GameBuild is { } build && !Instances.Any(other => other.InstanceId != item.InstanceId && other.Instance.GameBuild == build)
            ? build
            : null;

    /// <summary>
    /// Why the name modal or the launch arguments modal cannot save, as the repository reported it.
    /// </summary>
    [ObservableProperty]
    private string? _instanceError;

    public IReadOnlyList<string> ThemeNames { get; } = BundledThemeNames.ToArray();

    [ObservableProperty]
    private string _currentTheme = DefaultThemeName;

    public MainViewModel()
        : this(new LocalizationService())
    {
    }

    public MainViewModel(LocalizationService localization)
        : this(
            localization,
            new RegionalFormatService(localization),
            appPreferencesRepository: null,
            AppPreferences.Empty)
    {
    }

    public MainViewModel(
        LocalizationService localization,
        RegionalFormatService regionalFormat,
        IAppPreferencesRepository? appPreferencesRepository,
        AppPreferences appPreferences)
        : this(localization, regionalFormat, appPreferencesRepository, appPreferences, services: null)
    {
    }

    /// <param name="services">
    /// The composed services, or null in tests and the XAML previewer. Without
    /// them every page shows its empty state and actions do nothing.
    /// </param>
    public MainViewModel(
        LocalizationService localization,
        RegionalFormatService regionalFormat,
        IAppPreferencesRepository? appPreferencesRepository,
        AppPreferences appPreferences,
        BoreaServices? services)
        : this(localization, regionalFormat, appPreferencesRepository, appPreferences, services, rebuildServices: null)
    {
    }

    /// <param name="rebuildServices">
    /// Builds a fresh service graph after a settings change. Null builds from
    /// Borea's default root; tests pass their own root.
    /// </param>
    internal MainViewModel(
        LocalizationService localization,
        RegionalFormatService regionalFormat,
        IAppPreferencesRepository? appPreferencesRepository,
        AppPreferences appPreferences,
        BoreaServices? services,
        Func<Task<BoreaServices>>? rebuildServices)
    {
        _rebuildServices = rebuildServices ?? (() => BoreaServices.BuildAsync());
        Localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _shownCultureName = Localization.SelectedCultureName;
        RegionalFormat = regionalFormat ?? throw new ArgumentNullException(nameof(regionalFormat));
        _appPreferencesRepository = appPreferencesRepository;
        _appPreferences = appPreferences ?? throw new ArgumentNullException(nameof(appPreferences));
        _services = services;
        Tasks = new TaskRegistry(Localization, () => _services?.TaskHistory, () => _services?.Log, RetryTaskAsync);
        Toasts = new ToastService(this);
        Tasks.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TaskRegistry.IsBusy))
                RefreshSelfUpdateQuestion();
        };
        InstallCard = new InstallCard(Localization);
        _installQueue = new InstallQueue(InstallCard, Installs);
        _instances = services?.Instances;
        AttachGitHubSession(previous: null, services);
        _currentTheme = appPreferences.ResolveSelectedThemeName(BundledThemeNames, DefaultThemeName);
        _recentlyUpdated = new HomeGroup(this, () => Localization.HomeRecentlyUpdated, () => Localization.HomeDiscoverMods, ContentType.Mod, DiscoverSortOrder.RecentlyUpdated);
        _newMods = new HomeGroup(this, () => Localization.HomeNewMods, () => Localization.HomeDiscoverMods, ContentType.Mod, DiscoverSortOrder.RecentlyListed);
        _newVehicles = new HomeGroup(this, () => Localization.HomeNewVehicles, () => Localization.HomeDiscoverVehicles, ContentType.Vehicle, DiscoverSortOrder.RecentlyListed);
        _mostDownloaded = new HomeGroup(this, () => Localization.HomeMostDownloaded, () => Localization.HomeDiscoverMods, ContentType.Mod, DiscoverSortOrder.Popularity);
        HomeGroups = [_recentlyUpdated, _newMods, _newVehicles, _mostDownloaded];
        RegionalFormat.PropertyChanged += OnRegionalFormatChanged;
        Localization.PropertyChanged += OnLocalizationChanged;
    }

    /// <summary>
    /// Fills the Current Install card and the instance list. Safe to call
    /// without services; the views then show their empty states.
    /// </summary>
    public Task LoadAsync() => _startLoad = LoadStartAsync();

    private async Task LoadStartAsync()
    {
        _ = Tasks.LoadAsync();
        StartLinkRegistration();
        StartGitHubResume();
        StartUpdateCheck();
        StartReleaseNotesAtStart();
        StartBackupCleanup();
        RecordFirstStart();
        StartAnnouncementCheck();
        InstalledVersionText = _services?.InstalledVersion.GetInstalledVersion()?.RawVersion;

        // read before the instances and the build check, so the banner and the menu never offer a keep that is refused
        await RefreshGameFolderKeepRefusalAsync();
        StartGameBuildCheck();
        StartAhwooCheck();
        StartGameSettingsPresetLoad();
        await ReloadInstancesAsync();
        StartCrashCheck();
        await RefreshContentIndexAtStartAsync();
        StartLoaderUpdateCheck();
        await LoadHomeGroupsAsync();
        UpdateIndexRefreshStatus();
        RefreshGameSetup();
        await RefreshGameShapeAsync();
        await RefreshSharedProfileAsync();
        _ = ReleaseMemoryAfterStartAsync();
    }

    /// <summary>Gives back the memory of the start. The App sets it to a job that runs when the UI is idle, and a test leaves it null.</summary>
    internal Action? ReleaseMemory { get; set; }

    private static readonly TimeSpan MemoryReleaseGrace = TimeSpan.FromSeconds(10);

    private bool _memoryReleaseStarted;

    /// <summary>
    /// Runs once per process, after the last step of the first start. The index and the Home groups
    /// are done by then, and the grace period lets the icons of Home arrive, so the buffers they used are garbage
    /// when the collection runs. No later collection reaches them, because the large object heap is not collected
    /// again until the process allocates much more. A rebuild of the services loads the start again, and it
    /// does not release again. The release itself is queued at low priority by its owner, so input comes first.
    /// </summary>
    private async Task ReleaseMemoryAfterStartAsync()
    {
        if (ReleaseMemory is not { } release || _memoryReleaseStarted)
            return;

        _memoryReleaseStarted = true;
        await Task.Delay(MemoryReleaseGrace, Clock);
        release();
    }

    /// <summary>
    /// Reads the installed game again, for when a new KSA release was put in
    /// place while Borea stayed open (#169). The window calls it when it is
    /// activated. An unchanged version leaves every list as it is.
    /// </summary>
    internal async Task RefreshInstalledGameAsync()
    {
        if (_services is null)
            return;

        var installed = _services.InstalledVersion.GetInstalledVersion();
        if (string.Equals(installed?.RawVersion, InstalledVersionText, StringComparison.Ordinal))
            return;

        InstalledVersionText = installed?.RawVersion;

        // a KSA.dll that came or went changes whether the saved folder is the KSA folder
        RefreshGameSetup();

        // a new build is a new shape, so the assumptions are checked again
        await RefreshGameShapeAsync();

        // the new build in the same folder can be a Windows build that this system cannot start
        await RefreshGameFolderKeepRefusalAsync();

        // the content page shows the same rows, so its chip follows too
        await RefreshCompatibilityAsync();

        // a loader release can end before the new build, so it is rated again, on Home and in the settings
        StartLoaderUpdateCheck();
        await RefreshLoaderStateAsync();
    }

    /// <summary>Refreshes the content index once per start. Later refreshes go through the index check.</summary>
    private async Task RefreshContentIndexAtStartAsync()
    {
        if (_services is null || _indexRefreshed)
            return;

        // the same field the later checks use, so a Refresh click during the start joins this fetch
        _indexCheck = CheckContentIndexAsync(reloadPages: false);
        await _indexCheck;
        _indexRefreshed = true;
        StartContentUpdateCheck();
    }

    private bool _indexRefreshed;

    /// <summary>Two full rows of Home tiles in the widest page body.</summary>
    internal const int RecentItemCount = 14;

    /// <summary>
    /// Fills the Home groups from the cached content index, each in the order of
    /// the Discover sort it links to. Only a listing with a release in the saved
    /// channel gets a tile. A failure leaves the groups empty, and Home hides them.
    /// </summary>
    private async Task LoadHomeGroupsAsync()
    {
        if (_services is null)
            return;

        var mods = new List<HomeListing>();
        var vehicles = new List<HomeListing>();
        try
        {
            var snapshot = await _services.IndexSnapshots.GetSnapshotAsync();
            var entries = new Dictionary<string, ContentIndexListing>(ModIds.Comparer);
            foreach (var entry in snapshot.Listings.Concat(snapshot.Vehicles).Concat(snapshot.Saves))
                entries.TryAdd(entry.Id, entry);

            foreach (var listing in await _services.ContentIndex.GetAvailableModsAsync())
            {
                if (listing.Type != ContentType.Mod)
                    continue;

                var release = await _services.ContentIndex.GetLatestReleaseInChannelAsync(listing.ModId, _services.Settings.ReleaseChannel);
                if (release is not null)
                    mods.Add(new HomeListing(listing, entries.GetValueOrDefault(listing.ModId), release.ReleaseDate));
            }

            foreach (var listing in await _services.UserContent.GetAvailableAsync())
            {
                if (listing.Type != ContentType.Vehicle)
                    continue;

                var release = await _services.UserContent.GetLatestReleaseAsync(listing.ModId, _services.Settings.ReleaseChannel);
                if (release is not null)
                    vehicles.Add(new HomeListing(listing, entries.GetValueOrDefault(listing.ModId), release.ReleaseDate, release.Download.Sha256));
            }
        }
        catch (Exception exception) when (exception is System.Net.Http.HttpRequestException or IOException or InvalidOperationException or TaskCanceledException)
        {
            mods.Clear();
            vehicles.Clear();
        }

        Fill(_recentlyUpdated, mods
            .OrderByDescending(mod => mod.Released)
            .ThenBy(mod => mod.Listing.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(mod => new RecentItem(this, mod.Listing, mod.Released, IconFor(mod.Icon))));
        Fill(_newMods, NewestListed(mods));
        Fill(_newVehicles, NewestListed(vehicles));
        Fill(_mostDownloaded, mods
            .Where(mod => mod.Downloads > 0)
            .OrderByDescending(mod => mod.Downloads)
            .ThenBy(mod => mod.Listing.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(mod => RecentItem.Downloaded(this, mod.Listing, mod.Downloads!.Value, IconFor(mod.Icon))));
    }

    private IEnumerable<RecentItem> NewestListed(List<HomeListing> listings) => listings
        .Where(listing => listing.ListedAt is not null)
        .OrderByDescending(listing => listing.ListedAt)
        .ThenBy(listing => listing.Listing.Name, StringComparer.CurrentCultureIgnoreCase)
        .Select(listing => RecentItem.Listed(this, listing.Listing, listing.ListedAt!.Value, IconFor(listing.Icon), StoredStillPath(listing), listing.VehicleSha256));

    /// <summary>The still that Discover stored for a vehicle without an icon, so its Home tile shows the same picture as its Discover row.</summary>
    private string? StoredStillPath(HomeListing listing) =>
        _services is { } services && listing is { Icon: null, VehicleSha256: not null } && listing.Listing.Type == ContentType.Vehicle
            ? services.PreviewThumbnails.TryGetPath(listing.VehicleSha256, PreviewStillBuild(services))
            : null;

    private static void Fill(HomeGroup group, IEnumerable<RecentItem> items)
    {
        group.Items.Clear();
        foreach (var item in items.Take(RecentItemCount))
            group.Items.Add(item);
    }

    private readonly record struct HomeListing(ModMetadata Listing, ContentIndexListing? Entry, DateTimeOffset Released, string? VehicleSha256 = null)
    {
        public IconImage? Icon => Entry?.Images?.Icon;

        public DateTimeOffset? ListedAt => Entry?.ListedAt;

        public long? Downloads => Entry?.Downloads?.Total;
    }

    /// <summary>
    /// Opens a Home card on the content page. It uses the Discover row of the
    /// same listing when Discover has one, so both pages show the same row.
    /// </summary>
    internal async Task OpenRecentAsync(RecentItem item)
    {
        await EnsureDiscoverLoadedAsync();
        var row = _listings.FirstOrDefault(listing => ModIds.Equals(listing.ModId, item.ModId) && listing.Source == item.Listing.Source)
            ?? new DiscoverItem(this, item.Listing);
        await OpenContentAsync(row, PageOrigin.Home);
    }

    /// <summary>The active instance as last read, for what the Discover rows can remove.</summary>
    private Instance? _activeInstanceEntity;

    private async Task ReloadInstancesAsync()
    {
        if (_instances is null)
            return;

        var activeId = await _instances.GetActiveInstanceIdAsync();
        var all = await _instances.GetAllAsync();
        var rows = new List<InstanceItem>();
        foreach (var instance in all)
        {
            var content = await InstalledContentOfAsync(instance.InstanceId);
            // the active instance shows the state of the mods a vehicle or save page needs
            IReadOnlyList<string> inactive = content.Count == 0 && instance.InstanceId != activeId ? [] : await InactiveModIdsAsync(instance.InstanceId);
            rows.Add(new InstanceItem(this, instance, instance.InstanceId == activeId, await LastPlayedAsync(instance), content, inactive));
        }

        Instances.Clear();
        foreach (var row in Sorted(rows))
            Instances.Add(row);
        RefreshOtherInstances();
        if (CurrentWindowLibrary)
            StartAnyScreenshotCheck();
        _activeInstanceEntity = all.FirstOrDefault(instance => instance.InstanceId == activeId);
        var activeGame = _services is null || _activeInstanceEntity is null ? null : _services.InstanceGames.Resolve(_activeInstanceEntity);

        // the link of the launch line follows its instance to the new row, and a deleted instance takes the line with it
        if (LaunchGameBuildMissingItem is { } linked)
        {
            LaunchGameBuildMissingItem = Instances.FirstOrDefault(instance => instance.InstanceId == linked.InstanceId);
            if (LaunchGameBuildMissingItem is null)
            {
                ClearLaunchFailure();
                LaunchMessage = null;
            }
        }

        ActiveInstance = Instances.FirstOrDefault(instance => instance.IsActive);
        if (ActiveInstance is not null && activeGame is not null)
            ActiveInstance.GameBuildProblem = activeGame.Problem;
        var kept = CurrentWindowHome ? Instances.FirstOrDefault(instance => instance.InstanceId == HomeInstance?.InstanceId) : null;
        HomeInstance = kept ?? ActiveInstance;
        RefreshInstanceHint();
        OnPropertyChanged(nameof(CanActOnSelectedContent));
        RefreshInstalledFlags();
        OnPropertyChanged(nameof(InstalledInText));
        RefreshVehiclePreviewWhenTargetChanged();
        RefreshPreviewStills();
        OnPropertyChanged(nameof(ContentShareHostText));
        if (CurrentWindowListing)
            await ListingEditor.ReloadEmptyShareChooseAsync();

        // the chips follow the build, the mods and the loader setting of the active instance, so they are checked again only when one of them changes
        var game = _services is null ? null : GameVersionOf(_services, activeGame);
        if (game != _compatibilityGame || LoaderInputsOf(_activeInstanceEntity) != _compatibilityLoaderInputs)
            await RefreshCompatibilityAsync(game);

        // the instance page shows fresh rows after a change; any other page
        // stays where the user is instead of jumping to that instance
        if (SelectedInstance is not null)
        {
            var stillThere = Instances.FirstOrDefault(instance => instance.InstanceId == SelectedInstance.InstanceId);
            if (!CurrentWindowInstance)
            {
                SelectedInstance = stillThere;
            }
            else if (stillThere is null)
            {
                SetMainWindowLibrary();
            }
            else
            {
                // opening the page checks the updates of the active instance too
                await OpenInstanceAsync(stillThere);
                return;
            }
        }

        StartContentUpdateCheck();
    }

    internal string? DescribeSource(InstanceSource? source) => source switch
    {
        InstanceSource.FromModPack pack => pack.ModPackId,
        InstanceSource.Custom => Localization.HomeInstanceSourceCustom,
        _ => null,
    };

    /// <summary>
    /// How long ago <paramref name="at"/> was, such as "3 days ago". The design
    /// in #8 shows an age wherever it shows when something was released.
    /// </summary>
    internal string AgeText(DateTimeOffset at) => Localization.FormatTimeAgo(DateTimeOffset.UtcNow - at);

    /// <summary>The short form of <see cref="AgeText"/>, such as "3d ago", for an age that is not part of a sentence.</summary>
    internal string ShortAgeText(DateTimeOffset at) => Localization.FormatTimeAgoShort(DateTimeOffset.UtcNow - at);

    /// <summary>The date in the regional format the user chose, for the tooltip of an age.</summary>
    internal static string DateText(DateTimeOffset at) => at.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    internal static string DateTimeText(DateTimeOffset at) => at.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    /// <summary>">= min" or "min - max", as the compatibility chip shows it.</summary>
    internal static string GameBoundsText(string? gameMin, string? gameMax) => gameMax is null ? $">= {gameMin}" : $"{gameMin} - {gameMax}";

    /// <summary>Brings the rows into the given order in place, so a row that stays keeps its view and what the view shows.</summary>
    internal static void Arrange<T>(ObservableCollection<T> rows, IReadOnlyList<T> order)
    {
        var kept = order.ToHashSet();
        for (var index = rows.Count - 1; index >= 0; index--)
        {
            if (!kept.Contains(rows[index]))
                rows.RemoveAt(index);
        }

        for (var index = 0; index < order.Count; index++)
        {
            var current = rows.IndexOf(order[index]);
            if (current < 0)
                rows.Insert(index, order[index]);
            else if (current != index)
                rows.Move(current, index);
        }
    }

    /// <summary>
    /// Opens "modal: new instance" from #8.
    /// </summary>
    [RelayCommand]
    private void BeginCreateInstance()
    {
        InstanceError = null;
        ModalInstanceName = string.Empty;
        RenamingInstance = null;
        IsCreatingInstance = true;
        StartGameSettingsPresetLoad();
        StartGameBuildChoicesLoad();
    }

    internal void BeginRenameInstance(InstanceItem item)
    {
        InstanceError = null;
        ModalInstanceName = item.Name;
        IsCreatingInstance = false;
        RenamingInstance = item;
    }

    [RelayCommand]
    private void CancelNameModal()
    {
        ClearNameRequired();
        IsCreatingInstance = false;
        RenamingInstance = null;
        RenamingGameSave = null;
        NamingPackContent = null;
    }

    private string? _nameRequiredError;

    partial void OnModalInstanceNameChanged(string value) => ClearNameRequired();

    private void ShowNameRequired() => InstanceError = _nameRequiredError = Localization.ModalNameRequired;

    private void ClearNameRequired()
    {
        if (_nameRequiredError is not null && InstanceError == _nameRequiredError)
            InstanceError = null;

        _nameRequiredError = null;
    }

    [RelayCommand]
    private Task ConfirmNameModalAsync()
        => NamingPackContent is { } naming ? NamePackContentFromModalAsync(naming)
            : RenamingGameSave is { } save ? RenameGameSaveFromModalAsync(save) : RenamingInstance is { } item ? RenameFromModalAsync(item) : CreateInstanceAsync();

    [RelayCommand]
    private Task CreateInstanceAsync()
    {
        var name = ModalInstanceName.Trim();
        if (name.Length == 0)
        {
            ShowNameRequired();
            return Task.CompletedTask;
        }

        if (_newInstancePack is { } pack)
            return CreatePackInstanceAsync(pack, name);

        var settings = SelectedGameSettingsPreset?.Source ?? InstanceSettingsSource.FromGame.Value;
        var build = SelectedGameBuildChoice?.Build;
        return IsImportingSharedProfile ? ImportSharedProfileAsync(name) : RunModalInstanceOperationAsync(async instances =>
        {
            if (!await instances.IsNameAvailableAsync(name))
                throw new InvalidOperationException(Localization.ModalNameTaken);

            var instance = new Instance(name, InstanceSource.Custom.Value);
            instance.SetGameBuild(build);
            var created = await instances.CreateAsync(instance, InstanceOrigin.New, settings);
            // the instance is there, so the modal closes and the toast says it came without the settings
            if (created.SettingsError is { } settingsError)
            {
                ShowErrorToast(
                    () => settings is InstanceSettingsSource.FromPreset ? Localization.FormatToastPresetNotApplied(name) : Localization.FormatToastSettingsNotCopied(name),
                    settingsError);
            }

            ModalInstanceName = string.Empty;
            IsCreatingInstance = false;
        }, () => IsCreatingInstance, () => Localization.FormatToastCreateFailed(name));
    }

    /// <summary>Keeps the modal open with the error when the name is empty or the repository refuses it.</summary>
    private async Task RenameFromModalAsync(InstanceItem item)
    {
        var name = ModalInstanceName.Trim();
        if (name.Length == 0)
        {
            ShowNameRequired();
            return;
        }

        if (name != item.Name)
        {
            await RenameInstanceAsync(item, name);
            if (InstanceError is not null)
                return;
        }

        RenamingInstance = null;
    }

    internal Task ActivateInstanceAsync(Guid instanceId)
    {
        var name = InstanceName(instanceId);
        return RunInstanceOperationAsync(instances => instances.SetActiveInstanceAsync(instanceId), () => Localization.FormatToastActivateFailed(name));
    }

    internal Task DeactivateInstanceAsync()
    {
        if (ActiveInstance is not { } active)
            return Task.CompletedTask;

        return RunInstanceOperationAsync(instances => instances.ClearActiveInstanceAsync(), () => Localization.FormatToastDeactivateFailed(active.Name));
    }

    internal Task RenameInstanceAsync(InstanceItem item, string newName)
        => RunModalInstanceOperationAsync(
            instances => instances.RenameAsync(item.InstanceId, newName.Trim()),
            () => RenamingInstance == item,
            () => Localization.FormatToastRenameFailed(item.Name));

    internal void BeginDeleteInstance(InstanceItem item)
    {
        DeletingInstance = item;
        StartDeleteModalScreenshotsLoad(item);
        if (LastKeptBuildOf(item) is not null)
            _ = StartKeptGameBuildLoad();
    }

    [RelayCommand]
    private void CancelDeleteModal() => DeletingInstance = null;

    [RelayCommand]
    private async Task ConfirmDeleteModalAsync()
    {
        if (DeletingInstance is not { } item)
            return;

        // a cancel and a new open of the modal during the read start a new read, which only a new click confirms
        var load = _deleteModalScreenshotsLoad;
        await load;
        if (DeletingInstance != item || load != _deleteModalScreenshotsLoad)
            return;

        var kept = KeepScreenshotsOnDelete ? _deleteModalScreenshots : [];
        DeletingInstance = null;
        await DeleteInstanceAsync(item.InstanceId, kept);
    }

    private async Task DeleteInstanceAsync(Guid instanceId, IReadOnlyList<Screenshot> screenshotsToKeep)
    {
        var name = InstanceName(instanceId);
        ScreenshotCopyResult? kept = null;
        if (screenshotsToKeep.Count > 0 && _services is { } services)
        {
            kept = await TryKeepScreenshotsAsync(services.Screenshots, name, screenshotsToKeep);
            if (kept is null)
                return;
        }

        // a stopped install loads the page of its instance again, which would bring back the page of the deleted instance
        if (CurrentWindowInstance && SelectedInstance?.InstanceId == instanceId)
            SetMainWindowLibrary();

        // an install that still runs would fail once the instance is gone, and could leave a folder behind
        await StopInstallsAsync(run => run.TaskItem.InstanceId == instanceId);

        // a preview that closed can still read the mods of this instance
        await WhenVehiclePreviewReadsEndedAsync();
        if (await TryInstanceOperationAsync(instances => instances.DeleteAsync(instanceId)) is { } error)
            ShowErrorToast(() => Localization.FormatToastDeleteFailed(name), error);
        else if (kept is not null)
            ShowScreenshotsKeptToast(kept);
    }

    internal string InstanceName(Guid instanceId) => Instances.FirstOrDefault(instance => instance.InstanceId == instanceId)?.Name ?? instanceId.ToString();

    /// <summary>Opens the folder of the instance, and creates it when it does not exist yet.</summary>
    internal void OpenInstanceFolder(Guid instanceId)
    {
        if (_services is not { } services)
            return;

        var name = InstanceName(instanceId);
        OpenCreatingFolder(() => services.Paths.GetInstanceRoot(instanceId), () => name);
    }

    /// <summary>Finds the folder inside the error handling, because finding it can read the disk.</summary>
    private void OpenCreatingFolder(Func<string> findFolder, Func<string> name)
    {
        string? error;
        try
        {
            var folder = findFolder();
            Directory.CreateDirectory(folder);
            error = TryOpenWithSystem(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = exception.Message;
        }

        ShowOpenError(name, error);
    }

    private void ShowOpenError(Func<string> name, string? error)
    {
        if (error is not null)
            ShowErrorToast(() => Localization.FormatToastOpenFailed(name()), error);
    }

    private static string PathName(string path)
    {
        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return name.Length == 0 ? path : name;
    }

    /// <summary>
    /// Keeps the repository's message as <see cref="InstanceError"/> next to the field
    /// while the modal is open, and shows it as a toast when the modal was closed meanwhile.
    /// </summary>
    private async Task RunModalInstanceOperationAsync(Func<IInstanceRepository, Task> operation, Func<bool> isModalOpen, Func<string> failed)
    {
        var error = await TryInstanceOperationAsync(operation);
        if (error is null || isModalOpen())
            InstanceError = error;
        else
            ShowErrorToast(failed, error);
    }

    private async Task RunInstanceOperationAsync(Func<IInstanceRepository, Task> operation, Func<string> failed)
    {
        if (await TryInstanceOperationAsync(operation) is { } error)
            ShowErrorToast(failed, error);
    }

    /// <summary>
    /// Runs one repository call, then reloads the list so every row reflects
    /// the outcome. Returns the repository's message when the call failed.
    /// </summary>
    private async Task<string?> TryInstanceOperationAsync(Func<IInstanceRepository, Task> operation)
    {
        if (_instances is null)
            return null;

        using var libraryUse = TryUseLibrary();
        if (libraryUse is null)
            return Localization.LibraryFolderBusy;

        string? error = null;
        try
        {
            await operation(_instances);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            error = exception.Message;
        }

        await ReloadInstancesAsync();
        return error;
    }

    private Task _preferenceSaves = Task.CompletedTask;

    // The preferences with every change whose save failed, so the next save of any preference writes them too.
    private AppPreferences? _unsavedPreferences;

    /// <summary>
    /// Saves from a property change, which cannot await. The saves run one at a
    /// time behind <see cref="_preferenceSaveLock"/>.
    /// </summary>
    private void QueuePreferenceSave(Func<AppPreferences, AppPreferences> update)
        => _preferenceSaves = Task.WhenAll(_preferenceSaves, SavePreferencesAsync(update));

    /// <summary>
    /// Completes when every preference save queued so far has finished.
    /// </summary>
    internal Task WhenPreferencesSavedAsync() => _preferenceSaves;

    private async Task SavePreferencesAsync(Func<AppPreferences, AppPreferences> update)
    {
        if (_appPreferencesRepository is null)
            return;

        await _preferenceSaveLock.WaitAsync();
        AppPreferences? updatedPreferences = null;
        try
        {
            updatedPreferences = update(_unsavedPreferences ?? _appPreferences);
            if (SamePreferences(_appPreferences, updatedPreferences))
            {
                _unsavedPreferences = null;
                PreferenceSaveError = null;
                return;
            }

            await _appPreferencesRepository.SaveAsync(updatedPreferences, BundledThemeNames);
            _appPreferences = updatedPreferences;
            _unsavedPreferences = null;
            PreferenceSaveError = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _unsavedPreferences = updatedPreferences ?? _unsavedPreferences;
            PreferenceSaveError = Localization.FormatPreferenceSaveError(exception.Message);
        }
        finally
        {
            _preferenceSaveLock.Release();
        }
    }

    private static bool SamePreferences(AppPreferences left, AppPreferences right)
        => string.Equals(left.SelectedThemeName, right.SelectedThemeName, StringComparison.Ordinal)
            && string.Equals(left.RegionalCultureName, right.RegionalCultureName, StringComparison.Ordinal)
            && string.Equals(left.UiCultureName, right.UiCultureName, StringComparison.Ordinal)
            && left.MarkUntranslatedTexts == right.MarkUntranslatedTexts
            && left.CheckForUpdatesAtStart == right.CheckForUpdatesAtStart
            && left.UpdateChannel == right.UpdateChannel
            && left.ForeignFolderDeletionConfirmed == right.ForeignFolderDeletionConfirmed
            && left.LoadImagesFromAuthorHosts == right.LoadImagesFromAuthorHosts
            && left.HomeLaunch == right.HomeLaunch
            && left.DiscoverSortOrder == right.DiscoverSortOrder
            && left.SharedProfileBannerDismissed == right.SharedProfileBannerDismissed
            && left.DismissedGameRevision == right.DismissedGameRevision
            && left.FirstStartedAt == right.FirstStartedAt
            && left.FetchAnnouncements == right.FetchAnnouncements
            && left.OpenBoreaLinks == right.OpenBoreaLinks
            && left.BackupRetentionDays == right.BackupRetentionDays
            && left.DismissedUntestedGameRevision == right.DismissedUntestedGameRevision
            && left.StaySignedInToGitHub == right.StaySignedInToGitHub
            && string.Equals(left.DismissedLoaderUpdate, right.DismissedLoaderUpdate, StringComparison.Ordinal)
            && string.Equals(left.LastSeenBoreaVersion, right.LastSeenBoreaVersion, StringComparison.Ordinal)
            && left.WhenGameStarts == right.WhenGameStarts
            && left.ReopenAfterGame == right.ReopenAfterGame
            && left.DismissedAnnouncements.SequenceEqual(right.DismissedAnnouncements, StringComparer.Ordinal);

    private void OnRegionalFormatChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RegionalFormatService.SelectedFormat))
        {
            OnPropertyChanged(nameof(SelectedRegionalFormat));
            RefreshRowText();
            RefreshGameDataItems();
            RefreshGameSaveText();
            RefreshScreenshotText();
        }
    }

    /// <summary>
    /// The text of the Home cards, the instance, Discover and pack rows and the
    /// versions tables. Their ages, dates and download counts follow both the
    /// language and the regional format.
    /// </summary>
    private void RefreshRowText()
    {
        foreach (var instance in Instances)
            instance.RefreshText();
        foreach (var group in HomeGroups)
            group.RefreshText();
        foreach (var item in _listings)
            item.RefreshText();
        // a content page opened from a Home card can show a row that Discover does not hold
        if (SelectedContent is { } content && !_listings.Contains(content))
            content.RefreshText();
        foreach (var release in _contentReleases)
            release.RefreshText();
        LatestVersion?.RefreshText();
        foreach (var item in ReleaseNotes)
            item.RefreshText();
        foreach (var item in GamePatchNotes)
            item.RefreshText();
        OnPropertyChanged(nameof(AnnouncementDateText));
        RefreshContentManage();
        RefreshPackText();
        Tasks.RefreshText();
    }

    private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
    {
        // the service raises an empty name when the culture changes, so every
        // translated string on this model needs a refresh too.
        RefreshRowText();
        if (SelectedContent is { } content)
            FillLinks(ContentLinks, content.Links);
        if (SelectedPack is { } pack)
            FillLinks(PackLinks, pack.Links);
        // a row now carries its tag names in the new language and the search reads them,
        // so the rows that Discover and the pack list show are selected again
        ApplyDiscoverFilters();
        RefreshLibraryText();
        RefreshPlaytimeText();
        // the reasons a mod cannot be removed are translated text
        RefreshInstalledFlags();
        foreach (var option in ReleaseChannelOptions)
            option.RefreshText();
        foreach (var option in UpdateChannelOptions)
            option.RefreshText();
        foreach (var option in GameStartOptions)
            option.RefreshText();
        foreach (var category in CategoryOptions)
            category.RefreshText();
        RefreshLicenseText();
        RefreshContentGroups();
        VehiclePreview?.RefreshText();
        RefreshInstanceLoader();
        RefreshLoaderSettingText();
        RefreshModListText();
        foreach (var item in ManualInstallItems)
            item.RefreshText();
        foreach (var run in _installRuns)
            run.RefreshText();
        Toasts.RefreshText();
        InstallCard.RefreshText();
        ToastInDetails?.RefreshText();
        RefreshGameDataItems();
        RefreshGameSaveText();
        RefreshScreenshotText();
        RefreshLoaderText();
        RefreshLoaderUpdateText();
        RefreshGitHubAccount();
        RefreshIndexStatusText();
        _stewardPage?.RefreshText();
        OnPropertyChanged(nameof(GameSetupBannerText));
        OnPropertyChanged(nameof(HomeSetupText));
        OnPropertyChanged(nameof(GameFolderProblemText));
        OnPropertyChanged(nameof(GameFolderBelowText));
        OnPropertyChanged(nameof(FoundGameText));
        OnPropertyChanged(nameof(LoaderPromptText));
        OnPropertyChanged(nameof(LoaderPromptStartsAfterText));
        OnPropertyChanged(nameof(SharedProfileBannerText));
        OnPropertyChanged(nameof(AvailableUpdateText));
        OnPropertyChanged(nameof(ReleaseBannerText));
        OnPropertyChanged(nameof(SelfUpdateActionText));
        OnPropertyChanged(nameof(SelfUpdateReadyText));
        OnPropertyChanged(nameof(GameBuildBannerText));
        OnPropertyChanged(nameof(GameBuildDownloadActionText));
        OnPropertyChanged(nameof(GameBuildOpenInAhwooText));
        OnPropertyChanged(nameof(GameBuildKeepHintText));
        OnPropertyChanged(nameof(GameBuildKeepActionText));
        OnPropertyChanged(nameof(GameShapeBrokenText));
        OnPropertyChanged(nameof(GameShapeUntestedText));
        OnPropertyChanged(nameof(NewerGamePatchNotesCappedText));
        OnPropertyChanged(nameof(SharedProfileImportNotice));
        OnPropertyChanged(nameof(InstalledInText));
        OnPropertyChanged(nameof(PackInstanceHeaderText));
        OnPropertyChanged(nameof(ActiveInstanceUpdatesText));
        OnPropertyChanged(nameof(HomeLaunchText));
        RefreshInstanceHint();
        OnPropertyChanged(nameof(NameModalTitle));
        OnPropertyChanged(nameof(NameModalConfirmText));
        OnPropertyChanged(nameof(NameModalPlaceholder));
        OnPropertyChanged(nameof(NameModalSkipText));
        OnPropertyChanged(nameof(DeleteModalText));
        OnPropertyChanged(nameof(DeleteModalKeptBuildText));
        OnPropertyChanged(nameof(DeleteModalScreenshotsText));
        OnPropertyChanged(nameof(DeleteModalKeepScreenshotsTip));
        RefreshKeepGameBuildText();
        OnPropertyChanged(nameof(ContentVersionsEmptyText));
        OnPropertyChanged(nameof(DiscoverSortText));
        OnPropertyChanged(nameof(SelectedAuthorText));
        OnPropertyChanged(nameof(ByAuthorBefore));
        OnPropertyChanged(nameof(ByAuthorAfter));

        if (Localization.SelectedCultureName != _shownCultureName)
        {
            _shownCultureName = Localization.SelectedCultureName;
            QueuePreferenceSave(preferences => preferences.WithUiCultureName(Localization.SelectedCultureName));
        }
    }

    partial void OnCurrentThemeChanged(string value)
    {
        QueuePreferenceSave(preferences => preferences.WithSelectedThemeName(value));
    }
}

/// <summary>
/// One tile of a Home group: a listing and the fact that orders the group, which is an age or a download count.
/// </summary>
public sealed partial class RecentItem : ObservableObject
{
    private readonly MainViewModel _owner;
    private readonly Func<string> _factText;
    private readonly Func<string> _factToolTip;

    internal ModMetadata Listing { get; }

    public string ModId => Listing.ModId;

    public string Name => Listing.Name;

    public ListingImage? Icon { get; }

    /// <summary>The picture of a vehicle without an icon that Discover stored, or null for any other tile.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStill))]
    private string? _stillPath;

    public bool HasStill => StillPath is not null;

    /// <summary>The archive of the latest vehicle release, which names the still that Discover stores for it.</summary>
    internal string? VehicleSha256 { get; private init; }

    public ContentType Type => Listing.Type;

    public string TypeText => Type == ContentType.Vehicle ? _owner.Localization.ContentTypeVehicle : _owner.Localization.ContentTypeMod;

    /// <summary>The fact is a download count, so the tile shows the download icon in place of the clock.</summary>
    public bool ShowsDownloads { get; private init; }

    public string FactText => _factText();

    public string FactToolTip => _factToolTip();

    /// <summary>A tile that shows how long ago the newest release came out.</summary>
    public RecentItem(MainViewModel owner, ModMetadata listing, DateTimeOffset updatedAt, ListingImage? icon = null)
        : this(owner, listing, icon, () => owner.ShortAgeText(updatedAt), () => owner.Localization.FormatContentUpdatedOn(MainViewModel.DateText(updatedAt)))
    {
    }

    private RecentItem(MainViewModel owner, ModMetadata listing, ListingImage? icon, Func<string> factText, Func<string> factToolTip)
    {
        _owner = owner;
        Listing = listing;
        Icon = icon;
        _factText = factText;
        _factToolTip = factToolTip;
    }

    /// <summary>A tile that shows how long ago the listing came into the index.</summary>
    internal static RecentItem Listed(MainViewModel owner, ModMetadata listing, DateTimeOffset listedAt, ListingImage? icon, string? stillPath = null, string? vehicleSha256 = null) =>
        new(owner, listing, icon, () => owner.ShortAgeText(listedAt), () => owner.Localization.FormatHomeListedOn(MainViewModel.DateText(listedAt))) { StillPath = stillPath, VehicleSha256 = vehicleSha256 };

    internal static RecentItem Downloaded(MainViewModel owner, ModMetadata listing, long downloads, ListingImage? icon) =>
        new(owner, listing, icon, () => MainViewModel.CompactCount(downloads), () => owner.Localization.FormatContentDownloadsExact(downloads.ToString("N0", CultureInfo.CurrentCulture))) { ShowsDownloads = true };

    internal void RefreshText()
    {
        OnPropertyChanged(nameof(TypeText));
        OnPropertyChanged(nameof(FactText));
        OnPropertyChanged(nameof(FactToolTip));
    }

    [RelayCommand]
    private Task OpenAsync() => _owner.OpenRecentAsync(this);
}

/// <summary>
/// One row of the instance list. Delete and rename open their modals.
/// </summary>
public sealed partial class InstanceItem : ObservableObject
{
    private readonly MainViewModel _owner;
    private readonly InstanceSource _source;
    private readonly Dictionary<string, ModVersion> _modVersions;

    public Guid InstanceId { get; }

    internal Instance Instance { get; }

    public string Name { get; }

    public int ModCount { get; }

    public IReadOnlyList<string> ModIds { get; }

    internal IReadOnlyList<InstalledMod> Mods { get; }

    /// <summary>The vehicles and saves Borea installed in the instance (RFC 0085).</summary>
    internal IReadOnlyList<InstalledContentRecord> Content { get; }

    /// <summary>The listing ids of <see cref="Content"/>.</summary>
    internal IReadOnlyList<string> ContentIds => Content.Select(record => record.ListingId).ToList();

    /// <summary>The mods that the manifest disabled when the list was read, which meet no need of <see cref="Content"/>.</summary>
    internal IReadOnlyList<string> InactiveModIds { get; }

    internal IReadOnlyList<string> LaunchArguments { get; }

    public bool IsActive { get; }

    public string? SourceText => _owner.DescribeSource(_source);

    internal DateTimeOffset CreatedAt { get; }

    /// <summary>The newer of the launch Borea recorded and the last write of the game's log.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastPlayedText))]
    [NotifyPropertyChangedFor(nameof(LastPlayedToolTip))]
    private DateTimeOffset? _lastPlayedAt;

    public string LastPlayedText => LastPlayedAt is { } at ? _owner.ShortAgeText(at) : _owner.Localization.LibraryNeverPlayed;

    public string? LastPlayedToolTip => LastPlayedAt is { } at ? _owner.Localization.FormatLibraryLastPlayed(MainViewModel.DateTimeText(at)) : null;

    public string ModCountToolTip => _owner.Localization.FormatLibraryModCount(ModCount);

    /// <summary>The game build the instance keeps, or null when it runs on the game folder of the settings.</summary>
    public string? GameBuildText => Instance.GameBuild is { } build ? _owner.Localization.FormatInstanceGameBuild(build.ToString()) : null;

    public string? GameBuildToolTip => Instance.GameBuild is { } build
        ? _owner.Localization.FormatInstanceGameBuildToolTip(build.ToString()) + Environment.NewLine + _owner.Localization.ModalKeepGameBuildPopupNote
        : null;

    /// <summary>
    /// Whether the kept build is there, read when the instance page opens, when a launch reads it, and for the active
    /// instance when the instances load. None on a row where none of these happened.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsGameBuildChip), nameof(GameBuildNotFoundText), nameof(GameBuildMissingText), nameof(AddRefusalText))]
    private KeptBuildProblem _gameBuildProblem;

    /// <summary>The pin chip of the page, which the chip of a kept build that is not found replaces.</summary>
    public bool ShowsGameBuildChip => GameBuildText is not null && GameBuildProblem == KeptBuildProblem.None;

    public string? GameBuildNotFoundText => GameBuildProblem != KeptBuildProblem.None && Instance.GameBuild is { } build
        ? _owner.Localization.FormatInstanceGameBuildNotFound(build.ToString())
        : null;

    /// <summary>The tooltip of the chip of a kept build that is not found, the same sentence a launch says.</summary>
    public string? GameBuildMissingText => GameBuildProblem != KeptBuildProblem.None && Instance.GameBuild is { } build
        ? _owner.GameBuildMissingText(build)
        : null;

    /// <summary>Why Add puts nothing into this instance while it is active, or null when it can.</summary>
    public string? AddRefusalText => GameBuildProblem != KeptBuildProblem.None && Instance.GameBuild is { } build
        ? _owner.Localization.FormatDiscoverKeptBuildUnavailable(Name, build.ToString())
        : null;

    // the add buttons of Discover and the content pages follow the active row, also when the instance page or a launch reads its build again
    partial void OnGameBuildProblemChanged(KeptBuildProblem value)
    {
        if (ReferenceEquals(_owner.ActiveInstance, this))
            _owner.RefreshInstanceHint();
    }

    private readonly OpeningGate _opening = new();

    public InstanceItem(MainViewModel owner, Instance instance, bool isActive, DateTimeOffset? lastPlayedAt = null, IReadOnlyList<InstalledContentRecord>? content = null, IReadOnlyList<string>? inactive = null)
    {
        Content = content ?? [];
        InactiveModIds = inactive ?? [];
        _owner = owner;
        _source = instance.Source;
        Instance = instance;
        InstanceId = instance.InstanceId;
        Name = instance.Name;
        CreatedAt = instance.CreatedAt;
        _lastPlayedAt = lastPlayedAt;
        ModCount = instance.Mods.Count;
        Mods = instance.Mods;
        ModIds = Mods.Select(mod => mod.ModId).ToList();
        _modVersions = instance.Mods.ToDictionary(mod => mod.ModId, mod => mod.Version, Borea.Core.Mods.ModIds.Comparer);
        LaunchArguments = instance.LaunchArguments;
        IsActive = isActive;
    }

    internal void RefreshText()
    {
        OnPropertyChanged(nameof(SourceText));
        OnPropertyChanged(nameof(LastPlayedText));
        OnPropertyChanged(nameof(LastPlayedToolTip));
        OnPropertyChanged(nameof(ModCountToolTip));
        OnPropertyChanged(nameof(GameBuildText));
        OnPropertyChanged(nameof(GameBuildToolTip));
        OnPropertyChanged(nameof(GameBuildNotFoundText));
        OnPropertyChanged(nameof(GameBuildMissingText));
        OnPropertyChanged(nameof(AddRefusalText));
    }

    /// <summary>The installed version of a mod, or of a recorded vehicle or save, because the ids are one namespace.</summary>
    internal ModVersion? InstalledVersionOf(string modId)
        => _modVersions.TryGetValue(modId, out var version)
            ? version
            : Content.FirstOrDefault(record => Borea.Core.Mods.ModIds.Equals(record.ListingId, modId))?.Version;

    [RelayCommand]
    private Task ActivateAsync() => _owner.ActivateInstanceAsync(InstanceId);

    /// <summary>
    /// The switch on the row. It activates an inactive instance and leaves no
    /// instance active when it is switched off on the active one.
    /// </summary>
    [RelayCommand]
    private Task ToggleActiveAsync() => IsActive ? _owner.DeactivateInstanceAsync() : _owner.ActivateInstanceAsync(InstanceId);

    /// <summary>
    /// The whole card is this command, so it stays executable while the page loads,
    /// because a command that cannot execute greys out every control on the card.
    /// The gate takes over the job of dropping a second click on the same row.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenAsync() => _opening.RunAsync(() => _owner.OpenInstanceAsync(this));

    /// <summary>Play on the active row of the Library, which starts the same watched launch as Home.</summary>
    [RelayCommand]
    private Task PlayAsync() => IsActive ? _owner.LaunchActiveInstanceAsync() : Task.CompletedTask;

    [RelayCommand]
    private void BeginRename() => _owner.BeginRenameInstance(this);

    [RelayCommand]
    private void BeginEditLaunchArguments() => _owner.BeginEditLaunchArguments(this);

    [RelayCommand]
    private Task BeginEditLoaderSettingAsync() => _owner.BeginEditLoaderSettingAsync(this);

    [RelayCommand]
    private void OpenFolder() => _owner.OpenInstanceFolder(InstanceId);

    [RelayCommand]
    private void OpenScreenshotsFolder() => _owner.OpenInstanceScreenshotsFolder(InstanceId);

    [RelayCommand]
    private Task DuplicateAsync() => _owner.BeginDuplicateAsync(InstanceId);

    [RelayCommand]
    private Task ExportModListAsync() => _owner.ExportModListAsync(InstanceId);

    [RelayCommand]
    private Task CopyModListAsync() => _owner.CopyModListAsync(InstanceId);

    [RelayCommand]
    private Task MakePackAsync() => _owner.MakePackFromInstanceAsync(InstanceId);

    [RelayCommand]
    private Task BackUpAllSavesAsync() => _owner.BackUpAllSavesAsync(this);

    [RelayCommand]
    private void SaveSettingsPreset() => _owner.BeginCreateGameSettingsPreset(Instance);

    [RelayCommand]
    private void CopySettingsToGame() => _owner.BeginCopySettingsToGame(this);

    // a check that a Cancel left running must not hold the next open, and the load count of the modals drops its result
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BeginKeepGameBuildAsync() => _owner.BeginKeepGameBuildAsync(this);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BeginUseCurrentGameBuildAsync() => _owner.BeginUseCurrentGameBuildAsync(this);

    [RelayCommand]
    private void BeginDelete() => _owner.BeginDeleteInstance(this);
}
