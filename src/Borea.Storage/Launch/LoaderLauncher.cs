using System.ComponentModel;
using System.Diagnostics;
using Borea.Core.Game;
using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.Logging;
using Borea.Core.ModLoaders;
using Borea.Core.Mods;
using Borea.Core.Paths;
using Borea.Storage.Files;
using Borea.Storage.Game;
using Borea.Storage.Instances;
using Borea.Storage.ModLoaders;

namespace Borea.Storage.Launch;

/// <summary>
/// ILauncher over the configured loader directories and a process starter.
/// It remembers every launch per instance until the process has ended, which
/// includes a restart that took over its streams, so a second launch of a
/// running instance is refused, and then until the next launch of the
/// instance, so its exit watch still finds it. It also writes each launch to
/// the file of running games, so a Borea that opens while the game runs
/// refuses that second launch too.
/// </summary>
public sealed class LoaderLauncher : ILauncher, IDisposable
{
    private readonly IGamePathProvider _pathProvider;
    private readonly IProcessStarter _starter;
    private readonly OsPlatform? _platform;
    private readonly Func<string?> _findDotnet;
    private readonly Func<bool> _isGameRunning;
    private readonly IWinePrefixProbe _wine;
    private readonly LoaderConfigurator _configurator;
    private readonly LoaderProfiles _profiles;
    private readonly IInstanceGameResolver _games;
    private readonly RunningLaunches _launches;
    private readonly object _gate;
    private readonly Dictionary<Guid, IStartedProcess> _running;
    private readonly Dictionary<Guid, (DateTime LaunchedAt, DateTime? GameLogAtLaunch, DateTime? CrashLogAtLaunch, string LoaderName, string LoaderReleases, ILoaderProfile Profile)> _starts;
    private readonly Dictionary<Guid, (IStartedProcess Process, DateTime? CrashLogAtLaunch)> _ended;
    private readonly Dictionary<Guid, WineInstall> _wrappers;
    private readonly Dictionary<Guid, (int ProcessId, ModMetadata Loader, string LoaderDirectory, string GamePath, string? PlayerGamePath)> _keptBuilds;
    private readonly IBoreaLog? _log;
    private readonly TimeProvider _time;
    private readonly bool _ownsLaunches;
    private readonly TimeSpan _startupWindow;
    private readonly TimeSpan _crashLogWait;

    /// <summary>How long a launch is watched when the game does not write its log first.</summary>
    public static readonly TimeSpan DefaultStartupWindow = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long an exit watch waits for the crash log of a process that ended
    /// with an error. The monitor process of the game writes it only after it
    /// saw the game end.
    /// </summary>
    public static readonly TimeSpan DefaultCrashLogWait = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>How long <see cref="EndAsync"/> waits for an ended process to release its streams.</summary>
    private static readonly TimeSpan EndWait = TimeSpan.FromSeconds(10);

    public LoaderLauncher(IGamePathProvider pathProvider, IProcessStarter starter)
        : this(pathProvider, starter, DefaultStartupWindow)
    {
    }

    /// <param name="startupWindow">How long <see cref="WatchStartAsync"/> watches at most.</param>
    /// <param name="isGameRunning">Whether a KSA or mod loader process runs. Null looks for one.</param>
    public LoaderLauncher(IGamePathProvider pathProvider, IProcessStarter starter, TimeSpan startupWindow, Func<bool>? isGameRunning = null)
        : this(pathProvider, starter, SharedProfileLauncher.CurrentPlatform(), () => DotnetHost.Find(SharedProfileLauncher.CurrentPlatform()), startupWindow, isGameRunning: isGameRunning)
    {
    }

    /// <param name="launches">The launches this launcher shares with others. Disposing the launcher keeps them.</param>
    /// <param name="isGameRunning">Whether a KSA or mod loader process runs. Null looks for one.</param>
    /// <param name="games">The game folder of each instance. Null resolves it over <paramref name="pathProvider"/>.</param>
    /// <param name="log">Takes the problems that do not change a result. Null writes them nowhere.</param>
    /// <param name="profiles">The profiles that read the output of each loader. Null takes <see cref="LoaderProfiles.Known"/>.</param>
    public LoaderLauncher(IGamePathProvider pathProvider, IProcessStarter starter, RunningLaunches launches, Func<bool>? isGameRunning = null, IInstanceGameResolver? games = null, IBoreaLog? log = null, LoaderProfiles? profiles = null)
        : this(pathProvider, starter, SharedProfileLauncher.CurrentPlatform(), () => DotnetHost.Find(SharedProfileLauncher.CurrentPlatform()), DefaultStartupWindow, launches ?? throw new ArgumentNullException(nameof(launches)), isGameRunning, games: games, log: log, profiles: profiles)
    {
    }

    internal LoaderLauncher(IGamePathProvider pathProvider, IProcessStarter starter, OsPlatform? platform, Func<string?> findDotnet)
        : this(pathProvider, starter, platform, findDotnet, DefaultStartupWindow)
    {
    }

