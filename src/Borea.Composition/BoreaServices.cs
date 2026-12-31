using System.Reflection;
using Borea.Core.Announcements;
using Borea.Core.Dependencies;
using Borea.Core.Game;
using Borea.Core.GitHub;
using Borea.Core.History;
using Borea.Core.Index;
using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.Listings;
using Borea.Core.Logging;
using Borea.Core.ModLoaders;
using Borea.Core.ModPacks;
using Borea.Core.Mods;
using Borea.Core.Paths;
using Borea.Core.Planning;
using Borea.Core.Preferences;
using Borea.Core.Preview;
using Borea.Core.Screenshots;
using Borea.Core.Settings;
using Borea.Core.Sharing;
using Borea.Core.State;
using Borea.Core.Stewardship;
using Borea.Core.Updates;
using Borea.Core.UserContent;
using Borea.Network;
using Borea.Network.Announcements;
using Borea.Network.Downloads;
using Borea.Network.GitHub;
using Borea.Network.Images;
using Borea.Network.Index;
using Borea.Network.Listings;
using Borea.Network.MasterServer;
using Borea.Network.Planning;
using Borea.Network.Sources;
using Borea.Network.Sharing;
using Borea.Network.SpaceDock;
using Borea.Storage.Announcements;
using Borea.Storage.Files;
using Borea.Storage.Game;
using Borea.Storage.History;
using Borea.Storage.Images;
using Borea.Storage.Instances;
using Borea.Storage.Index;
using Borea.Storage.Launch;
using Borea.Storage.Listings;
using Borea.Storage.Logging;
using Borea.Storage.ModLoaders;
using Borea.Storage.ModPacks;
using Borea.Storage.Mods;
using Borea.Storage.Paths;
using Borea.Storage.Preferences;
using Borea.Storage.Preview;
using Borea.Storage.Screenshots;
using Borea.Storage.Secrets;
using Borea.Storage.Settings;
using Borea.Storage.Sharing;
using Borea.Storage.State;
using Borea.Storage.Updates;

namespace Borea.Composition;

/// <summary>
/// The composition root.
/// Builds every service an executable uses, once, from the saved settings.
/// Borea.Storage and Borea.Network do not reference each other,
/// so this is the one place that names their classes.
/// An executable sees only the Borea.Core interfaces.
/// The paths are fixed when the graph is built, because GamePathProvider takes
/// them in its constructor. To apply changed settings, save them through
/// <see cref="SettingsRepository"/>, dispose this instance, and build again.
/// </summary>
public sealed class BoreaServices : IDisposable
{
    private static readonly Uri ContentIndexUri = new("https://ksamodding.github.io/content-index-releases/v1/index.json");

    /// <summary>
    /// The client lives as long as the process, so its handler must drop pooled
    /// connections after this time. If it keeps them, the client sends to the old
    /// address after a DNS change.
    /// </summary>
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(2);

    /// <summary>How long a close waits for install reports that are still on their way. A host that is slower loses that count.</summary>
    private static readonly TimeSpan InstallReportLimit = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The one HttpClient that every network service shares. Only the GitHub
    /// session (without redirects) and the image source build their own.
    /// LatestVersionPing caches per instance, so the single instance built here
    /// is the one to use.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The settings the graph was built from. Empty settings when no file was
    /// saved yet.
    /// </summary>
    public required BoreaSettings Settings { get; init; }

    public required IGamePathProvider Paths { get; init; }

    /// <summary>Borea's daily log. Installs, plans, index fetches, launches and instance changes write to it.</summary>
    public required IBoreaLog Log { get; init; }

    public required IBoreaSettingsRepository SettingsRepository { get; init; }

    public required IGameDirectoryChanger GameDirectoryChanger { get; init; }

    /// <summary>Moves the Instances and Backups folders. Build the services again after a change.</summary>
    public required ILibraryFolderChanger LibraryFolderChanger { get; init; }

    /// <summary>Whether a KSA or mod loader process runs, whoever started it.</summary>
    public required Func<bool> IsGameProcessRunning { get; init; }

    /// <summary>The process names of the installed mod loaders, without extension. Empty when nothing can be read.</summary>
    public required Func<IReadOnlyList<string>> LoaderProcessNames { get; init; }

    public required IAppPreferencesRepository AppPreferences { get; init; }

    public required ITaskHistoryRepository TaskHistory { get; init; }

    public required IInstanceRepository Instances { get; init; }

    public required IGameSettingsPresetRepository GameSettingsPresets { get; init; }

    public required ISharedProfileSettings SharedProfileSettings { get; init; }

    public required IGameDataReader GameData { get; init; }

    public required IScreenshotStore Screenshots { get; init; }

    public required IGameSaveStore GameSaves { get; init; }

    public required IHudLayoutStore HudLayouts { get; init; }

    public required IInstanceSettingsStore InstanceSettings { get; init; }

    public required IGameSaveBackupStore GameSaveBackups { get; init; }

    /// <summary>The vehicles and saves Borea installed. One instance, so one store writes each file.</summary>
    public required IInstalledContentRecords InstalledContent { get; init; }

    /// <summary>Installs, updates and removes one vehicle or save folder, on the same records as <see cref="InstalledContent"/>.</summary>
    public required IUserContentInstaller UserContentInstaller { get; init; }

    /// <summary>Installs or updates a vehicle or save with the mods it needs.</summary>
    public required UserContentInstallation UserContentInstallation { get; init; }

    /// <summary>The ids a vehicle or a save names, for sharing it.</summary>
    public required IContentIdReader ContentIds { get; init; }

    /// <summary>Which mod of an instance defines which ids, for sharing a vehicle or a save.</summary>
    public required IContentProviderMap ContentProviders { get; init; }

