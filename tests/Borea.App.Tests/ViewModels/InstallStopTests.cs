using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Borea.App.Localization;
using Borea.App.ViewModels;
using Borea.Core.History;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.Core.Planning;

namespace Borea.App.Tests.ViewModels;

public sealed class InstallStopTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly TaskCompletionSource _downloading = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource _hang = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public void CancelText_AfterTheDownload_SaysThatTheModFinishesFirst()
    {
        var (localization, run) = NewRun();
        Assert.Equal(localization.LibraryCancel, run.CancelText);

        run.StopCommand.Execute(null);
        Assert.Equal(localization.InstallStopping, run.CancelText);
        Assert.False(run.StopCommand.CanExecute(null));

        run.IsFinishingMod = true;
        Assert.Equal(localization.InstallStoppingAfterMod, run.CancelText);
        Assert.True(run.InstallStop.IsRequested);
    }

    [Fact]
    public void ShowReport_AfterTheRunEnded_DoesNothing()
    {
        var (_, run) = NewRun();
        run.End();

        var shown = false;
        run.ShowReport(() => shown = true);

        Assert.False(shown);
    }

    [Fact]
    public async Task End_WhileAReportRuns_WaitsUntilTheReportIsDone()
    {
        var (_, run) = NewRun();
        using var reporting = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var status = "Downloading";
        var report = Task.Run(() => run.ShowReport(() =>
        {
            reporting.Set();
            release.Wait(Timeout);
            status = "Downloading AdvancedFlightComputer 0.7.5";
        }));
        Assert.True(reporting.Wait(Timeout));

        var end = Task.Run(() =>
        {
            run.End();
            status = "Install cancelled.";
        });
        await Task.WhenAny(end, Task.Delay(TimeSpan.FromMilliseconds(200)));
        Assert.False(end.IsCompleted);

        release.Set();
        await Task.WhenAll(report, end).WaitAsync(Timeout);
        Assert.Equal("Install cancelled.", status);
    }

    private static (LocalizationService Localization, InstallRun Run) NewRun()
    {
        var localization = new LocalizationService(CultureInfo.GetCultureInfo("en"));
        var task = new TaskRegistry(localization, () => null, () => null, _ => Task.CompletedTask).Start(TaskKind.ModInstall, null, null, null, null, null, TaskState.Running);
        return (localization, new InstallRun(localization, task));
    }

    [Theory]
    [InlineData(InstallPhase.Downloading)]
    [InlineData(InstallPhase.Extracting)]
    public void IsPlanning_EndsWithTheFirstReport(InstallPhase phase)
    {
        var (_, run) = NewRun();
        Assert.True(run.IsPlanning);
        var changed = new List<string?>();
        run.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        run.Report(new InstallProgress("first", ModVersion.Parse("1.0.0"), phase, null), null);

        Assert.False(run.IsPlanning);
        Assert.Contains(nameof(InstallRun.IsPlanning), changed);
    }

    [Fact]
    public async Task Stop_DuringThePlan_EndsTheRunWithoutAnError()
    {
        var planning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var harness = await ViewModelHarness.CreateAsync(wrapInstallPlanner: _ => new PlannerThatWaitsForTheStop(planning));
        var (_, item) = await DiscoverRowAsync(harness);

        var install = item.InstallCommand.ExecuteAsync(null);
        await planning.Task.WaitAsync(Timeout);
        item.Install.Run!.StopCommand.Execute(null);
        await install.WaitAsync(Timeout);

        Assert.False(item.Install.IsInstalling);
        Assert.Null(item.InstallError);
        Assert.Equal(harness.Localization.InstallStopped, item.ProgressStatus);
        Assert.Equal(TaskState.Stopped, harness.ViewModel.Tasks.History[0].State);
    }

    [Fact]
    public async Task PlanStoppedAtTheSearchLimit_ShowsTheMessageWithoutAModId()
    {
        var message = new PlanningMessage("planning", PlanningMessageKind.SearchLimit) { Limit = 100_000, Value = "AdvancedFlightComputer" };
        using var harness = await ViewModelHarness.CreateAsync(wrapInstallPlanner: _ => new FixedPlanner(message));
        var (_, item) = await DiscoverRowAsync(harness);

        await item.InstallCommand.ExecuteAsync(null);

        Assert.Equal(PlanningText.Message(message), item.InstallError);
    }

    [Fact]
    public void PauseButton_WorksWhileAModDownloads()
    {
        var (localization, run) = NewRun();
        Assert.False(run.TogglePauseCommand.CanExecute(null));

        run.Report(new InstallProgress("first", ModVersion.Parse("1.0.0"), InstallPhase.Downloading, null), null);
        Assert.True(run.TogglePauseCommand.CanExecute(null));
        Assert.Equal(localization.InstallPause, run.PauseText);

        run.Report(new InstallProgress("first", ModVersion.Parse("1.0.0"), InstallPhase.Extracting, null), null);
        Assert.False(run.TogglePauseCommand.CanExecute(null));
    }

    [Fact]
    public async Task Pause_DuringTheDownload_ShowsThePausedTaskAndResumeFinishesTheInstall()
    {
        var archive = Archive("AdvancedFlightComputer");
        var half = archive.Length / 2;
        var ranges = new List<RangeHeaderValue?>();
        using var harness = await ViewModelHarness.CreateAsync(
            respond: request =>
            {
                if (request.RequestUri?.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal) != true)
                    return null;

                ranges.Add(request.Headers.Range);
                return request.Headers.Range is null ? FirstHalf(archive) : SecondHalf(archive);
            },
            editSnapshot: snapshot => snapshot
                .Replace("AD14E4FE8111F4DAE8406D50459B7E5C42D58F1E01F549636946922CF72AE9E6", Convert.ToHexString(SHA256.HashData(archive)), StringComparison.Ordinal)
                .Replace("\"size\": 129696", $"\"size\": {archive.Length}", StringComparison.Ordinal));
        var viewModel = harness.ViewModel;
        var (instance, item) = await ConfirmingInstallAsync(harness);

        var install = item.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        var run = item.Install.Run!;
        var task = Assert.Single(viewModel.Tasks.Running);
        await WaitUntilAsync(() => run.IsDownloading && task.Progress > 0);
        run.TogglePauseCommand.Execute(null);

        Assert.True(run.IsPaused);
        Assert.Equal(harness.Localization.InstallResume, run.PauseText);
        await WaitUntilAsync(() => task.State == TaskState.Paused);
        Assert.Equal(harness.Localization.TaskPaused, task.StateText);
        Assert.Equal(harness.Localization.FormatInstallPaused("Advanced Flight Computer 0.7.5"), task.Step);
        var size = harness.Localization.FormatInstallSize(InstallProgressText.Number(half), InstallProgressText.Number(archive.Length) + " MB");
        Assert.Equal($"{harness.Localization.TaskPaused}, {size}", run.Detail);
        Assert.Equal((InstallMarkState.Paused, true), (run.Mark.State, run.Mark.IsMuted));
        Assert.Null(item.ProgressStatus);
        Assert.True(viewModel.Tasks.HasProgress);
        Assert.Equal(100.0 * half / archive.Length, viewModel.Tasks.Progress, 3);
        Assert.Empty(viewModel.Toasts.Items);

        harness.Localization.TrySetCulture("de");
        Assert.Equal(harness.Localization.FormatInstallPaused("Advanced Flight Computer 0.7.5"), task.Step);

        run.TogglePauseCommand.Execute(null);
        await install;

        Assert.Equal(2, ranges.Count);
        Assert.Equal(half, Assert.Single(ranges[1]!.Ranges).From);
        Assert.Null(item.InstallError);
        Assert.Equal("AdvancedFlightComputer", Assert.Single((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods).ModId);
        Assert.Equal(TaskState.Finished, task.State);
        Assert.Single(viewModel.Toasts.Items);
    }

    [Fact]
    public async Task Stop_WhilePaused_StopsTheInstall()
    {
        var archive = Archive("AdvancedFlightComputer");
        using var harness = await ViewModelHarness.CreateAsync(
            respond: request => request.RequestUri?.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal) == true ? FirstHalf(archive) : null);
        var (instance, item) = await ConfirmingInstallAsync(harness);

        var install = item.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        var run = item.Install.Run!;
        await WaitUntilAsync(() => run.IsDownloading);
        run.TogglePauseCommand.Execute(null);
        Assert.True(run.IsPaused);
        run.StopCommand.Execute(null);
        await install;

        Assert.False(run.IsPaused);
        Assert.Equal(harness.Localization.InstallStopped, item.ProgressStatus);
        Assert.Empty((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
        Assert.Equal(TaskState.Stopped, harness.ViewModel.Tasks.History[0].State);
    }

    [Fact]
    public async Task Stop_DuringTheDownload_SaysSoAndInstallsNothing()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: StallArchive);
        var (instance, item) = await ConfirmingInstallAsync(harness);

        var install = item.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        item.Install.Run!.StopCommand.Execute(null);
        await install;

        Assert.False(item.Install.IsInstalling);
        Assert.Null(item.Install.Run);
        Assert.Null(item.InstallError);
        Assert.Equal(harness.Localization.InstallStopped, item.ProgressStatus);
        Assert.Empty((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
        var toast = Assert.Single(harness.ViewModel.Toasts.Items);
        Assert.Equal(harness.Localization.FormatToastInstallStopped(item.Name), toast.Message);
        Assert.False(toast.HasDetail);
    }

    [Fact]
    public async Task StopUpdate_DuringTheDownload_KeepsTheOldVersion()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: StallArchive);
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "AdvancedFlightComputer", activate: true, ownership: ModInstallOwnership.Borea, version: "0.7.4");
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        await viewModel.WhenContentUpdatesCheckedAsync();
        var row = viewModel.ContentGroups.Single().Items.Single();
        await row.UpdateCommand.ExecuteAsync(null);
        Assert.True(row.IsConfirmingUpdate);

        var update = row.ConfirmUpdateCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        row.Install.Run!.StopCommand.Execute(null);
        await update;

        var shown = viewModel.ContentGroups.Single().Items.Single();
        Assert.Equal("0.7.4", shown.Version);
        Assert.Equal(harness.Localization.UpdateStopped, shown.ProgressStatus);
        Assert.Null(shown.InstallError);
        Assert.Equal(ModVersion.Parse("0.7.4"), Assert.Single((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods).Version);
    }

    [Fact]
    public async Task StopPack_DuringTheSecondMember_KeepsTheFirstAndSaysHowFarItGot()
    {
        using var harness = await CreateWithStarterPackAsync();
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await viewModel.LoadAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        viewModel.ShowDiscoverModpacksCommand.Execute(null);
        var pack = Assert.Single(viewModel.DiscoverPacks);
        await pack.InstallCommand.ExecuteAsync(null);
        Assert.True(pack.IsConfirmingInstall);

        var install = pack.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        pack.Install.Run!.StopCommand.Execute(null);
        await install;

        Assert.False(pack.Install.IsInstalling);
        Assert.Null(pack.InstallError);
        Assert.Equal(harness.Localization.FormatInstallStoppedAfter(1, 2), pack.ProgressStatus);
        Assert.Equal("AdvancedFlightComputer", Assert.Single((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods).ModId);
        var toast = Assert.Single(viewModel.Toasts.Items);
        Assert.Equal(harness.Localization.FormatToastInstallStopped(pack.Name), toast.Message);
        Assert.Equal(harness.Localization.FormatToastStoppedInstalled(1, 2), toast.Detail);
    }

    [Fact]
    public async Task StopImport_DuringTheSecondMod_LeavesNoInstanceAndCountsNoModAsInstalled()
    {
        using var harness = await CreateWithStarterPackAsync();
        var viewModel = harness.ViewModel;
        await viewModel.LoadAsync();
        var list = new ModList("Shared", [Entry("AdvancedFlightComputer", "0.7.5"), Entry("MeasureTools", "1.1.10")]);
        await viewModel.BeginImportAsync("shared.toml", harness.Services.ModListFormat.Write(list));

        var import = viewModel.ModListImport!.ConfirmCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        viewModel.InstallCard.Current!.StopCommand.Execute(null);
        await import;

        Assert.Empty(await harness.Services.Instances.GetAllAsync());
        Assert.Contains(harness.Requests, uri => uri.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal));
        var toast = Assert.Single(viewModel.Toasts.Items);
        Assert.Equal(harness.Localization.FormatToastCreateInstanceStopped("Shared"), toast.Message);
        Assert.Null(toast.Detail);

        static ModListEntry Entry(string modId, string version) => new(modId, ModVersion.Parse(version), enabled: true);
    }

    [Fact]
    public async Task StopPackNewInstance_DuringTheSecondMember_KeepsTheInstanceWithTheFirst()
    {
        using var harness = await CreateWithStarterPackAsync();
        var viewModel = harness.ViewModel;
        await viewModel.LoadAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        viewModel.ShowDiscoverModpacksCommand.Execute(null);
        var pack = Assert.Single(viewModel.DiscoverPacks);
        pack.NewInstanceCommand.Execute(null);
        await viewModel.ConfirmNameModalCommand.ExecuteAsync(null);
        Assert.True(pack.IsConfirmingInstall);

        var install = pack.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        pack.Install.Run!.StopCommand.Execute(null);
        await install;

        Assert.Null(pack.InstallError);
        Assert.Equal(harness.Localization.FormatInstallStoppedAfter(1, 2), pack.ProgressStatus);
        var instance = Assert.Single(await harness.Services.Instances.GetAllAsync());
        Assert.Equal("Starter Pack", instance.Name);
        Assert.IsType<InstanceSource.FromModPack>(instance.Source);
        Assert.Equal("AdvancedFlightComputer", Assert.Single(instance.Mods).ModId);
        Assert.Equal(TaskState.Stopped, viewModel.Tasks.History[0].State);
        Assert.Equal("Starter Pack", viewModel.Tasks.History[0].InstanceName);
    }

    [Fact]
    public async Task Install_WhileTheWindowCloses_StopsBeforeTheDownload()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: StallArchive);
        var viewModel = harness.ViewModel;
        var (instance, item) = await ConfirmingInstallAsync(harness);
        await viewModel.StopInstallsAsync().WaitAsync(Timeout);

        await item.ConfirmInstallCommand.ExecuteAsync(null);

        Assert.False(_downloading.Task.IsCompleted);
        Assert.False(viewModel.HasRunningInstalls);
        Assert.Equal(harness.Localization.InstallStopped, item.ProgressStatus);
        Assert.Empty((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
    }

    [Fact]
    public async Task StopInstalls_ReturnsOnceTheRunningInstallStopped()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: StallArchive);
        var viewModel = harness.ViewModel;
        var (_, item) = await ConfirmingInstallAsync(harness);
        var install = item.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        Assert.True(viewModel.HasRunningInstalls);

        await viewModel.StopInstallsAsync().WaitAsync(Timeout);

        Assert.True(viewModel.IsClosing);
        Assert.False(viewModel.HasRunningInstalls);
        await install;
        Assert.Equal(harness.Localization.InstallStopped, item.ProgressStatus);
    }

    [Fact]
    public async Task Close_WhileAnInstallDoesNotStop_WaitsAndTheSecondRequestOpensTheModal()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: HangArchive);
        var viewModel = harness.ViewModel;
        var (task, install) = await HangingInstallAsync(harness);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.False(viewModel.RequestClose(closed.SetResult));
        Assert.True(viewModel.IsClosing);
        Assert.False(viewModel.IsCloseNowOpen);

        Assert.False(viewModel.RequestClose(closed.SetResult));
        Assert.True(viewModel.IsCloseNowOpen);
        Assert.Same(task, Assert.Single(viewModel.CloseWaitsFor));
        Assert.True(viewModel.CloseStopsInstall);
        Assert.False(viewModel.IsCloseWaitingForHistory);
        Assert.False(closed.Task.IsCompleted);

        _hang.SetResult();
        await install;
        await closed.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task KeepWaiting_ClosesTheModalAndTheWindowClosesOnceTheInstallEnds()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: HangArchive);
        var viewModel = harness.ViewModel;
        var (_, install) = await HangingInstallAsync(harness);
        var closed = 0;
        var windowClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var endedApp = false;
        viewModel.EndApp = () => endedApp = true;
        viewModel.RequestClose(() => { closed++; windowClosed.TrySetResult(); });
        viewModel.RequestClose(() => { closed++; windowClosed.TrySetResult(); });

        viewModel.KeepWaitingCommand.Execute(null);

        Assert.False(viewModel.IsCloseNowOpen);
        Assert.True(viewModel.HasRunningInstalls);
        _hang.SetResult();
        await install;
        await windowClosed.Task.WaitAsync(Timeout);
        Assert.Equal(1, closed);
        Assert.False(endedApp);
    }

    [Fact]
    public async Task CloseNow_LogsTheUnfinishedInstallAndEndsTheApp()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: HangArchive);
        var viewModel = harness.ViewModel;
        var (task, install) = await HangingInstallAsync(harness);
        var closed = false;
        var endedApp = 0;
        viewModel.EndApp = () => endedApp++;
        viewModel.RequestClose(() => closed = true);
        viewModel.RequestClose(() => closed = true);

        viewModel.CloseNowCommand.Execute(null);

        Assert.Equal(1, endedApp);
        Assert.False(viewModel.IsCloseNowOpen);
        Assert.True(viewModel.RequestClose(() => closed = true));
        Assert.False(closed);
        Assert.EndsWith($"Closed at once before these tasks ended: ModInstall {task.Subject}.", harness.Services.Log.ReadRecentLines(5)[^1], StringComparison.Ordinal);

        _hang.SetResult();
        await install;
    }

    [Fact]
    public async Task Close_WhenTheInstallEndsWhileTheModalIsOpen_ClosesTheWindowAndTheModal()
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: HangArchive);
        var viewModel = harness.ViewModel;
        var (_, install) = await HangingInstallAsync(harness);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var endedApp = false;
        viewModel.EndApp = () => endedApp = true;
        viewModel.RequestClose(closed.SetResult);
        viewModel.RequestClose(closed.SetResult);
        Assert.True(viewModel.IsCloseNowOpen);

        _hang.SetResult();
        await install;
        await closed.Task.WaitAsync(Timeout);

        Assert.False(viewModel.IsCloseNowOpen);
        Assert.Empty(viewModel.CloseWaitsFor);
        Assert.False(endedApp);
        await viewModel.Tasks.WhenSavedAsync();
        Assert.True(viewModel.RequestClose(() => { }));
    }

    [Fact]
    public async Task Close_WithNothingRunning_ClosesAtOnce()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.Tasks.WhenSavedAsync();

        Assert.True(harness.ViewModel.RequestClose(() => { }));
        Assert.False(harness.ViewModel.IsClosing);
    }

    /// <summary>An install of AdvancedFlightComputer whose download ignores the stop until the test releases it.</summary>
    private async Task<(TaskItem Task, Task Install)> HangingInstallAsync(ViewModelHarness harness)
    {
        var (_, item) = await ConfirmingInstallAsync(harness);
        var install = item.ConfirmInstallCommand.ExecuteAsync(null);
        await _downloading.Task.WaitAsync(Timeout);
        return (Assert.Single(harness.ViewModel.Tasks.Running), install);
    }

    /// <summary>The Discover row of AdvancedFlightComputer, waiting for the confirmation of an unknown compatibility.</summary>
    private static async Task<(Instance Instance, DiscoverItem Item)> ConfirmingInstallAsync(ViewModelHarness harness)
    {
        var (instance, item) = await DiscoverRowAsync(harness);
        await item.InstallCommand.ExecuteAsync(null);
        Assert.True(item.IsConfirmingInstall);
        return (instance, item);
    }

    /// <summary>The Discover row of AdvancedFlightComputer, with a new instance active.</summary>
    private static async Task<(Instance Instance, DiscoverItem Item)> DiscoverRowAsync(ViewModelHarness harness)
    {
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await viewModel.LoadAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        return (instance, viewModel.DiscoverItems.Single(row => row.ModId == "AdvancedFlightComputer"));
    }

    private sealed class PlannerThatWaitsForTheStop(TaskCompletionSource planning) : IInstallPlanner
    {
        public async Task<InstallPlan> PlanAsync(InstallPlanningRequest request, CancellationToken cancellationToken = default)
        {
            planning.TrySetResult();
            await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("A plan that waits for the stop never ends by itself.");
        }
    }

    private sealed class FixedPlanner(PlanningMessage conflict) : IInstallPlanner
    {
        public Task<InstallPlan> PlanAsync(InstallPlanningRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new InstallPlan(request.Instance.InstanceId, InstallPlanningState.Capture(request.Instance), [], [], [], [], [conflict], []));
    }

    /// <summary>A harness with the Starter Pack, whose AdvancedFlightComputer download is served and whose MeasureTools download stalls.</summary>
    private Task<ViewModelHarness> CreateWithStarterPackAsync()
    {
        var archive = Archive("AdvancedFlightComputer");
        return ViewModelHarness.CreateAsync(
            respond: request => request.RequestUri?.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal) == true
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(archive) { Headers = { ContentType = new MediaTypeHeaderValue("application/zip") } } }
                : request.RequestUri?.AbsolutePath.EndsWith("/MeasureTools.zip", StringComparison.Ordinal) == true
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledBody(_downloading)) }
                    : null,
            editSnapshot: snapshot => snapshot
                .Replace("AD14E4FE8111F4DAE8406D50459B7E5C42D58F1E01F549636946922CF72AE9E6", Convert.ToHexString(SHA256.HashData(archive)), StringComparison.Ordinal)
                .Replace("\"size\": 129696", $"\"size\": {archive.Length}", StringComparison.Ordinal)
                .Replace("\"packs\": []", StarterPack, StringComparison.Ordinal));
    }

    private const string StarterPack = """ "packs": [{ "id": "starter-pack", "versions": [{ "authored": { "spec_version": 1, "id": "starter-pack", "type": "modpack", "name": "Starter Pack", "authors": ["Maxi"], "abstract": "Starter Pack abstract.", "description": "## Starter Pack", "license": "MIT", "tags": ["starter"], "version": "1.0.0", "released_at": "2026-09-01T12:00:00Z", "links": { "forums": "https://forums.example.com/starter-pack" }, "compatibility": { "game_min": "2026.8.19.5261" }, "mods": [{ "id": "AdvancedFlightComputer", "version": "0.7.5" }, { "id": "MeasureTools", "version": "1.1.10" }] } }] }] """;

    private static byte[] Archive(string modId)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(zip.CreateEntry($"{modId}/mod.toml").Open());
            writer.Write($"name = \"{modId}\"");
        }

        return stream.ToArray();
    }

    /// <summary>The first answer, which announces the whole archive and sends its first half.</summary>
    private HttpResponseMessage FirstHalf(byte[] archive)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new HalfThenStalledBody(archive, _downloading)) };
        response.Content.Headers.ContentLength = archive.Length;
        response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
        return response;
    }

    private static HttpResponseMessage SecondHalf(byte[] archive)
    {
        var half = archive.Length / 2;
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(archive[half..]) };
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(half, archive.Length - 1, archive.Length);
        return response;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    private HttpResponseMessage? StallArchive(HttpRequestMessage request)
        => request.RequestUri?.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal) == true
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledBody(_downloading)) }
            : null;

    private HttpResponseMessage? HangArchive(HttpRequestMessage request)
        => request.RequestUri?.AbsolutePath.EndsWith("/AdvancedFlightComputer.zip", StringComparison.Ordinal) == true
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledBody(_downloading, _hang.Task)) }
            : null;

    /// <summary>A response body that sends the first half and then nothing until its read is canceled.</summary>
    private sealed class HalfThenStalledBody(byte[] content, TaskCompletionSource halfway) : Stream
    {
        private bool _sent;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sent)
            {
                _sent = true;
                var half = content.Length / 2;
                content.AsMemory(0, half).CopyTo(buffer);
                return half;
            }

            halfway.TrySetResult();
            await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>A response body that sends nothing until its read is cancelled, or with <paramref name="hang"/> until that completes.</summary>
    internal sealed class StalledBody(TaskCompletionSource reading, Task? hang = null) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            reading.TrySetResult();
            await (hang ?? Task.Delay(System.Threading.Timeout.Infinite, cancellationToken));
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