    internal LoaderLauncher(IGamePathProvider pathProvider, IProcessStarter starter, OsPlatform? platform, Func<string?> findDotnet, TimeSpan startupWindow, RunningLaunches? launches = null, Func<bool>? isGameRunning = null, TimeSpan? crashLogWait = null, IWinePrefixProbe? wine = null, IInstanceGameResolver? games = null, IBoreaLog? log = null, LoaderProfiles? profiles = null, TimeProvider? time = null)
    {
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
        _starter = starter ?? throw new ArgumentNullException(nameof(starter));
        _platform = platform;
        _findDotnet = findDotnet ?? throw new ArgumentNullException(nameof(findDotnet));
        _isGameRunning = isGameRunning ?? RunningProcesses.IsGameRunning;
        _wine = wine ?? new WinePrefixProbe(platform);
        _configurator = new LoaderConfigurator(_wine);
        _profiles = profiles ?? LoaderProfiles.Known;
        _games = games ?? new InstanceGameResolver(pathProvider, new InstalledGameVersionProvider(pathProvider));
        if (startupWindow < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(startupWindow), "The startup window cannot be negative.");

        _startupWindow = startupWindow;
        _crashLogWait = crashLogWait ?? DefaultCrashLogWait;
        _ownsLaunches = launches is null;
        _launches = launches ?? new RunningLaunches();
        _gate = _launches.Gate;
        _running = _launches.Processes;
        _starts = _launches.Starts;
        _ended = _launches.Ended;
        _wrappers = _launches.Wrappers;
        _keptBuilds = _launches.KeptBuilds;
        _log = log;
        _time = time ?? TimeProvider.System;
    }

    public LaunchResult Launch(Instance instance, ModMetadata? loader, IReadOnlyList<string>? arguments = null) =>
        Launch(instance, loader, loaderDirectory: null, arguments);

    public LaunchResult Launch(Instance instance, ModMetadata? loader, string? loaderDirectory, IReadOnlyList<string>? arguments, bool isAdopted = false)
    {
        if (instance is null)
            throw new ArgumentNullException(nameof(instance));

        if (loader is null)
        {
            return LaunchResult.Failed(
                LaunchOutcome.NoLoader,
                "No mod loader is set for this launch. The game reads no instance path on its own, so install a loader first.");
        }

        if (loader.Type != ContentType.ModLoader)
            throw new ArgumentException("Only a mod loader can start the game.", nameof(loader));

        lock (_gate)
        {
            FindRecordedLaunches();
            _launches.Forget(ended: true, HasEnded);

            if (_running.ContainsKey(instance.InstanceId))
            {
                return LaunchResult.Failed(
                    LaunchOutcome.AlreadyRunning,
                    $"Instance '{instance.Name}' is already running from a launch Borea started. Close the game first.");
            }

            var game = _games.Resolve(instance);
            if (game is { Problem: not KeptBuildProblem.None, KeptBuild: { } missing })
                return LaunchResult.GameBuildMissing(instance, _pathProvider.GetGameBuildFolder(missing));

            var gameDirectory = game.GameDirectory;
            if (GameFolder.LacksGame(gameDirectory))
                return LaunchResult.NotGameFolder(gameDirectory!, GameFolder.FindBelow(gameDirectory!, _platform)?.Directory);

            var hostStart = WindowsBuildOnHost.Check(_platform, gameDirectory, _wine);
            if (hostStart.Refusal is { } refusal)
                return LaunchResult.Failed(LaunchOutcome.WindowsBuild, refusal, wine: hostStart.Wine);

            // a second start of a running wrapper goes to the first one without its environment
            var wrapped = hostStart.Wrapped;
            var bundle = wrapped?.Wrapper!.BundlePath;
            if (bundle is not null && _launches.RunsThrough(bundle))
            {
                return LaunchResult.Failed(
                    LaunchOutcome.WrapperBusy,
                    $"A game that Borea started through the Wine wrapper '{bundle}' is still running. The wrapper runs one game at a time, so close that game first.",
                    wine: wrapped);
            }

            // An entry for the platform of the game build replaces [provides].launch, with no fallback (RFC 0067).
            var entry = GamePlatform.Of(_platform, gameDirectory) is { } platform ? loader.Provides?.Platforms.GetValueOrDefault(platform) : null;
            if (entry?.UnknownKeys is [var unknownKey, ..])
            {
                return LaunchResult.Failed(
                    LaunchOutcome.UnknownPlatformKey,
                    $"The start entry for this system in the listing of {loader.Name} has the key '{unknownKey}', which Borea does not know. Borea starts nothing. Look for a Borea update.",
                    unknownName: unknownKey);
            }

            if (entry?.Runtime == LoaderRuntime.Unknown)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.UnknownRuntime,
                    $"{loader.Name} runs through '{entry.RuntimeName}' on this system, which Borea does not know. Borea starts nothing. Look for a Borea update.",
                    unknownName: entry.RuntimeName);
            }