    public required IGameLogReader GameLog { get; init; }

    public required IGameCrashReader GameCrashes { get; init; }

    public required IPlaytimeService Playtime { get; init; }

    public required IInstanceSizeReader InstanceSizes { get; init; }

    public required IModListFormat ModListFormat { get; init; }

    public required IModStateRepository ModState { get; init; }

    public required IModFavoritesRepository ModFavorites { get; init; }

    public required IModPackFavoritesRepository ModPackFavorites { get; init; }

    public required ISharedContentRecords SharedContent { get; init; }

    public required IModUninstaller Uninstaller { get; init; }

    public required IModInstaller Installer { get; init; }

    public required IModReplacer Replacer { get; init; }

    public required IForeignModAdopter ForeignModAdopter { get; init; }

    public required IMissingModDetector MissingMods { get; init; }

    public required IForeignModReleaseMatcher ForeignModReleaseMatcher { get; init; }

    public required IForeignModHandover ForeignModHandover { get; init; }

    public required ISharedModStore SharedModStore { get; init; }

    public required ISharedProfileImporter SharedProfileImporter { get; init; }

    /// <summary>
    /// Every mod source behind one repository, each listing tagged with its source.
    /// The newest release follows the saved release channel.
    /// </summary>
    public required IModRepository Mods { get; init; }

    public required IModRepository ReadOnlyMods { get; init; }

    /// <summary>The mods of the content index that Borea holds, read without a request to any host.</summary>
    public required IModRepository OfflineMods { get; init; }

    /// <summary>The content index that Borea holds, read without a request. A read fails while Borea holds no index.</summary>
    public required IContentIndexRepository OfflineContentIndex { get; init; }

    public required IModPackRepository ModPacks { get; init; }

    public required IModPackRepository ReadOnlyModPacks { get; init; }

    public required IModPackInstaller ModPackInstaller { get; init; }

    public required IModPackUpdater ModPackUpdater { get; init; }

    public required IModDownloader Downloader { get; init; }

    /// <summary>
    /// Finds and reads the files of a vehicle preview, over <see cref="OfflineMods"/> and the local disk. It starts no
    /// task when the graph is built, and only the App starts its cache cleanup.
    /// </summary>
    public required IVehiclePreview VehiclePreview { get; init; }

    /// <summary>The still images that a vehicle page stores after a complete preview and that Discover shows.</summary>
    public required IPreviewThumbnails PreviewThumbnails { get; init; }

    public required IInstallPlanner InstallPlanner { get; init; }

    public required IInstallPlanExecutor PlanExecutor { get; init; }

    public required IInstallSpaceCheck SpaceCheck { get; init; }

    public required ILoaderInstaller LoaderInstaller { get; init; }

    public required ILoaderAdopter LoaderAdopter { get; init; }

    public required ILoaderUninstaller LoaderUninstaller { get; init; }

    /// <summary>The loader versions on disk, read again on each call.</summary>
    public required ILoaderVersionStore LoaderVersions { get; init; }

    public required ILauncher Launcher { get; init; }

    public required ISharedProfileLauncher SharedProfileLauncher { get; init; }

    public required ILatestVersionPing LatestVersion { get; init; }

    public required IBoreaReleaseCheck ReleaseCheck { get; init; }

    public required ISelfUpdater SelfUpdater { get; init; }

    /// <summary>The posts of the KSAModding team, fetched from the Borea repository and cached.</summary>
    public required IAnnouncementFeed Announcements { get; init; }

    public required IInstalledGameVersionProvider InstalledVersion { get; init; }

    /// <summary>The game folder and the installed version of one instance, which can keep its own game build.</summary>
    public required IInstanceGameResolver InstanceGames { get; init; }

    /// <summary>Copies the game build of the settings for an instance, so the instance keeps it after a game update.</summary>
    public required IGameBuildKeeper GameBuilds { get; init; }

    /// <summary>The platform whose code the game build runs, which the planner checks releases against.</summary>
    public required IGamePlatform GamePlatform { get; init; }

    /// <summary>
    /// What Borea assumes about the game, checked against the installation. The
    /// install and enable paths already refuse on a broken shape; a caller that
    /// launches the game reads this to warn first.
    /// </summary>
    public required IGameShapeCheck GameShape { get; init; }

    public required IGamePatchNotesReader GamePatchNotes { get; init; }

    public required IGamePatchNotesFetcher GamePatchNotesFetcher { get; init; }

    public required IInstallDetector InstallDetector { get; init; }

    /// <summary>The unchecked install folders that <see cref="InstallDetector"/> checks, which also say which of them the Ahwoo client updates.</summary>
    public required IInstallCandidateSource InstallCandidates { get; init; }

    public required IContentIndexFetcher IndexFetcher { get; init; }

    public required IContentIndexReader IndexReader { get; init; }

    public required IContentIndexSnapshotProvider IndexSnapshots { get; init; }

    /// <summary>The same snapshot as <see cref="IndexSnapshots"/>, which it never fetches, also when the snapshot in memory is due for a check.</summary>
    public required IContentIndexSnapshotProvider CachedIndexSnapshots { get; init; }

    public required IContentIndexRefresh IndexRefresh { get; init; }

    public required IContentIndexRepository ContentIndex { get; init; }

    /// <summary>The listed vehicles and saves, from the same snapshots as <see cref="ContentIndex"/>.</summary>
    public required IUserContentRepository UserContent { get; init; }

    /// <summary>The listed vehicles and saves of the content index that Borea holds, read without a request.</summary>
    public required IUserContentRepository ReadOnlyUserContent { get; init; }

    /// <summary>Listing images, verified against their records, from the cache or the author hosts.</summary>
    public required IContentImageSource Images { get; init; }

