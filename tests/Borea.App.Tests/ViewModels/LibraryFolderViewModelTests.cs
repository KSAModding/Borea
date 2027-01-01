using Borea.App.ViewModels;
using Borea.Core.History;
using Borea.Core.Instances;

namespace Borea.App.Tests.ViewModels;

public sealed class LibraryFolderViewModelTests : IDisposable
{
    private readonly string _library = Path.Combine(Path.GetTempPath(), "BoreaAppLibrary_" + Guid.NewGuid());

    [Fact]
    public async Task LibraryFolder_NothingSaved_IsTheDefaultFolder()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        Assert.Equal(harness.Root, harness.ViewModel.LibraryFolder);
        Assert.True(harness.ViewModel.IsDefaultLibraryFolder);
    }

    [Fact]
    public async Task ChangeLibraryFolder_MovesTheInstancesAndRebuildsTheServices()
    {
        using var harness = await ViewModelHarness.CreateAsync(seed: services => services.Instances.CreateAsync("Alpha", InstanceSource.Custom.Value));
        var viewModel = harness.ViewModel;

        await viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);

        Assert.Null(viewModel.LibraryFolderError);
        Assert.Equal(harness.Localization.FormatLibraryFolderMoved(_library), viewModel.LibraryFolderMessage);
        Assert.False(viewModel.IsChangingLibraryFolder);
        Assert.Null(viewModel.LibraryFolderProgressText);
        Assert.Equal(_library, viewModel.LibraryFolder);
        Assert.False(viewModel.IsDefaultLibraryFolder);
        Assert.Equal(Path.Combine(_library, "Instances"), viewModel.InstancesFolder);
        Assert.Equal(_library, harness.Services.Settings.LibraryFolderPath);
        Assert.Equal("Alpha", Assert.Single(viewModel.Instances).Name);

        await viewModel.UseDefaultLibraryFolderCommand.ExecuteAsync(null);

        Assert.Null(viewModel.LibraryFolderError);
        Assert.Equal(harness.Root, viewModel.LibraryFolder);
        Assert.True(viewModel.IsDefaultLibraryFolder);
        Assert.Equal("Alpha", Assert.Single(viewModel.Instances).Name);
    }

    [Fact]
    public async Task ChangeLibraryFolder_StopsAPreviewThatStillReads_MovesAfterItEnded_AndMakesItAgain()
    {
        using var harness = await UserContentViewModelTests.VehicleHarnessAsync();
        var viewModel = harness.ViewModel;
        var (service, held) = await VehiclePreviewViewModelTests.OpenRoverWithHeldLoadAsync(viewModel);
        var first = viewModel.VehiclePreview!;

        var change = viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);

        Assert.Null(viewModel.VehiclePreview);
        Assert.True(Assert.Single(service.LoadTokens).Token.IsCancellationRequested);
        Assert.True(viewModel.IsChangingLibraryFolder);
        Assert.Null(viewModel.LibraryFolderProgressText);
        Assert.False(change.IsCompleted);

        // no preview starts while the folders move
        viewModel.LatestVersion = new VersionItem(viewModel, viewModel.LatestVersion!.Release);
        Assert.Null(viewModel.VehiclePreview);

        held.SetResult(service.Ready(new FakeAssets()));
        await change;
        await viewModel.WhenVehiclePreviewLoadedAsync();

        Assert.Null(viewModel.LibraryFolderError);
        Assert.Equal(_library, viewModel.LibraryFolder);
        Assert.NotNull(viewModel.VehiclePreview);
        Assert.NotSame(first, viewModel.VehiclePreview);
    }

    [Fact]
    public async Task ChangeLibraryFolder_ShowsEveryAttemptInTheTaskHistoryAndAsAToast()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;

        await viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);
        await viewModel.ChangeLibraryFolderCommand.ExecuteAsync(Path.Combine(_library, "Inner"));

        var changes = viewModel.Tasks.History.Where(task => task.Kind == TaskKind.LibraryFolderChange).ToList();
        Assert.Equal([TaskState.Failed, TaskState.Finished], changes.Select(task => task.State));
        var (refused, moved) = (changes[0], changes[1]);
        Assert.EndsWith(Path.GetFileName(_library), moved.Title);
        Assert.Equal(viewModel.LibraryFolderError, refused.FailureReason);
        Assert.DoesNotContain(viewModel.Tasks.Running, task => task.Kind == TaskKind.LibraryFolderChange);
        Assert.Contains(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.FormatToastLibraryFolderChanged(moved.Subject!));
        Assert.Contains(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.FormatToastLibraryFolderFailed(refused.Subject!));
    }

    [Fact]
    public async Task ChangeLibraryFolder_FolderInsideTheLibrary_ShowsWhyAndKeepsTheFolder()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;

        await viewModel.ChangeLibraryFolderCommand.ExecuteAsync(Path.Combine(harness.Root, "Library"));

        Assert.Equal(harness.Localization.FormatLibraryFolderInsideCurrent(harness.Root), viewModel.LibraryFolderError);
        Assert.Null(viewModel.LibraryFolderMessage);
        Assert.Equal(harness.Root, viewModel.LibraryFolder);
    }

    [Fact]
    public async Task LaunchWhileTheLibraryFolderChanges_IsRefused()
    {
        using var harness = await ViewModelHarness.CreateAsync(seed: async services =>
        {
            var instance = (await services.Instances.CreateAsync("Alpha", InstanceSource.Custom.Value)).Instance;
            await services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        });
        var viewModel = harness.ViewModel;
        viewModel.IsChangingLibraryFolder = true;

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.LibraryFolderBusy, viewModel.LaunchMessage);
        Assert.False(viewModel.IsLaunching);
    }

    [Fact]
    public async Task InstallWhileTheLibraryFolderChanges_IsRefused()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var item = await AfcRowAsync(harness);
        harness.ViewModel.IsChangingLibraryFolder = true;

        await item.InstallCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.LibraryFolderBusy, item.InstallError);
        Assert.False(item.Install.IsInstalling);
        Assert.Null(item.PendingPlan);
    }

    [Fact]
    public async Task ChangeLibraryFolder_WhileAnInstallRuns_IsRefused()
    {
        using var download = new ManualResetEventSlim();
        var downloading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var harness = await ViewModelHarness.CreateAsync(respond: request =>
        {
            if (IsAfcDownload(request.RequestUri!))
            {
                downloading.TrySetResult();
                download.Wait(TimeSpan.FromSeconds(30));
            }
            return null;
        });
        var viewModel = harness.ViewModel;
        var item = await AfcRowAsync(harness);
        await item.InstallCommand.ExecuteAsync(null);

        var install = item.ConfirmInstallCommand.ExecuteAsync(null);
        await downloading.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);
        download.Set();
        await install;

        Assert.Equal(harness.Localization.LibraryFolderWaitForTask, viewModel.LibraryFolderError);
        Assert.Equal(harness.Root, viewModel.LibraryFolder);
        Assert.False(Directory.Exists(_library));
        var refused = Assert.Single(viewModel.Tasks.History, task => task.Kind == TaskKind.LibraryFolderChange);
        Assert.Equal((TaskState.Failed, harness.Localization.LibraryFolderWaitForTask), (refused.State, refused.FailureReason));
    }

    [Fact]
    public async Task StopLibraryFolderChange_ReturnsWhenTheChangeEnded_WithTheLibraryInOnePlace()
    {
        using var harness = await ViewModelHarness.CreateAsync(seed: services => services.Instances.CreateAsync("Alpha", InstanceSource.Custom.Value));
        var viewModel = harness.ViewModel;

        var change = viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);
        await viewModel.StopLibraryFolderChangeAsync();

        // the stop can come before or after Borea saved the new folder, and either way the library is whole in one place
        Assert.False(viewModel.IsChangingLibraryFolder);
        Assert.Equal(viewModel.LibraryFolder == _library, Directory.Exists(Path.Combine(_library, "Instances")));
        Assert.Equal("Alpha", Assert.Single(viewModel.Instances).Name);
        await change;
    }

    [Fact]
    public async Task ChangeLibraryFolder_WhileBoreaCloses_DoesNothing()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.StopInstallsAsync();

        await viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);

        Assert.Equal(harness.Root, viewModel.LibraryFolder);
        Assert.False(Directory.Exists(_library));
    }

    [Fact]
    public async Task CloseNow_WhileTheLibraryFolderChanges_ListsAndLogsTheChange()
    {
        using var release = new ManualResetEventSlim();
        var checking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var harness = await ViewModelHarness.CreateAsync();
        harness.IsOtherBoreaRunning = () =>
        {
            checking.TrySetResult();
            release.Wait(TimeSpan.FromSeconds(30));
            return true;
        };
        var viewModel = harness.ViewModel;
        var endedApp = 0;
        viewModel.EndApp = () => endedApp++;
        var change = viewModel.ChangeLibraryFolderCommand.ExecuteAsync(_library);
        await checking.Task.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.False(viewModel.RequestClose(() => { }));
        Assert.False(viewModel.RequestClose(() => { }));
        var task = Assert.Single(viewModel.CloseWaitsFor);
        Assert.Equal(TaskKind.LibraryFolderChange, task.Kind);
        Assert.False(viewModel.CloseStopsInstall);

        viewModel.CloseNowCommand.Execute(null);

        Assert.Equal(1, endedApp);
        Assert.EndsWith($"Closed at once before these tasks ended: LibraryFolderChange {task.Subject}.", harness.Services.Log.ReadRecentLines(5)[^1], StringComparison.Ordinal);
        release.Set();
        await change;
    }

    private static async Task<DiscoverItem> AfcRowAsync(ViewModelHarness harness)
    {
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.EnsureDiscoverLoadedAsync();
        return harness.ViewModel.DiscoverItems.Single(row => row.ModId == "AdvancedFlightComputer");
    }

    private static bool IsAfcDownload(Uri uri) => uri.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal);

    public void Dispose()
    {
        if (Directory.Exists(_library))
            Directory.Delete(_library, recursive: true);
    }
}