            var launch = entry?.Launch ?? loader.Provides?.Launch;
            if (launch is null)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.NoLaunchTarget,
                    $"The listing of {loader.Name} does not say what to run, so Borea cannot start it.");
            }

            // The launcher uses the table of the listing its caller passes and
            // keeps no copy. The caller passes the live listing, because a
            // release file never carries the table and a stale copy could name
            // a flag the installed loader no longer reads.
            var handover = loader.Provides?.Instance;
            if (handover is null)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.NoInstanceHandover,
                    $"The listing of {loader.Name} does not say how it takes an instance, so Borea cannot start one with it. The loader author can add a [provides.instance] table to the listing.");
            }

            if (wrapped is not null && handover.Variable is null)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.WrapperNeedsVariable,
                    $"{loader.Name} takes the instance folder only after '{handover.Flag}', and the Wine wrapper '{bundle}' passes no arguments to it. Borea starts nothing. The loader author can add a variable to the [provides.instance] table of the listing.",
                    wine: wrapped);
            }

            var launchArguments = instance.LaunchArguments.Concat(arguments ?? Array.Empty<string>()).ToList();
            if (wrapped is not null && launchArguments.Count > 0)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.WrapperArguments,
                    $"The Wine wrapper '{bundle}' passes no launch arguments to {loader.Name}, so Borea starts nothing. Remove the launch arguments of instance '{instance.Name}' to start it through the wrapper.",
                    wine: wrapped);
            }

            if (handover.FlagIn(launchArguments) is { } flag)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.HandoverFlagInArguments,
                    $"{loader.Name} takes the instance folder after '{flag}', and Borea passes that on every launch. A second one could make {loader.Name} use another folder, so remove '{flag}' from the launch arguments.");
            }

            // a given folder is the version the instance uses, and a missing one is not replaced by another version
            if (loaderDirectory is not null && !Directory.Exists(loaderDirectory))
            {
                return LaunchResult.Failed(
                    LaunchOutcome.NoLoaderDirectory,
                    $"The folder '{loaderDirectory}' of {loader.Name} is not there. Install that version of {loader.Name} again.");
            }

            loaderDirectory ??= _pathProvider.GetLoaderDirectoryPath(loader.ModId);
            if (loaderDirectory is null)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.NoLoaderDirectory,
                    $"Borea does not know where {loader.Name} is installed. Set its directory in the settings.");
            }

            var plan = LaunchPlan.ForLoader(
                Path.GetFullPath(loaderDirectory),
                launch,
                handover,
                Path.GetFullPath(_pathProvider.GetInstanceRoot(instance.InstanceId)),
                launchArguments);

            if (!File.Exists(plan.Executable))
            {
                return LaunchResult.Failed(
                    LaunchOutcome.LaunchTargetMissing,
                    $"'{plan.Executable}' is not there. Reinstall {loader.Name} or correct its directory in the settings.",
                    plan);
            }

            if (entry?.Runtime == LoaderRuntime.Dotnet && wrapped is not null)
            {
                return LaunchResult.Failed(
                    LaunchOutcome.WrapperRuntime,
                    $"The start entry for Windows in the listing of {loader.Name} runs through '{entry.RuntimeName}', and the Wine wrapper '{bundle}' starts only the file itself. Borea starts nothing.",
                    plan,
                    wine: wrapped);
            }

            if (entry?.Runtime == LoaderRuntime.Dotnet)
            {
                var host = MacAppHost(gameDirectory) ?? _findDotnet();
                if (host is null)
                {
                    return LaunchResult.Failed(
                        LaunchOutcome.DotnetMissing,
                        $"{loader.Name} runs through dotnet on this system, and Borea did not find dotnet. Install the .NET runtime that {loader.Name} needs and try again.");
                }

                plan = plan.ThroughHost(host, plan.Executable);
            }

            if (wrapped is not null)
            {
                // the loader runs in the prefix, so it reads the instance root in the form of the prefix
                var instanceRoot = plan.EnvironmentVariables[handover.Variable!];
                var windowsRoot = _wine.ToWindowsPath(wrapped, instanceRoot);
                var unmapped = _wine.ToWindowsPath(wrapped, plan.Executable) is null ? plan.Executable : windowsRoot is null ? instanceRoot : null;
                if (unmapped is not null)
                    return LaunchResult.Failed(LaunchOutcome.PathOutsidePrefix, WindowsBuildOnHost.OutsidePrefix(wrapped, unmapped), plan, wine: wrapped, unmappedPath: unmapped);

                if (WineDotnetRuntime.Missing(wrapped, plan.Executable) is { } runtime)
                {
                    return LaunchResult.Failed(
                        LaunchOutcome.WrapperRuntimeMissing,
                        $"{loader.Name} needs the .NET runtime {runtime.Version} for Windows x64, and the Wine wrapper '{bundle}' does not have it. Borea starts nothing. Download the .NET {runtime.Channel} runtime installer for Windows x64 from {runtime.DownloadPage} and install it inside the wrapper, in Sikarugir through its Install Software action. Then start the game again.",
                        plan,
                        wine: wrapped,
                        missingRuntime: runtime);
                }

                plan = plan.ThroughWrapper(wrapped.Wrapper!.LauncherPath, new Dictionary<string, string> { [handover.Variable!] = windowsRoot! });
            }

            if (UseGameFolder(instance, loader, game, Path.GetFullPath(loaderDirectory), isAdopted, plan, out var gamePath, out var playerGamePath) is { } refused)
                return refused;

            IStartedProcess process;
            var launchRequestedAt = _time.GetUtcNow().UtcDateTime;
            try
            {
                process = _starter.Start(plan);
            }
            catch (Win32Exception exception)
            {
                if (game.KeptBuild is not null && gamePath is not null)
                    RestoreGameFolder(instance, loader, Path.GetFullPath(loaderDirectory), gamePath, playerGamePath);

                if (exception.NativeErrorCode == ApplicationControl.BlockedError)
                    return LaunchResult.BlockedByApplicationControl(plan);

                return LaunchResult.Failed(
                    LaunchOutcome.StartFailed,
                    $"The system did not start '{plan.Executable}': {exception.Message}",
                    plan);
            }

            var gameLog = _pathProvider.GetInstanceGameLogPath(instance.InstanceId);
            _running[instance.InstanceId] = process;
            Record(instance.InstanceId, process);
            _starts[instance.InstanceId] = (process.StartedAt ?? launchRequestedAt, LastWrite(gameLog), LastCrashLogWrite(gameLog), loader.Name, LoaderCrashReport.ReleasesPage(loader), _profiles.For(loader.ModId));
            _ended.Remove(instance.InstanceId);
            if (wrapped is not null)
                _wrappers[instance.InstanceId] = wrapped;
            if (game.KeptBuild is not null && gamePath is not null)
                _keptBuilds[instance.InstanceId] = (process.Id, loader, Path.GetFullPath(loaderDirectory), gamePath, playerGamePath);
            else
                _keptBuilds.Remove(instance.InstanceId);

            return LaunchResult.Success(
                plan,
                process.Id,
                $"Started {loader.Name} for instance '{instance.Name}'.");
        }
    }

    // the KSA of the macOS port runs the .dll it gets first with the game's runtime; the Linux app host runs only the game
    private string? MacAppHost(string? gameDirectory)
    {
        if (_platform != OsPlatform.MacOs || string.IsNullOrWhiteSpace(gameDirectory) || !Path.IsPathFullyQualified(gameDirectory))
            return null;

        var host = Path.Combine(Path.GetFullPath(gameDirectory), GameExecutable.FileName(OsPlatform.MacOs)!);
        return File.Exists(host) ? host : null;
    }

    /// <summary>
    /// Writes the game folder of the instance to the loader's configuration
    /// when it holds another value, or says why the start cannot go on. The
    /// loader reads the file again when it restarts a running game, so the file
    /// does not change under a running game.
    /// </summary>
    /// <param name="isAdopted">Whether the player made the loader folder, so a game path the player set there can stay.</param>
    /// <param name="gamePath">The game path that the file names for the start, or null when Borea does not set it.</param>
    /// <param name="playerGamePath">The game path of the player that a start on a kept build replaced in an adopted folder, or null.</param>
    private LaunchResult? UseGameFolder(Instance instance, ModMetadata loader, InstanceGame game, string loaderDirectory, bool isAdopted, LaunchPlan plan, out string? gamePath, out string? playerGamePath)
    {
        gamePath = null;
        playerGamePath = null;
        if (!LoaderConfigurator.TakesGamePath(loader))
        {
            return game.KeptBuild is { } kept
                ? LaunchResult.Failed(
                    LaunchOutcome.LoaderTakesNoGamePath,
                    $"The listing of {loader.Name} names no game path that Borea can write, so Borea cannot start instance '{instance.Name}' on KSA {kept}. Borea starts nothing. The loader author can add a [provides.configure] table to the listing.",
                    plan)
                : null;
        }

        // a game folder that is not absolute gives the loader no usable value, so Borea writes nothing
        if (game.GameDirectory is not { } gameDirectory || !Path.IsPathFullyQualified(gameDirectory))
            return null;

        string wanted;
        try
        {
            wanted = _configurator.GamePathValue(gameDirectory);
        }
        catch (InvalidOperationException) when (_wine.Find(Path.GetFullPath(gameDirectory)) is { } prefix)
        {
            var unmapped = Path.GetFullPath(gameDirectory);
            return LaunchResult.Failed(LaunchOutcome.PathOutsidePrefix, WindowsBuildOnHost.OutsidePrefix(prefix, unmapped), plan, wine: prefix, unmappedPath: unmapped);
        }

        string? held;
        try
        {
            held = LoaderConfigurator.ReadGamePath(loader, loaderDirectory);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            var file = LoaderConfigurator.GamePathFile(loader, loaderDirectory);
            return LaunchResult.Failed(
                LaunchOutcome.LoaderConfigurationUnreadable,
                $"Borea cannot read the game folder from '{file}', so Borea starts nothing, and {loader.Name} cannot start with this file either. Repair or delete the file. Without it, Borea writes a new one at the next start. {exception.Message}",
                plan,
                configurationFile: file);
        }

        if (SameGamePath(held, wanted))
        {
            // the game path of the player that an earlier start on this kept folder replaced still comes back
            if (isAdopted && game.KeptBuild is not null)
            {
                playerGamePath = _keptBuilds.Values.FirstOrDefault(kept => kept.PlayerGamePath is not null
                    && string.Equals(kept.LoaderDirectory, loaderDirectory, FileSystemPaths.PathComparison)
                    && SameGamePath(kept.GamePath, wanted)).PlayerGamePath;
            }

            gamePath = wanted;
            return null;
        }

        // an instance on a kept build needs the folder of its build, so only the settings build keeps the value of the player
        if (isAdopted && game.KeptBuild is null && IsGamePathOfPlayer(held, loaderDirectory, gameDirectory))
            return null;

        // a loader starts no game from a missing or empty game path, so only a value can belong to a running game
        if (!string.IsNullOrWhiteSpace(held) && _isGameRunning())
        {
            return LaunchResult.Failed(
                LaunchOutcome.OtherBuildRunning,
                $"Close the running game first. To start instance '{instance.Name}', Borea must point {loader.Name} from '{held}' to another game folder, and it does that only while no game runs.",
                plan);
        }

        if (isAdopted && game.KeptBuild is not null
            && _pathProvider.GetGameDirectoryPath() is { } settingsGame && Path.IsPathFullyQualified(settingsGame)
            && IsGamePathOfPlayer(held, loaderDirectory, settingsGame))
        {
            playerGamePath = held;
        }

        LoaderConfigurator.WriteGamePath(loader, loaderDirectory, wanted);
        gamePath = wanted;
        return null;
    }

    /// <summary>
    /// Whether the game path in an adopted folder is one that the player set: it names a KSA.dll that exists and is
    /// not in a kept build, which Borea wrote and a write back did not reach. When the loader reads
    /// <paramref name="gameDirectory"/> by the path of a Wine prefix, a value that names its KSA.dll in another form is
    /// not one either, such as the host path that an older Borea wrote and the loader in the prefix cannot open, so
    /// Borea writes the form the loader reads.
    /// </summary>
    private bool IsGamePathOfPlayer(string? held, string loaderDirectory, string gameDirectory) =>
        _configurator.GameAssemblyFor(held, loaderDirectory, gameDirectory) is { } assembly
        && File.Exists(assembly)
        && !IsBelow(_pathProvider.GetGameBuildsRoot(), assembly)
        && !(ReadsAnotherForm(gameDirectory)
            && string.Equals(Path.GetFullPath(assembly), Path.Combine(Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDirectory)), "KSA.dll"), FileSystemPaths.PathComparison));

    /// <summary>Whether the loader reads <paramref name="gameDirectory"/> by another path than the host path, as a loader in a Wine prefix does.</summary>
    private bool ReadsAnotherForm(string gameDirectory)
    {
        var host = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDirectory));
        try
        {
            return !string.Equals(_configurator.GamePathValue(host), host, StringComparison.Ordinal);
        }
        catch (InvalidOperationException)
        {
            // no drive of the prefix holds the folder, so the loader cannot open its host path either
            return true;
        }
    }

    /// <summary>
    /// Writes the game folder of the settings back to the loader's game path
    /// after a game on a kept build ended, so a Borea that does not write the
    /// file before each start does not start the kept build or a folder that
    /// is gone. An adopted folder gets back the game path of the player that
    /// the start replaced. The file keeps a value that another start or the
    /// player wrote since, and a game that still runs keeps it too, because a
    /// restart of that game reads it. It holds the gate like a launch, so a
    /// start in between does not lose the game path it wrote.
    /// </summary>
    private void RestoreGameFolder(Instance instance, int processId)
    {
        lock (_gate)
        {
            if (!_keptBuilds.TryGetValue(instance.InstanceId, out var kept) || kept.ProcessId != processId)
                return;

            RestoreGameFolder(instance, kept.Loader, kept.LoaderDirectory, kept.GamePath, kept.PlayerGamePath);
        }
    }

    private void RestoreGameFolder(Instance instance, ModMetadata loader, string loaderDirectory, string gamePath, string? playerGamePath)
    {
        if (_pathProvider.GetGameDirectoryPath() is not { } gameDirectory || !Path.IsPathFullyQualified(gameDirectory))
            return;

        try
        {
            if (!SameGamePath(LoaderConfigurator.ReadGamePath(loader, loaderDirectory), gamePath) || _isGameRunning())
                return;

            LoaderConfigurator.WriteGamePath(loader, loaderDirectory, playerGamePath ?? _configurator.GamePathValue(gameDirectory));
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _log?.Write($"Borea could not write the game folder '{gameDirectory}' back to the configuration of {loader.Name} in '{loaderDirectory}' for instance {instance.InstanceId}.", exception);
        }
    }

    private static bool IsBelow(string root, string path)
    {
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(prefix, FileSystemPaths.PathComparison);
    }

    internal static bool SameGamePath(string? held, string wanted) =>
        held is not null && string.Equals(GameFolderOf(held), GameFolderOf(wanted), FileSystemPaths.PathComparison);

    // A loader can take the path of KSA.dll as well as the game folder, and a
    // Windows path of a Wine prefix is not a full path on the host
    private static string GameFolderOf(string path)
    {
        var folder = (Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : path.Replace('/', '\\')).TrimEnd('/', '\\');
        var name = folder[(folder.LastIndexOfAny(['/', '\\']) + 1)..];
        return string.Equals(name, "KSA.dll", FileSystemPaths.PathComparison) ? folder[..^name.Length].TrimEnd('/', '\\') : folder;
    }

    public async Task<LaunchResult> WatchStartAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(started);
        if (!started.Started || started.Plan is null)
            return started;

        IStartedProcess? process;
        (DateTime LaunchedAt, DateTime? GameLogAtLaunch, DateTime? CrashLogAtLaunch, string LoaderName, string LoaderReleases, ILoaderProfile Profile) start;
        WineInstall? wrapped;
        lock (_gate)
        {
            if (!_running.TryGetValue(instance.InstanceId, out process) || process.Id != started.ProcessId || !_starts.TryGetValue(instance.InstanceId, out start))
                return started;

            wrapped = _wrappers.GetValueOrDefault(instance.InstanceId);
        }

        var gameLog = _pathProvider.GetInstanceGameLogPath(instance.InstanceId);
        var ended = false;
        var gameStarted = false;
        int? exitCode;
        try
        {
            var watched = Stopwatch.StartNew();
            while (watched.Elapsed < _startupWindow)
            {
                var slice = Min(PollInterval, _startupWindow - watched.Elapsed);
                if (!ended)
                    ended = await process.WaitForExitAsync(slice, cancellationToken).ConfigureAwait(false);
                else
                    await Task.Delay(slice, cancellationToken).ConfigureAwait(false);

                // the game writes its log once it runs, so the loader got past loading the mods
                if (WrittenSince(gameLog, start.GameLogAtLaunch))
                {
                    gameStarted = true;
                    break;
                }

                // a loader that exits with 0 may have restarted itself, so the log decides, unless it found no game;
                // an error exit needs no more waiting, unless the launcher of a wrapper made it
                if (ended && wrapped is null && (process.ExitCode is not 0 || start.Profile.FoundNoGame(process.RecentOutput)))
                    break;
            }

            exitCode = process.HasExited ? process.ExitCode : null;

            // the streams of a process that exited alone close a moment later
            if (exitCode is not null && !ended)
                ended = await process.WaitForExitAsync(PollInterval, cancellationToken).ConfigureAwait(false);

            gameStarted = gameStarted || WrittenSince(gameLog, start.GameLogAtLaunch);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // the handle was released by another call while this one watched
            return started;
        }

        // a loader that exits with 0 and leaves a game process that holds its streams has restarted itself
        var restarted = exitCode == 0 && !ended && _isGameRunning();
        var output = process.RecentOutput;
        WriteLaunchLog(_pathProvider.GetInstanceLaunchLogPath(instance.InstanceId), start.LaunchedAt, started.Plan, output, exitCode, restarted, _platform == OsPlatform.Windows);

        // the exit code of the launcher of a wrapper says nothing about the game, so only the game log decides
        if (wrapped is not null)
        {
            if (exitCode is null || gameStarted)
                return started.WithOutput(output);

            RestoreGameFolder(instance, process.Id);
            return LaunchResult.ExitedEarly(
                started.Plan,
                exitCode.Value,
                output,
                blamedModId: null,
                $"The Wine wrapper '{wrapped.Wrapper!.BundlePath}' stopped before {start.LoaderName} started the game. The details show what it wrote.",
                wine: wrapped);
        }

        if (exitCode is null || (exitCode == 0 && (gameStarted || restarted)))
            return started.WithOutput(output);

        // nothing watches the exit of a start that stopped early
        RestoreGameFolder(instance, process.Id);

        if (start.Profile.FoundNoGame(output))
        {
            return LaunchResult.ExitedEarly(
                started.Plan,
                exitCode.Value,
                output,
                blamedModId: null,
                $"{start.LoaderName} found no KSA.dll in the game folder it was given, so the game did not start. Its output names the path it tried. Set the folder that holds KSA.dll with 'borea settings set game <folder>', or on the Game tab of Settings in the desktop App.",
                LoaderCrashCause.GameNotFound);
        }

        // a DLL that Windows blocked can look like a mod that did not load, and no mod or update fixes it, so it comes before the blame
        if (ApplicationControl.Blocked(output, out var blockedFile))
        {
            return LaunchResult.ExitedEarly(
                started.Plan,
                exitCode.Value,
                output,
                blamedModId: null,
                ApplicationControl.Explanation(blockedFile),
                LoaderCrashCause.BlockedByApplicationControl,
                blockedFile: blockedFile);
        }

        // a loader can also exit with 0 when it cannot start at all, for example without a game path
        if (exitCode == 0)
        {
            return LaunchResult.ExitedEarly(
                started.Plan,
                0,
                output,
                blamedModId: null,
                $"{start.LoaderName} stopped without starting the game. The details show what it wrote.");
        }

        var modsFolder = _pathProvider.GetInstanceModsFolder(instance.InstanceId);
        var game = _games.Resolve(instance);
        var gameDirectory = game.GameDirectory;
        // only a missing game assembly shows a mod or a loader made for another KSA build
        var missing = LoaderCrashReport.MissingAssemblyNames(output).Where(LoaderCrashReport.IsGameAssembly).ToHashSet(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<LoadOrderMod>? loadOrder = null;
        var blamed = ModBlame.Find(instance, modsFolder, LoaderCrashReport.AssemblyNames(output));
        var cause = blamed is null ? LoaderCrashCause.Unknown : LoaderCrashCause.ModAssembly;
        if (blamed is null && start.Profile.StoppedWhileLoadingMods(output))
        {
            cause = LoaderCrashCause.ModLoading;
            loadOrder = await LoadOrderReader.ReadAsync(_pathProvider, instance.InstanceId, start.Profile, cancellationToken).ConfigureAwait(false);
            var likely = start.Profile.LikelyLoadingMod(output, loadOrder, isWholeOutput: output.Count < ProcessStarter.OutputLines);
            blamed = (likely is null ? null : instance.Mods.FirstOrDefault(mod => ModIds.Equals(mod.ModId, likely)))
                ?? (missing.Count > 0 ? AssemblyReferences.Mods(instance, modsFolder, loadOrder, missing.Contains).FirstOrDefault() : null);
        }
        else if (blamed is null && missing.Count > 0)
        {
            // A loader loads the DLLs of its own folder before any mod, so a
            // missing assembly that one of them needs stopped it first.
            // Subfolders do not count, they can hold mods.
            if (AssemblyReferences.Referencing(started.Plan.WorkingDirectory, missing, recurse: false))
            {
                cause = LoaderCrashCause.GameAssembly;
            }
            else
            {
                loadOrder = await LoadOrderReader.ReadAsync(_pathProvider, instance.InstanceId, start.Profile, cancellationToken).ConfigureAwait(false);
                blamed = AssemblyReferences.Mods(instance, modsFolder, loadOrder, missing.Contains).FirstOrDefault();
                cause = blamed is null ? LoaderCrashCause.Unknown : LoaderCrashCause.ModAssembly;
            }
        }

        if (blamed is null && cause == LoaderCrashCause.Unknown && start.Profile.StoppedWhileLoaderStarted(output) && LoaderCrashReport.NamesGameAssembly(output))
            cause = LoaderCrashCause.GameAssembly;

        IReadOnlyList<InstalledMod> others = [];
        if (blamed is not null && missing.Count > 0)
        {
            loadOrder ??= await LoadOrderReader.ReadAsync(_pathProvider, instance.InstanceId, start.Profile, cancellationToken).ConfigureAwait(false);
            var notInGame = GameAssemblyNotInGame(gameDirectory, modsFolder);
            others = AssemblyReferences.Mods(instance, modsFolder, loadOrder, name => missing.Contains(name) || notInGame(name)).Where(mod => mod != blamed).ToList();
        }

        var build = cause == LoaderCrashCause.GameAssembly ? InstalledGameVersionProvider.Read(gameDirectory)?.RawVersion : null;
        var message = (blamed, cause) switch
        {
            // a KSA update does not change a kept build, so that build gets no advice to update KSA
            (null, LoaderCrashCause.GameAssembly) when build is not null && game.KeptBuild is not null => $"{start.LoaderName} was made for another KSA build than {build}, which instance '{instance.Name}' keeps, and cannot load the game. Install a {start.LoaderName} release for {build}. A KSA update does not change a kept build. {start.LoaderName} releases: {start.LoaderReleases}",
            (null, LoaderCrashCause.GameAssembly) when build is not null => $"{start.LoaderName} was made for another KSA build than the installed {build} and cannot load the game. When a {start.LoaderName} release for {build} is out, install that release. If {build} is older than the build that {start.LoaderName} was made for, update KSA instead. {start.LoaderName} releases: {start.LoaderReleases}",
            (null, _) => $"{start.LoaderName} stopped right after starting (exit code {exitCode}). The details show what it wrote.",
            (_, LoaderCrashCause.ModLoading) => $"{start.LoaderName} stopped while it loaded {blamed.Metadata.Listing?.Name ?? blamed.ModId} {blamed.Version}, so that mod is the likely cause. Disable it and try again, or look for an update.",
            _ => $"{blamed.Metadata.Listing?.Name ?? blamed.ModId} {blamed.Version} stopped {start.LoaderName} from starting. It may not work with this version of KSA. Disable it and try again, or look for an update.",
        };
        if (blamed is not null && others.Count > 0)
            message += $" These mods need parts of KSA that this version does not have, so they will likely fail too: {string.Join(", ", others.Select(mod => mod.Metadata.Listing?.Name ?? mod.ModId))}.";

        return LaunchResult.ExitedEarly(started.Plan, exitCode.Value, output, blamed?.ModId, message, cause, otherBlamedModIds: others.Select(mod => mod.ModId).ToList());
    }

    /// <summary>
    /// Whether an assembly name is one of the game that neither the game folder
    /// nor a mod folder holds, which a mod made for another KSA build references.
    /// Always false when the game folder holds no KSA.dll.
    /// </summary>
    private static Func<string, bool> GameAssemblyNotInGame(string? gameDirectory, string modsFolder)
    {
        var held = AssemblyReferences.Held(gameDirectory ?? string.Empty, recurse: false);
        if (!held.Contains("KSA"))
            return _ => false;

        held.UnionWith(AssemblyReferences.Held(modsFolder, recurse: true));
        return name => LoaderCrashReport.IsGameAssembly(name) && !held.Contains(name);
    }

    public async Task<GameExit> WatchExitAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(started);
        if (!started.Started || started.ProcessId is not { } processId)
            return GameExit.Unknown;

        IStartedProcess process;
        DateTime? crashLogAtLaunch;
        lock (_gate)
        {
            if (_running.TryGetValue(instance.InstanceId, out var running) && running.Id == processId && _starts.TryGetValue(instance.InstanceId, out var start))
                (process, crashLogAtLaunch) = (running, start.CrashLogAtLaunch);
            else if (_ended.TryGetValue(instance.InstanceId, out var ended) && ended.Process.Id == processId)
                (process, crashLogAtLaunch) = ended;
            else
                return GameExit.Unknown;
        }

        int? endedWith;
        try
        {
            await process.WaitForExitAsync(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            endedWith = process.ExitCode;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // a released handle keeps the exit code of a process that had ended
            endedWith = process.ExitCode;
        }

        if (endedWith is not { } exitCode)
            return GameExit.Unknown;

        RestoreGameFolder(instance, processId);

        // a quit and a restart exit with 0, and neither is a crash
        var output = process.RecentOutput;
        var crash = exitCode == 0 ? null : await FindCrashAsync(instance, processId, crashLogAtLaunch, cancellationToken).ConfigureAwait(false);
        return new GameExit(crash is null ? GameExitKind.Closed : GameExitKind.Crashed, exitCode, output, crash);
    }

    /// <summary>
    /// The crash log that the game wrote for the process after the launch. The
    /// log names the process, so the crash of another run, such as the new
    /// process of a restart, is never taken for this one.
    /// </summary>
    private async Task<GameCrash?> FindCrashAsync(Instance instance, int processId, DateTime? crashLogAtLaunch, CancellationToken cancellationToken)
    {
        var gameLog = _pathProvider.GetInstanceGameLogPath(instance.InstanceId);
        var modsFolder = _pathProvider.GetInstanceModsFolder(instance.InstanceId);
        var watched = Stopwatch.StartNew();
        while (true)
        {
            var log = GameLogFiles.FindCrashLogs(gameLog)
                .Where(log => log.ProcessId == processId && (crashLogAtLaunch is null || log.File.LastWriteTimeUtc > crashLogAtLaunch))
                .MaxBy(log => log.File.LastWriteTimeUtc);
            if (log is not null && GameCrashLogs.Read(log, instance, modsFolder) is { } crash)
                return crash;

            if (watched.Elapsed >= _crashLogWait)
                return null;

            await Task.Delay(Min(PollInterval, _crashLogWait - watched.Elapsed), cancellationToken).ConfigureAwait(false);
        }
    }

    private static DateTime? LastCrashLogWrite(string gameLogPath) => GameLogFiles.FindCrashLogs(gameLogPath)
        .Select(log => (DateTime?)log.File.LastWriteTimeUtc)
        .Max();

    /// <summary>
    /// Whether a session log appeared or changed after the launch. The files'
    /// own times are compared, because the file system clock is coarser than
    /// DateTime.UtcNow and a fresh write can look older than the launch.
    /// </summary>
    private static bool WrittenSince(string gameLogPath, DateTime? atLaunch) =>
        LastWrite(gameLogPath) is { } now && (atLaunch is null || now > atLaunch);

    private static DateTime? LastWrite(string gameLogPath) => GameLogFiles.Find(gameLogPath)
        .Where(log => log.Kind != GameLogKind.Archive)
        .Select(log => (DateTime?)log.File.LastWriteTimeUtc)
        .Max();

    /// <summary>
    /// What the loader wrote while it was watched, next to the game's log, so
    /// the player can open it later. Each launch replaces the file.
    /// </summary>
    private static void WriteLaunchLog(string path, DateTime launchedAt, LaunchPlan plan, IReadOnlyList<string> output, int? exitCode, bool restarted, bool windows)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var header = new[]
            {
                $"Launch at {launchedAt:yyyy-MM-dd HH:mm:ss} UTC",
                $"Executable: {plan.Executable}",
                (exitCode, restarted) switch
                {
                    (null, _) => "The loader was still running when Borea stopped watching.",
                    (_, true) => "The loader restarted itself. Its new process was still running when Borea stopped watching.",
                    ({ } code, _) => $"The loader exited with code {LoaderExitCode.Describe(code, windows)}.",
                },
                string.Empty,
            };
            File.WriteAllLines(path, header.Concat(output));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // the log is a convenience, a launch result does not depend on it
        }
    }

    private static TimeSpan Min(TimeSpan left, TimeSpan right) => left < right ? left : right;

    public bool IsRunning(Guid instanceId)
    {
        lock (_gate)
        {
            FindRecordedLaunches();
            _launches.Forget(ended: true, HasEnded);
            return _running.ContainsKey(instanceId);
        }
    }

    /// <summary>
    /// A crash log counts when it names the process and was written after the launch, or for a launch that an
    /// earlier Borea started, after the process started, because a later process can get the same id.
    /// </summary>
    public bool HasCrashed(Guid instanceId)
    {
        int processId;
        DateTime? since;
        lock (_gate)
        {
            if (!_running.TryGetValue(instanceId, out var process))
                return false;

            processId = process.Id;
            since = _starts.TryGetValue(instanceId, out var start) ? start.CrashLogAtLaunch : process.StartedAt;
        }

        return GameLogFiles.FindCrashLogs(_pathProvider.GetInstanceGameLogPath(instanceId))
            .Any(log => log.ProcessId == processId && (since is null || log.File.LastWriteTimeUtc > since));
    }

    public async Task<bool> EndAsync(Guid instanceId, CancellationToken cancellationToken = default)
    {
        IStartedProcess? process;
        lock (_gate)
        {
            FindRecordedLaunches();
            _launches.Forget(ended: true, HasEnded);
            if (!_running.TryGetValue(instanceId, out process))
                return false;
        }

        try
        {
            process.Kill();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException or AggregateException)
        {
            // a process that exited on its own while the player decided also lands here, so the launch decides the answer
            _log?.Write($"Borea could not end process {process.Id} of instance {instanceId}.", exception);
            return !IsRunning(instanceId);
        }

        _log?.Write($"Borea ended process {process.Id} of instance {instanceId} and the processes that it started.");
        try
        {
            // the streams close a moment after the end, and only then is the launch over
            await process.WaitForExitAsync(EndWait, cancellationToken).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // another call saw the end first and released the handle
        }

        return !IsRunning(instanceId);
    }

    /// <summary>
    /// Takes over the launches that an earlier Borea recorded and that still run, once for the shared launches. Borea
    /// can close while the game runs, and without this a Borea that opens again would start the same instance a second
    /// time or change its mods under the running game. Called under the gate.
    /// </summary>
    private void FindRecordedLaunches()
    {
        if (_launches.RecordsRead)
            return;

        _launches.RecordsRead = true;
        foreach (var record in RunningGameRecords.Read(_pathProvider.GetRunningGamesPath()))
        {
            if (_running.ContainsKey(record.InstanceId) || _starter.Find(record.ProcessId, record.StartedAt) is not { } process)
                continue;

            _running[record.InstanceId] = process;
            _log?.Write($"Instance {record.InstanceId} still runs in process {record.ProcessId}, which an earlier Borea started.");
        }
    }

    /// <summary>Writes the launch to the file of running games. A launch does not depend on it, so a failed write is only logged.</summary>
    private void Record(Guid instanceId, IStartedProcess process)
    {
        if (process.StartedAt is not { } startedAt)
            return;

        try
        {
            RunningGameRecords.Put(_pathProvider.GetRunningGamesPath(), new RunningGameRecord(instanceId, process.Id, startedAt), StillRuns);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log?.Write($"Borea could not record that instance {instanceId} runs in process {process.Id}, so a Borea that opens while the game runs can start it again.", exception);
        }
    }

    private bool StillRuns(RunningGameRecord record)
    {
        using var process = _starter.Find(record.ProcessId, record.StartedAt);
        return process is not null;
    }

    /// <summary>
    /// Whether a launch has ended. After the loader exited, a process that
    /// still holds its streams keeps the launch only while a game process
    /// runs, because then that process is the restart. A browser or a file
    /// manager that the game opened before it closed does not keep it.
    /// </summary>
    private bool HasEnded(IStartedProcess process) => process.HasEnded || (process.HasExited && !_isGameRunning());

    /// <summary>Releases the handles, unless the launches are shared. The processes keep running.</summary>
    public void Dispose()
    {
        if (!_ownsLaunches)
            return;

        lock (_gate)
        {
            _launches.Forget(ended: false);
        }
    }
}
