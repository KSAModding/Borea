using Borea.Core.Instances;
using Borea.Core.Mods;

namespace Borea.Core.Launch;

/// <summary>
/// Starts the game for one instance through its mod loader.
/// </summary>
public interface ILauncher
{
    /// <summary>
    /// Starts the loader with the instance handover, then the saved
    /// <see cref="Instance.LaunchArguments"/>, then <paramref name="arguments"/>
    /// for this launch only. For a Windows build in a Wine wrapper on macOS,
    /// it starts the launcher of the wrapper with the loader's file and gives
    /// the instance only through the variable of the handover, because the
    /// wrapper passes no arguments. It refuses launch arguments there, and it
    /// refuses a loader whose runtimeconfig.json names a .NET runtime that
    /// the prefix does not have. Right before the start, it writes the game
    /// folder of the instance to the game path of the loader's configuration
    /// when the file holds another value. While a game runs and the file names
    /// another folder, it refuses the start, because the loader reads the file
    /// again when it restarts that game. A configuration that it cannot read
    /// or parse refuses the start.
    /// </summary>
    /// <exception cref="InvalidOperationException">The loader's configuration cannot be written.</exception>
    /// <exception cref="IOException">The loader's configuration cannot be replaced.</exception>
    LaunchResult Launch(Instance instance, ModMetadata? loader, IReadOnlyList<string>? arguments = null);

    /// <summary>
    /// Starts the loader from <paramref name="loaderDirectory"/>, the folder of
    /// the loader version that the instance uses, and otherwise does what
    /// <see cref="Launch(Instance, ModMetadata?, IReadOnlyList{string}?)"/> does.
    /// Null starts the folder that the settings record for the loader.
    /// <paramref name="isAdopted"/> says that the player made the folder, so
    /// a game path that the player set there stays while it names a KSA.dll
    /// that exists. A value that names a kept build does not stay, and
    /// neither does a host path of the game of the instance that a loader in
    /// a Wine prefix cannot open. An instance on a kept build
    /// still gets the folder of its build, and the game path of the player
    /// comes back when that game ends. This default ignores the
    /// folder, so every launcher that starts a process or passes a launch on
    /// must implement it.
    /// </summary>
    LaunchResult Launch(Instance instance, ModMetadata? loader, string? loaderDirectory, IReadOnlyList<string>? arguments, bool isAdopted = false) =>
        Launch(instance, loader, arguments);

    /// <summary>
    /// Watches a launch that <see cref="Launch"/> just started until the game
    /// comes up, the loader stops, or the startup window ends. A loader that
    /// stops with a non-zero exit code in that time turns the result into
    /// <see cref="LaunchOutcome.ExitedEarly"/>, with its output and the mod it
    /// likely stopped on. For a launch through a Wine wrapper, only the game
    /// log decides, because the exit code of the wrapper says nothing about the
    /// game. A wrapper that stops before the log appears gives
    /// <see cref="LaunchOutcome.ExitedEarly"/> with <see cref="LaunchResult.Wine"/>
    /// set and no mod blamed. Any other result is returned as it is. A start
    /// that stopped early writes the game path back the way
    /// <see cref="WatchExitAsync"/> does.
    /// </summary>
    Task<LaunchResult> WatchStartAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default);

    /// <summary>
    /// Waits until the process of a launch that <see cref="WatchStartAsync"/>
    /// reported as started ends, and says how it ended. Only a process that
    /// ends with an error can be <see cref="GameExitKind.Crashed"/>, and only
    /// with a crash log of its own run, so a quit and a restart that exit with
    /// 0 are <see cref="GameExitKind.Closed"/>, and so is the crash of a new
    /// process that a restart started. When the launch started a kept build,
    /// no KSA or mod loader process runs any more, and the loader's game path
    /// still names the kept folder, it writes the game folder of the settings
    /// back, or in a folder that the player made the game path that the
    /// player had set there, so a Borea that does not write the file before each start does
    /// not start the kept build. A write that fails is logged and changes no
    /// result.
    /// </summary>
    Task<GameExit> WatchExitAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a launch this launcher started for the instance is still
    /// running. A loader that restarts itself keeps its launch running while
    /// the new process runs. A launch from an earlier session and a game
    /// started by hand are not seen.
    /// </summary>
    bool IsRunning(Guid instanceId);

    /// <summary>
    /// Whether the game of a launch that still runs for the instance wrote a crash log for the process of that
    /// launch after it started, so the game crashed and the process did not end. This default sees no crash, so every
    /// launcher that starts a process or passes a launch on must implement it.
    /// </summary>
    bool HasCrashed(Guid instanceId) => false;

    /// <summary>
    /// Ends the process of the launch that this launcher started for the instance, and every process that it started,
    /// then waits a short time for the end. It never ends a process that it did not start or that it cannot match by
    /// its id and start time. True when the instance no longer runs. This default ends nothing, so every launcher that
    /// starts a process or passes a launch on must implement it.
    /// </summary>
    Task<bool> EndAsync(Guid instanceId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