    /// <summary>The user's GitHub sign-in, which every graph built by a public overload shares.</summary>
    public required IGitHubSession GitHub { get; init; }

    /// <summary>Reads a release host and its latest archive for a new listing.</summary>
    public required IListingSourceReader ListingSources { get; init; }

    public required IForumThreadReader ForumThreads { get; init; }

    public required IListingImageMeasurer ListingImages { get; init; }

    public required IListedDocumentSource ListedDocuments { get; init; }

    public required IListingFormat ListingFormat { get; init; }

    public required IListingValidator ListingValidator { get; init; }

    /// <summary>The share hosts of the content-index snapshot (RFC 0104).</summary>
    public required IShareHostSource ShareHosts { get; init; }

    /// <summary>Signs in to a share host, and uploads and publishes a vehicle or a save there.</summary>
    public required IShareHostClient ShareHostClient { get; init; }

    /// <summary>Opens and follows the listing pull request from the signed-in account.</summary>
    public required IListingPublisher ListingPublisher { get; init; }

    /// <summary>Checks the ownership proof of any account, such as the author of a pull request that a steward reviews.</summary>
    public required IListingOwnershipCheck ListingOwnership { get; init; }

    /// <summary>Whether the signed-in account is a steward, which the App checks after every sign-in.</summary>
    public required IStewardRole StewardRole { get; init; }

    /// <summary>The steward changes of index-status.toml, each in a pull request of its own.</summary>
    public required IIndexStatusEditor IndexStatusEditor { get; init; }

    /// <summary>The steward amendments of release files of content-index-releases, each in a pull request of its own.</summary>
    public required IReleaseAmendments ReleaseAmendments { get; init; }

    /// <summary>The open pull requests of both index repositories that wait for a steward.</summary>
    public required IStewardQueue StewardQueue { get; init; }

    /// <summary>One pull request of an index repository, as a steward reviews it.</summary>
    public required IPullRequestReviews PullRequestReviews { get; init; }

    /// <summary>Approves, requests changes, comments, merges and closes one pull request of an index repository.</summary>
    public required IPullRequestActions PullRequestActions { get; init; }

    /// <summary>The open issues of the watcher and its watchdog in both index repositories.</summary>
    public required IWatcherIssues WatcherIssues { get; init; }

    /// <summary>The takedown and id dispute reports of content-index.</summary>
    public required IIndexReports IndexReports { get; init; }

    /// <summary>Comments on, closes and reopens one report of content-index.</summary>
    public required IReportActions ReportActions { get; init; }

    /// <summary>The games this process started, which every graph built by a public overload shares.</summary>
    private static readonly RunningLaunches ProcessLaunches = new();

    /// <summary>
    /// The GitHub session of this process, on a client of its own, so a graph rebuilt
    /// after a settings change keeps the user signed in. The client does not follow
    /// redirects, because a followed redirect drops the token, so a moved repository
    /// comes back as its 3xx answer. It keeps a sign-in in the secret store of the system,
    /// under the default root, because the session outlives the graph and its root.
    /// </summary>
    private static readonly Lazy<GitHubSession> ProcessGitHub = new(() => new GitHubSession(
        BuildGitHubHttpClient(),
        BoreaGitHubApp.ClientId,
        BoreaGitHubApp.Slug,
        secrets: SecretStores.ForCurrentUser(new GamePathProvider(gameDirectory: null))));

    /// <summary>
    /// The share host sessions of this process, which keep a sign-in like <see cref="ProcessGitHub"/>. The client does not
    /// follow redirects, which would drop the token, and gives an upload of a large save more time than a page load.
    /// </summary>
    private static readonly Lazy<ShareHostClient> ProcessShareHosts = new(() => new ShareHostClient(
        BuildShareHostHttpClient(),
        new TomlListingFormat(),
        secrets: SecretStores.ForCurrentUser(new GamePathProvider(gameDirectory: null))));

