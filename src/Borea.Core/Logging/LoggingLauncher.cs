using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.Mods;

namespace Borea.Core.Logging;

public sealed class LoggingLauncher : ILauncher, IDisposable
{
    private readonly IBoreaLog _log;

    public ILauncher Inner { get; }

    public LoggingLauncher(ILauncher inner, IBoreaLog log)
    {
        Inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public LaunchResult Launch(Instance instance, ModMetadata? loader, IReadOnlyList<string>? arguments = null) =>
        Launch(instance, loader, loaderDirectory: null, arguments);

    public LaunchResult Launch(Instance instance, ModMetadata? loader, string? loaderDirectory, IReadOnlyList<string>? arguments, bool isAdopted = false)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var target = $"instance {instance.InstanceId} with {loader?.ModId ?? "no loader"}";
        LaunchResult result;
        try
        {
            result = Inner.Launch(instance, loader, loaderDirectory, arguments, isAdopted);
        }
        catch (Exception exception)
        {
            _log.Write($"Launch of {target} failed.", exception);
            throw;
        }

        var plan = result.Plan is not null ? " " + Describe(result.Plan) : DescribeArguments(instance.LaunchArguments.Concat(arguments ?? []).ToList());
        _log.Write(result.Started
            ? $"Launch of {target} started process {result.ProcessId}.{plan}"
            : $"Launch of {target} did not start, {result.Outcome}: {result.Message}{plan}");
        return result;
    }

    public async Task<LaunchResult> WatchStartAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var result = await Inner.WatchStartAsync(instance, started, cancellationToken).ConfigureAwait(false);
        if (result.Outcome == LaunchOutcome.ExitedEarly)
        {
            var blamed = (result.CrashCause, result.BlamedModId) switch
            {
                (LoaderCrashCause.GameAssembly, _) => "cannot load a game assembly, so the loader was made for another game build",
                (LoaderCrashCause.GameNotFound, _) => "found no KSA.dll at its game path",
                (LoaderCrashCause.BlockedByApplicationControl, _) => $"a Windows Application Control policy blocked {result.BlockedFile ?? "a file it loads"}",
                (LoaderCrashCause.ModLoading, null) => "stopped while loading mods, no mod found",
                (LoaderCrashCause.ModLoading, var modId) => $"stopped while loading mods, likely {modId}",
                (_, null) => "no mod named",
                (_, var modId) => $"blames {modId}",
            };
            if (result.OtherBlamedModIds.Count > 0)
                blamed += $", game assemblies that this build does not have are also needed by {string.Join(", ", result.OtherBlamedModIds)}";
            var exitCode = result.ExitCode is { } code ? LoaderExitCode.Describe(code, OperatingSystem.IsWindows()) : "unknown";
            _log.Write($"Launch of instance {instance.InstanceId} stopped early with exit code {exitCode}, {blamed}. Last output:{Environment.NewLine}{string.Join(Environment.NewLine, result.Output)}");
        }

        return result;
    }

    public async Task<GameExit> WatchExitAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var exit = await Inner.WatchExitAsync(instance, started, cancellationToken).ConfigureAwait(false);
        if (exit.ExitCode is not { } code)
            return exit;

        var exitCode = LoaderExitCode.Describe(code, OperatingSystem.IsWindows());
        _log.Write(exit.Crash is { AfterShutdown: true } shutdown
            ? $"The game of instance {instance.InstanceId} closed, and then the mod loader failed in its clean up with exit code {exitCode}. Crash log: {shutdown.LogPath}. {shutdown.Exception ?? "No exception in the log."}"
            : exit.Crash is { } crash
            ? $"The game of instance {instance.InstanceId} crashed with exit code {exitCode}, {(crash.BlamedModId is { } modId ? $"blames {modId}" : "no mod named")}. Crash log: {crash.LogPath}. {crash.Exception ?? "No exception in the log."}"
            : $"The game of instance {instance.InstanceId} closed with exit code {exitCode}.");
        return exit;
    }

    public bool IsRunning(Guid instanceId) => Inner.IsRunning(instanceId);

    public bool HasCrashed(Guid instanceId) => Inner.HasCrashed(instanceId);

    // the launcher logs each end with the id of the process that it ended
    public Task<bool> EndAsync(Guid instanceId, CancellationToken cancellationToken = default) => Inner.EndAsync(instanceId, cancellationToken);

    public void Dispose()
    {
        if (Inner is IDisposable disposable)
            disposable.Dispose();
    }

    internal static string Describe(LaunchPlan plan)
    {
        var arguments = plan.Arguments.Count == 0 ? "none" : ArgumentLine.Join(plan.Arguments);
        var variables = plan.EnvironmentVariables.Count == 0 ? "none" : string.Join(" ", plan.EnvironmentVariables.Select(pair => $"{pair.Key}=\"{pair.Value}\""));
        return $"Executable: \"{plan.Executable}\". Arguments: {arguments}. Environment: {variables}. Working directory: \"{plan.WorkingDirectory}\".";
    }

    private static string DescribeArguments(IReadOnlyList<string> arguments)
        => arguments.Count == 0 ? "" : $" Arguments: {ArgumentLine.Join(arguments)}.";
}
