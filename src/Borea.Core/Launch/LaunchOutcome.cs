namespace Borea.Core.Launch;

public enum LaunchOutcome
{
    /// <summary>The loader process is running.</summary>
    Started = 0,

    /// <summary>No loader was given, and the game cannot be started for an instance without one.</summary>
    NoLoader = 1,

    /// <summary>The loader's listing does not name what to run.</summary>
    NoLaunchTarget = 2,

    /// <summary>The loader's listing does not say how the loader takes an instance.</summary>
    NoInstanceHandover = 3,

    /// <summary>No directory is configured for the loader.</summary>
    NoLoaderDirectory = 4,

    /// <summary>The executable the listing names is not in the loader directory.</summary>
    LaunchTargetMissing = 5,

    /// <summary>A launch this launcher started for the instance is still running.</summary>
    AlreadyRunning = 6,

    /// <summary>The operating system refused to start the process.</summary>
    StartFailed = 7,

    /// <summary>The loader runs through dotnet on this system, and no dotnet host was found.</summary>
    DotnetMissing = 8,

    /// <summary>The loader started, then stopped with an error before the game came up.</summary>
    ExitedEarly = 9,

    /// <summary>The launch arguments contain the flag the loader reads the instance root from.</summary>
    HandoverFlagInArguments = 10,

    /// <summary>The loader's start entry for this platform names a runtime that Borea does not know.</summary>
    UnknownRuntime = 11,

    /// <summary>The loader's start entry for this platform has a key that Borea does not know.</summary>
    UnknownPlatformKey = 12,

    /// <summary>The game folder holds the Windows build, which Borea cannot start on this system.</summary>
    WindowsBuild = 13,

    /// <summary>The loader takes the instance only through a flag, and the Wine wrapper that starts it passes no arguments.</summary>
    WrapperNeedsVariable = 14,

    /// <summary>The launch has arguments, and the Wine wrapper that starts the loader passes none.</summary>
    WrapperArguments = 15,

    /// <summary>The loader's start entry for Windows needs a runtime, and the Wine wrapper starts only the file itself.</summary>
    WrapperRuntime = 16,

    /// <summary>A path that the loader in the Wine prefix needs is on no drive of the prefix.</summary>
    PathOutsidePrefix = 17,

    /// <summary>A launch this launcher started through the same Wine wrapper is still running.</summary>
    WrapperBusy = 18,

    /// <summary>The loader needs a shared .NET runtime, and the Wine prefix of the wrapper that starts it has none that fits.</summary>
    WrapperRuntimeMissing = 19,

    /// <summary>The instance keeps a game build whose folder is gone or holds another build.</summary>
    GameBuildMissing = 20,

    /// <summary>The instance keeps a game build, and the loader's listing names no game path that Borea can write.</summary>
    LoaderTakesNoGamePath = 21,

    /// <summary>A game runs, and the loader's configuration names another game folder that a restart of that game would read.</summary>
    OtherBuildRunning = 22,

    /// <summary>Borea cannot read or parse the loader's configuration, so it cannot tell which game folder the file names.</summary>
    LoaderConfigurationUnreadable = 23,

    /// <summary>The game folder of the instance holds no KSA.dll, so the loader would find no game there.</summary>
    NotGameFolder = 24,

    /// <summary>A Windows Application Control policy, such as Smart App Control, blocked the file that Borea started.</summary>
    BlockedByApplicationControl = 25,
}