    /// <summary>The client of the vehicle files that Borea fetches by itself. It follows no redirect and keeps no cookie, because a share host needs neither.</summary>
    private static readonly Lazy<HttpClient> ProcessShareFiles = new(() =>
        BuildHttpClient(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime, AllowAutoRedirect = false, UseCookies = false }));

    private BoreaServices(HttpClient http)
    {
        _http = http;
    }

    /// <summary>
    /// Builds the services from the settings under Borea's default root,
    /// %LocalAppData%\Borea.
    /// </summary>
    public static Task<BoreaServices> BuildAsync(CancellationToken cancellationToken = default)
        => BuildAsync(boreaRoot: null, cancellationToken);

    /// <summary>
    /// Builds the services from the settings under <paramref name="boreaRoot"/>.
    /// Reads the settings file and writes nothing.
    /// </summary>
    /// <param name="boreaRoot">
    /// Where Borea keeps its own files. Null means the default root of
    /// <see cref="GamePathProvider"/>, %LocalAppData%\Borea.
    /// </param>
    public static Task<BoreaServices> BuildAsync(string? boreaRoot, CancellationToken cancellationToken = default)
        => BuildAsync(boreaRoot, BoreaLogSource.App, cancellationToken);

    /// <summary>Builds the services like the overload above, with log lines marked by <paramref name="logSource"/>.</summary>
    public static Task<BoreaServices> BuildAsync(string? boreaRoot, BoreaLogSource logSource, CancellationToken cancellationToken = default)
        => BuildAsync(boreaRoot, logSource, sharedProfileRoot: null, cancellationToken);

    /// <param name="sharedProfileRoot">The game's own profile. Null means the one in My Games.</param>
    internal static Task<BoreaServices> BuildAsync(string? boreaRoot, BoreaLogSource logSource, string? sharedProfileRoot, CancellationToken cancellationToken)
        => BuildCoreAsync(boreaRoot, logSource, httpHandler: null, fallbackRepository: null, installCandidates: null, ProcessLaunches, cancellationToken, sharedProfileRoot: sharedProfileRoot, gitHub: ProcessGitHub.Value, shareHostClient: ProcessShareHosts.Value);

    /// <param name="sharedProfileRoot">The game's own profile. Null means the one in My Games.</param>
    internal static Task<BoreaServices> BuildAsync(
        string? boreaRoot,
        HttpMessageHandler httpHandler,
        IModRepository fallbackRepository,
        CancellationToken cancellationToken = default,
        string? sharedProfileRoot = null)
        => BuildAsync(boreaRoot, httpHandler, fallbackRepository, new NoInstallCandidates(), cancellationToken, sharedProfileRoot: sharedProfileRoot);

    /// <param name="processStarter">Starts the launchers' processes. Null starts real ones.</param>
    /// <param name="images">Serves listing images. Null fetches them from the author hosts.</param>
    /// <param name="sharedProfileRoot">The game's own profile. Null means the one in My Games.</param>
    /// <param name="isGameProcessRunning">Whether a KSA process or the process of an installed mod loader runs. Null looks for one.</param>
    /// <param name="isOtherBoreaRunning">Whether another Borea App or command runs. Null looks for one.</param>
    /// <param name="gitHub">The GitHub session. Null builds one on this graph's client for <see cref="BoreaGitHubApp"/>.</param>
    /// <param name="listingPublisher">Opens the listing pull request. Null builds one on the GitHub session.</param>
    /// <param name="indexStatusEditor">Opens the steward pull requests of index-status.toml. Null builds one on the GitHub session.</param>
    /// <param name="releaseAmendments">Opens the steward amendments of release files. Null builds one on the GitHub session.</param>
    /// <param name="stewardQueue">Lists the pull requests that wait for a steward. Null builds one on the GitHub session.</param>
    /// <param name="watcherIssues">Lists the issues of the watcher and its watchdog. Null builds one that reads GitHub without the token.</param>
    /// <param name="indexReports">Lists the takedown and id dispute reports. Null builds one that reads GitHub without the token.</param>
    /// <param name="reportActions">Acts on one report for a steward. Null builds one on the GitHub session.</param>
    /// <param name="pullRequestReviews">Reads one pull request for a steward. Null builds one on the GitHub session.</param>
    /// <param name="pullRequestActions">Acts on one pull request for a steward. Null builds one on the GitHub session.</param>
    /// <param name="releaseCheck">Finds the published Borea releases. Null asks GitHub.</param>
    /// <param name="selfUpdater">Replaces this Borea build. Null reads the build that runs.</param>
    /// <param name="gamePlatform">The platform of the game build. Null reads it from the game folder on this system.</param>
    /// <param name="loaderLauncher">Starts the game through a loader. Null starts it with the process starter.</param>
    /// <param name="sharedProfileLauncher">Starts the game without a loader. Null starts it with the process starter.</param>
    /// <param name="wrapInstallPlanner">Wraps the planner that every service of the graph plans with. Null uses it as it is.</param>
    /// <param name="listingImageHandler">Fetches the images that the listing editor measures. Null fetches them from the author hosts.</param>
    /// <param name="shareHostClient">Signs in and uploads to a share host. Null builds one that keeps no sign-in.</param>
    /// <param name="wrapGameBuilds">Wraps the keeper of the game builds. Null uses it as it is.</param>
    /// <param name="wrapContentIndex">Wraps the content index repository. Null uses it as it is.</param>
    internal static Task<BoreaServices> BuildAsync(
        string? boreaRoot,
        HttpMessageHandler httpHandler,
        IModRepository fallbackRepository,
        IInstallCandidateSource installCandidates,
        CancellationToken cancellationToken = default,
        IProcessStarter? processStarter = null,
        IContentImageSource? images = null,
        string? sharedProfileRoot = null,
        Func<bool>? isGameProcessRunning = null,
        Func<bool>? isOtherBoreaRunning = null,
        IGitHubSession? gitHub = null,
        IListingPublisher? listingPublisher = null,
        IBoreaReleaseCheck? releaseCheck = null,
        ISelfUpdater? selfUpdater = null,
        IIndexStatusEditor? indexStatusEditor = null,
        IStewardQueue? stewardQueue = null,
        IWatcherIssues? watcherIssues = null,
        IPullRequestReviews? pullRequestReviews = null,
        IPullRequestActions? pullRequestActions = null,
        IIndexReports? indexReports = null,
        IReportActions? reportActions = null,
        IReleaseAmendments? releaseAmendments = null,
        IGamePlatform? gamePlatform = null,
        ILauncher? loaderLauncher = null,
        ISharedProfileLauncher? sharedProfileLauncher = null,
        Func<IInstallPlanner, IInstallPlanner>? wrapInstallPlanner = null,
        HttpMessageHandler? listingImageHandler = null,
        IShareHostClient? shareHostClient = null,
        Func<IGameBuildKeeper, IGameBuildKeeper>? wrapGameBuilds = null,
        Func<IContentIndexRepository, IContentIndexRepository>? wrapContentIndex = null)
    {
        ArgumentNullException.ThrowIfNull(httpHandler);
        ArgumentNullException.ThrowIfNull(fallbackRepository);
        ArgumentNullException.ThrowIfNull(installCandidates);
        return BuildCoreAsync(boreaRoot, BoreaLogSource.App, httpHandler, fallbackRepository, installCandidates, new RunningLaunches(), cancellationToken, processStarter, images, sharedProfileRoot, isGameProcessRunning, isOtherBoreaRunning, gitHub, listingPublisher, releaseCheck, selfUpdater, indexStatusEditor, stewardQueue, watcherIssues, pullRequestReviews, pullRequestActions, indexReports, reportActions, releaseAmendments, gamePlatform, loaderLauncher, sharedProfileLauncher, wrapInstallPlanner, listingImageHandler, shareHostClient, wrapGameBuilds, wrapContentIndex);
    }

    private static async Task<BoreaServices> BuildCoreAsync(
        string? boreaRoot,
        BoreaLogSource logSource,
        HttpMessageHandler? httpHandler,
        IModRepository? fallbackRepository,
        IInstallCandidateSource? installCandidates,
        RunningLaunches launches,
        CancellationToken cancellationToken,
        IProcessStarter? processStarter = null,
        IContentImageSource? images = null,
        string? sharedProfileRoot = null,
        Func<bool>? isGameProcessRunning = null,
        Func<bool>? isOtherBoreaRunning = null,
        IGitHubSession? gitHub = null,
        IListingPublisher? listingPublisher = null,
        IBoreaReleaseCheck? releaseCheck = null,
        ISelfUpdater? selfUpdater = null,
        IIndexStatusEditor? indexStatusEditor = null,
        IStewardQueue? stewardQueue = null,
        IWatcherIssues? watcherIssues = null,
        IPullRequestReviews? pullRequestReviews = null,
        IPullRequestActions? pullRequestActions = null,
        IIndexReports? indexReports = null,
        IReportActions? reportActions = null,
        IReleaseAmendments? releaseAmendments = null,
        IGamePlatform? gamePlatform = null,
        ILauncher? loaderLauncher = null,
        ISharedProfileLauncher? sharedProfileLauncher = null,
        Func<IInstallPlanner, IInstallPlanner>? wrapInstallPlanner = null,
        HttpMessageHandler? listingImageHandler = null,
        IShareHostClient? shareHostClient = null,
        Func<IGameBuildKeeper, IGameBuildKeeper>? wrapGameBuilds = null,
        Func<IContentIndexRepository, IContentIndexRepository>? wrapContentIndex = null)
    {
        // the settings file lives under Borea's own root and needs no
        // game path to be found, so a provider without one reads it.
        var bootstrapPaths = new GamePathProvider(gameDirectory: null, boreaRoot: boreaRoot);
        var bootstrapSettings = new FileBoreaSettingsRepository(bootstrapPaths);

        // A loader move that a crash interrupted is repaired before the paths are fixed, because the provider below keeps the
        // loader folders it reads now. A repair that fails is logged and never stops the start.
        Exception? loaderRecovery = null;
        try
        {
            await new LoaderLayoutMigration(bootstrapSettings, bootstrapPaths).RecoverAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            loaderRecovery = exception;
        }

        var saved = await bootstrapSettings.GetAsync(cancellationToken).ConfigureAwait(false);
        var settings = saved ?? new BoreaSettings(gameDirectoryPath: null);

        // every other service resolves its paths through the provider
        // built from those settings.
        var loaderDirectories = settings.LoaderInstallations.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.DirectoryPath,
            ModIds.Comparer);
        var paths = new GamePathProvider(settings.GameDirectoryPath, loaderDirectories, boreaRoot, sharedProfileRoot, settings.LibraryFolderPath);
        var log = new FileBoreaLog(paths, logSource);
        if (loaderRecovery is not null)
            log.Write("Borea could not repair the loader folders.", loaderRecovery);

        // Network. Every service that talks to a remote host is built here on the
        // one client, except the image source, which needs a handler of its own,
        // and the GitHub session, which outlives the graph.
        // Only the SpaceDock repository takes the resolver, because a
        // release carries an absolute download URL and the downloader needs no
        // host of its own.
        var http = BuildHttpClient(httpHandler);
        var resolver = new SpaceDockResolver();
        var installedContent = new FileInstalledContentRecords(paths);
        var sharedContent = new FileSharedContentRecords(paths, log);
        var gamePlatformValue = gamePlatform ?? new Borea.Storage.Game.GamePlatform(paths);
        var indexReader = new ContentIndexReader(paths, ContentIndexModRepository.SourceName, gamePlatformValue);
        var indexFetcher = new LoggingContentIndexFetcher(new ContentIndexFetcher(http, ContentIndexUri, indexReader, ContentIndexTypeFiles.All, log), log);
        var indexSnapshots = new ContentIndexSnapshotProvider(indexFetcher, indexReader, paths);
        var contentIndex = new ContentIndexModRepository(indexSnapshots);
        var readOnlyContentIndex = new ContentIndexModRepository(new ReaderSnapshotProvider(indexReader));
        var modPacks = new ContentIndexModPackRepository(indexSnapshots);
        var spaceDock = fallbackRepository ?? new SpaceDockModRepository(http, resolver);
        var sources = new Dictionary<string, IModRepository>
        {
            [ContentIndexModRepository.SourceName] = contentIndex,
            [SpaceDockModRepository.SourceName] = spaceDock,
        };
        var mods = new CompositeModRepository(sources);
        var readOnlyMods = new CompositeModRepository(new Dictionary<string, IModRepository>
        {
            [ContentIndexModRepository.SourceName] = readOnlyContentIndex,
            [SpaceDockModRepository.SourceName] = spaceDock,
        });
        var offlineContentIndex = new ContentIndexModRepository(indexSnapshots.CachedOnly);
        var offlineMods = new CompositeModRepository(new Dictionary<string, IModRepository>
        {
            [ContentIndexModRepository.SourceName] = offlineContentIndex,
            [SpaceDockModRepository.SourceName] = new OfflineSpaceDockModRepository(resolver),
        });
        // An install after a vehicle preview takes the verified archive from the preview cache. Nothing here
        // touches the disk, and the cache sweep runs only when the App starts it.
        var previewArchives = new PreviewArchiveCache(paths, log);
        var downloader = new CachingModDownloader(new HttpModDownloader(http), previewArchives, log);
        var settingsRepository = new FileBoreaSettingsRepository(paths);
        var loaderConfiguration = new LoaderConfigurator();
        var modStore = new ModStore(paths, new DirectoryLinker(), settings.SharedModStore);
        var hudLayouts = new FileHudLayoutStore();
        var gameSettingsPresets = new LoggingGameSettingsPresetRepository(new GameSettingsPresetRepository(paths, hudLayouts), log);
        var fileInstances = new FileInstanceRepository(paths, modStore, new NewInstanceSettings(paths, gameSettingsPresets, hudLayouts));
        var instances = new LoggingInstanceRepository(fileInstances, paths, log);
        var loaderAdopter = new FileLoaderAdopter(settingsRepository, loaderConfiguration, paths.GetLoadersRoot());
        installCandidates ??= HostInstallCandidates();

        var loaderVersions = new FileLoaderVersionStore(settingsRepository, paths);
        var installedVersion = new InstalledGameVersionProvider(paths);
        var instanceGames = new InstanceGameResolver(paths, installedVersion);
        var gameShape = new GameShapeCheck(paths, installedVersion, instances, instanceGames);

        // The file repository stays unguarded, because the installer and the
        // replacer own it and are guarded themselves.
        var modState = new FileModStateRepository(paths);
        var checkedModState = new CheckedModStateRepository(modState, gameShape);
        var modInstaller = new LoggingModInstaller(new CheckedModInstaller(new FileModInstaller(paths, downloader, instances, modState, store: modStore), gameShape), log);
        var modReplacer = new LoggingModReplacer(new CheckedModReplacer(new FileModReplacer(paths, downloader, instances, modState, store: modStore), gameShape), log);
        var foreignModAdopter = new FileForeignModAdopter(paths, instances, contentIndex);
        var foreignModReleaseMatcher = new FileForeignModReleaseMatcher(paths, downloader, foreignModAdopter, indexSnapshots);
        var spaceCheck = new DriveInstallSpaceCheck(paths);
        var foreignModHandover = new LoggingForeignModHandover(new FileForeignModHandover(paths, downloader, instances, checkedModState, store: modStore), log);
        IInstallPlanner installPlanner = new LoggingInstallPlanner(new LoaderNeedPlanner(new RecordedContentPlanner(new RepositoryInstallPlanner(new ModDependencyResolver(), settings.ReleaseChannel), installedContent, modState), settings.ReleaseChannel), log);
        if (wrapInstallPlanner is not null)
            installPlanner = wrapInstallPlanner(installPlanner);
        var loaderProcessNames = new LoaderProcessNames(offlineContentIndex, loaderVersions);
        isGameProcessRunning ??= () => RunningProcesses.IsGameRunning(loaderProcessNames.Current);
        var channelOfflineMods = new ReleaseChannelModRepository(offlineMods, settings.ReleaseChannel);

        // The preview plans over the offline repository only, so opening a vehicle page never sends a request.
        var previewThumbnails = new PreviewThumbnailCache(paths, log);
        var shareFiles = httpHandler is null ? ProcessShareFiles.Value : new HttpClient(httpHandler, disposeHandler: false);
        var vehiclePreview = new VehiclePreview(paths, installPlanner, channelOfflineMods, instances, modState, installedContent, modStore, previewArchives, instanceGames, gamePlatformValue, downloader, new DriveFreeSpaceProbe(), log, previewThumbnails, host => new ShareFileDownloader(shareFiles, host));
        var launcher = new LoggingLauncher(new LastPlayedLauncher(loaderLauncher ?? new LoaderLauncher(paths, processStarter ?? new ProcessStarter(), launches, isGameProcessRunning, instanceGames, log, LoaderProfiles.Known), instances), log);
        // the index lists every loader, and the offline SpaceDock throws on a list of all mods, so the keeper reads only the cached index
        IGameBuildKeeper gameBuilds = new GameBuildKeeper(paths, instances, offlineContentIndex, loaderVersions, isGameProcessRunning, launcher.IsRunning);
        if (wrapGameBuilds is not null)
            gameBuilds = wrapGameBuilds(gameBuilds);
        var defaultLibraryFolder = Path.GetDirectoryName(bootstrapPaths.GetInstancesRoot())!;
        var announcementReader = new AnnouncementReader();
        var listedDocuments = new ListedDocumentFetcher(http);
        var listingFormat = new TomlListingFormat();
        var shareHostClientValue = shareHostClient ?? new ShareHostClient(http, listingFormat);
        var userContentInstaller = new InstallReportingUserContentInstaller(
            new LoggingUserContentInstaller(new FileUserContentInstaller(paths, downloader, installedContent, isGameProcessRunning), log),
            new ShareHostStore(indexSnapshots.CachedOnly),
            shareHostClientValue,
            log);
        var gitHubSession = new LoggingGitHubSession(gitHub ?? new GitHubSession(http, BoreaGitHubApp.ClientId, BoreaGitHubApp.Slug), log);
        var stewardRole = new GitHubStewardRole(gitHubSession, http);
        var listingOwnership = new ListingOwnershipCheck(gitHubSession, http, listingFormat);
        var gitHubPullRequests = new GitHubPullRequestReviews(gitHubSession, http, listingFormat, listingOwnership);
        var gitHubReports = new GitHubIndexReports(gitHubSession, http);

        var screenshots = new FileScreenshotStore();

        return new BoreaServices(http)
        {
            Settings = settings,
            Paths = paths,
            Log = log,
            SettingsRepository = settingsRepository,
            GameDirectoryChanger = new GameDirectoryChanger(settingsRepository, mods, loaderConfiguration, loaderVersions),
            LibraryFolderChanger = new LoggingLibraryFolderChanger(new LibraryFolderChanger(settingsRepository, paths, defaultLibraryFolder, launcher, fileInstances, isGameProcessRunning, isOtherBoreaRunning), log),
            IsGameProcessRunning = isGameProcessRunning,
            LoaderProcessNames = loaderProcessNames.Current,
            AppPreferences = new FileAppPreferencesRepository(paths),
            TaskHistory = new FileTaskHistoryRepository(paths),
            Instances = instances,
            GameData = new FileGameDataReader(paths, screenshots),
            Screenshots = screenshots,
            GameSaves = new FileGameSaveStore(paths, records: installedContent, sharedContent: sharedContent),
            HudLayouts = hudLayouts,
            InstanceSettings = new FileInstanceSettingsStore(paths),
            GameSaveBackups = new FileGameSaveBackupStore(paths, records: installedContent),
            InstalledContent = installedContent,
            UserContentInstaller = userContentInstaller,
            UserContentInstallation = new UserContentInstallation(installPlanner, new InstallPlanExecutor(instances, modInstaller, modReplacer, spaceCheck), checkedModState, userContentInstaller),
            ContentIds = new XmlContentIdReader(),
            ContentProviders = new FileContentProviderMap(paths),
            GameLog = new FileGameLogReader(paths),
            GameCrashes = new FileGameCrashReader(paths),
            Playtime = new FilePlaytimeService(paths),
            InstanceSizes = new FileInstanceSizeReader(paths),
            ModListFormat = new TomlModListFormat(),
            ModState = checkedModState,
            GameSettingsPresets = gameSettingsPresets,
            SharedProfileSettings = new SharedProfileSettings(paths, hudLayouts, isGameProcessRunning),
            ModFavorites = new FileModFavoritesRepository(paths),
            ModPackFavorites = new FileModPackFavoritesRepository(paths),
            SharedContent = sharedContent,
            Uninstaller = new LoggingModUninstaller(new FileModUninstaller(paths, instances, modStore), log),
            Installer = modInstaller,
            Replacer = modReplacer,
            ForeignModAdopter = foreignModAdopter,
            MissingMods = new FileMissingModDetector(paths, instances),
            ForeignModReleaseMatcher = foreignModReleaseMatcher,
            ForeignModHandover = foreignModHandover,
            SharedModStore = new FileSharedModStore(paths, modStore, instances, settingsRepository, launcher, isGameProcessRunning, isOtherBoreaRunning),
            SharedProfileImporter = new CheckedSharedProfileImporter(
                new FileSharedProfileImporter(paths, instances, checkedModState, foreignModAdopter, foreignModReleaseMatcher),
                gameShape),
            Mods = new ReleaseChannelModRepository(mods, settings.ReleaseChannel),
            ReadOnlyMods = new ReleaseChannelModRepository(readOnlyMods, settings.ReleaseChannel),
            OfflineMods = channelOfflineMods,
            OfflineContentIndex = offlineContentIndex,
            ModPacks = modPacks,
            ReadOnlyModPacks = new ContentIndexModPackRepository(new ReaderSnapshotProvider(indexReader)),
            ModPackInstaller = new LoggingModPackInstaller(new ModPackInstaller(instances, installPlanner, modInstaller, modReplacer, spaceCheck, userContentInstaller, checkedModState), log),
            ModPackUpdater = new ModPackUpdater(instances, installPlanner, new InstallPlanExecutor(instances, modInstaller, modReplacer, spaceCheck), new LoggingModUninstaller(new FileModUninstaller(paths, instances, modStore), log), userContentInstaller, checkedModState),
            Downloader = downloader,
            InstallPlanner = installPlanner,
            PlanExecutor = new InstallPlanExecutor(instances, modInstaller, modReplacer, spaceCheck),
            SpaceCheck = spaceCheck,
            LoaderInstaller = new FileLoaderInstaller(paths, downloader, settingsRepository, loaderConfiguration, isGameProcessRunning),
            LoaderAdopter = loaderAdopter,
            LoaderUninstaller = new FileLoaderUninstaller(settingsRepository, paths, loaderVersions, isGameProcessRunning),
            LoaderVersions = loaderVersions,
            Launcher = launcher,
            SharedProfileLauncher = new LoggingSharedProfileLauncher(sharedProfileLauncher ?? new SharedProfileLauncher(paths, processStarter ?? new ProcessStarter(), launches), log),
            LatestVersion = new LatestVersionPing(http),
            ReleaseCheck = releaseCheck ?? new BoreaReleaseCheck(http),
            SelfUpdater = selfUpdater ?? BuildSelfUpdater(new BoreaReleaseFiles(http, log), log, fromCommandLine: logSource == BoreaLogSource.Cli),
            Announcements = new AnnouncementFeed(new AnnouncementFetcher(http, AnnouncementFetcher.DefaultUri, announcementReader), announcementReader, paths, log),
            InstalledVersion = installedVersion,
            InstanceGames = instanceGames,
            GameBuilds = gameBuilds,
            GamePlatform = gamePlatformValue,
            GameShape = gameShape,
            GamePatchNotes = new FileGamePatchNotesReader(paths),
            GamePatchNotesFetcher = new GamePatchNotesFetcher(http, new FileGamePatchNotesCache(paths)),
            InstallCandidates = installCandidates,
            InstallDetector = new InstallDetector(installCandidates, loaderAdopter, paths.GetLoadersRoot(), paths.GetGameBuildsRoot()),
            IndexFetcher = indexFetcher,
            IndexReader = indexReader,
            IndexSnapshots = indexSnapshots,
            CachedIndexSnapshots = indexSnapshots.CachedOnly,
            IndexRefresh = indexSnapshots,
            ContentIndex = wrapContentIndex?.Invoke(contentIndex) ?? contentIndex,
            UserContent = contentIndex,
            ReadOnlyUserContent = readOnlyContentIndex,
            Images = images ?? new ContentImageSource(new FileContentImageCache(paths)),
            GitHub = gitHubSession,
            ListingSources = new ListingSourceReader(new ListingHostClient(http), downloader),
            ForumThreads = new ForumThreadReader(http),
            ListingImages = new ListingImageMeasurer(gitHubSession, http, listingImageHandler),
            ListedDocuments = listedDocuments,
            ListingFormat = listingFormat,
            ListingValidator = new ListingValidator(new ListingSchemaStore(listedDocuments, paths)),
            ShareHosts = new ShareHostStore(indexSnapshots),
            ShareHostClient = shareHostClientValue,
            ListingPublisher = new LoggingListingPublisher(listingPublisher ?? new ListingPublisher(gitHubSession, http, listingFormat), log),
            ListingOwnership = listingOwnership,
            StewardRole = stewardRole,
            IndexStatusEditor = new LoggingIndexStatusEditor(indexStatusEditor ?? new GitHubIndexStatusEditor(gitHubSession, stewardRole, http, listingFormat), log),
            ReleaseAmendments = new LoggingReleaseAmendments(releaseAmendments ?? new GitHubReleaseAmendments(gitHubSession, stewardRole, http, listingFormat, archives: new ReleaseArchiveReader(downloader)), log),
            StewardQueue = stewardQueue ?? new GitHubStewardQueue(gitHubSession, http),
            PullRequestReviews = pullRequestReviews ?? gitHubPullRequests,
            PullRequestActions = new LoggingPullRequestActions(pullRequestActions ?? gitHubPullRequests, log),
            WatcherIssues = watcherIssues ?? new GitHubWatcherIssues(gitHubSession, http),
            IndexReports = indexReports ?? gitHubReports,
            ReportActions = new LoggingReportActions(reportActions ?? gitHubReports, log),
            VehiclePreview = vehiclePreview,
            PreviewThumbnails = previewThumbnails,
        };
    }

    /// <summary>
    /// Which release archive this build came from. The App archive's program runs the commands too,
    /// so this follows the program that started and not the command it runs.
    /// </summary>
    private static BoreaProduct RunningProduct()
        => string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, "borea", StringComparison.Ordinal)
            ? BoreaProduct.Cli
            : BoreaProduct.App;

    /// <summary>A build inside a macOS app bundle is replaced as a whole, every other build file by file.</summary>
    private static ISelfUpdater BuildSelfUpdater(IBoreaReleaseFiles files, IBoreaLog log, bool fromCommandLine)
        => OperatingSystem.IsMacOS() && MacOsBundle.ForProgram(Environment.ProcessPath) is not null
            ? new MacOsBundleSelfUpdater(files, log, platform: BoreaArchive.RunningPlatform, fromCommandLine: fromCommandLine)
            : new FileSelfUpdater(files, log, RunningProduct(), platform: BoreaArchive.RunningPlatform, fromCommandLine: fromCommandLine);

    internal static HttpClient BuildGitHubHttpClient()
        => BuildHttpClient(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime, AllowAutoRedirect = false });

    private static HttpClient BuildShareHostHttpClient()
    {
        var http = BuildHttpClient(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime, AllowAutoRedirect = false });
        http.Timeout = TimeSpan.FromMinutes(30);
        return http;
    }

    private static HttpClient BuildHttpClient(HttpMessageHandler? handler)
    {
        handler ??= new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime };
        var http = new HttpClient(handler);
        BoreaUserAgent.Apply(http);
        return http;
    }

    /// <summary>Waits a short time for the install reports that are still on their way. Call it before <see cref="Dispose"/>.</summary>
    public Task WaitForInstallReportsAsync()
        => UserContentInstaller is InstallReportingUserContentInstaller reporting ? reporting.WaitForReportsAsync(InstallReportLimit) : Task.CompletedTask;

    public void Dispose()
    {
        if (Launcher is IDisposable disposable)
            disposable.Dispose();

        if (Images is IDisposable images)
            images.Dispose();

        if (ListingImages is IDisposable listingImages)
            listingImages.Dispose();

        if (StewardRole is IDisposable stewardRole)
            stewardRole.Dispose();

        VehiclePreview.Dispose();

        _http.Dispose();
    }

    private sealed class ReaderSnapshotProvider(IContentIndexReader reader) : IContentIndexSnapshotProvider
    {
        public Task<ContentIndexSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            reader.ReadAsync(cancellationToken);
    }

    /// <summary>
    /// The registry on Windows, the wrapper apps on macOS and the manifests of
    /// the Ahwoo client on Linux.
    /// </summary>
    internal static IInstallCandidateSource HostInstallCandidates() =>
        OperatingSystem.IsWindows() ? new WindowsInstallCandidateSource()
            : OperatingSystem.IsMacOS() ? new WrapperInstallCandidateSource()
            : OperatingSystem.IsLinux() ? new AhwooInstallCandidateSource()
            : new NoInstallCandidates();

    private sealed class NoInstallCandidates : IInstallCandidateSource
    {
        public IReadOnlyList<string> GetGameDirectories() => [];

        public IReadOnlyList<string> GetLoaderDirectories() => [];
    }
}
