using Avalonia;
using Avalonia.Headless;

namespace Borea.UI.Tests;

/// <summary>
/// The one headless Avalonia session of the test process, for tests that need Avalonia running, such as
/// reading the library's embedded assets.
/// </summary>
internal static class HeadlessApp
{
    private static readonly Lazy<HeadlessUnitTestSession> Instance =
        new(() => HeadlessUnitTestSession.StartNew(typeof(HeadlessApp)), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Runs <paramref name="body"/> on the headless thread.</summary>
    public static Task<T> RunAsync<T>(Func<T> body) =>
        Instance.Value.Dispatch(body, CancellationToken.None);

    private static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Application>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
