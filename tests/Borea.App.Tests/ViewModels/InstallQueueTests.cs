using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Borea.App.Tests.Views;
using Borea.App.ViewModels;
using Borea.Core.History;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.Core.Updates;

namespace Borea.App.Tests.ViewModels;

/// <summary>The installs that the player starts while another one runs: they wait for their turn and then fit the instance as it is.</summary>
/// <remarks>Two installs that end together change the same lists, so a test that lets them runs both on the UI thread, as the app does.</remarks>
[Collection(HeadlessCollection.Name)]
public sealed class InstallQueueTests
{
    private const string First = "AdvancedFlightComputer";
    private const string Second = "MeasureTools";
    private const string Third = "KSArmory";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly HeldDownload _first = new(First);
    private readonly HeldDownload _second = new(Second);

    [Fact]
    public async Task TwoInstallsIntoOneInstance_RunOneAfterTheOther_AndBothInstall()
    {
        using var harness = await CreateAsync();
        var (first, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);

        var (second, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });

        Assert.False(first.Install.Run!.IsWaiting);
        Assert.Equal([TaskState.Running, TaskState.Waiting], harness.ViewModel.Tasks.Running.Select(task => task.State));
        Assert.False(_second.Started.Task.IsCompleted);

        _first.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
        await _second.Started.Task.WaitAsync(Timeout);
        Assert.False(second.Install.Run!.IsWaiting);
        _second.Go.SetResult();
        await secondInstall.WaitAsync(Timeout);

        Assert.Null(first.InstallError);
        Assert.Null(second.InstallError);
        Assert.Equal([First, Second], await InstalledAsync(harness));
    }

    [Fact]
    public async Task StopOfAWaitingInstall_TakesItOut_AndLeavesTheRunningOne()
    {
        using var harness = await CreateAsync();
        var (_, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);
        var (second, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });

        second.Install.Run!.StopCommand.Execute(null);
        await secondInstall.WaitAsync(Timeout);

        Assert.False(second.Install.IsInstalling);
        Assert.Equal(TaskState.Running, Assert.Single(harness.ViewModel.Tasks.Running).State);
        Assert.Equal((1, 1), (harness.ViewModel.InstallCard.Position, harness.ViewModel.InstallCard.Count));

        _first.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
        Assert.Equal([First], await InstalledAsync(harness));
    }

    [Fact]
    public async Task StopOfTheRunningInstall_GivesTheNextItsTurn()
    {
        using var harness = await CreateAsync();
        var (first, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);
        var (second, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });

        first.Install.Run!.StopCommand.Execute(null);
        await firstInstall.WaitAsync(Timeout);
        _second.Go.SetResult();
        await secondInstall.WaitAsync(Timeout);

        Assert.Equal([Second], await InstalledAsync(harness));
    }

    /// <summary>Only the newest release of the second mod does not go with the first one, so its turn brings an older one that the player did not see.</summary>
    [Fact]
    public async Task InstallThatIsNewToThePlayerAtItsTurn_SaysThatTheInstanceChanged_AndInstallsNothing()
    {
        using var harness = await CreateAsync(json => InstallChoicesTests.WithDependencies(json, Second, $$"""[{ "id": "{{First}}", "kind": "conflict", "source": "authored" }]"""));

        var second = await InstallBothAsync(harness);

        Assert.Equal(harness.Localization.ManualInstallsInstanceChanged, second.InstallError);
        Assert.False(second.IsConfirmingInstall);
        Assert.False(_second.Started.Task.IsCompleted);
        Assert.Equal([First], await InstalledAsync(harness));
    }

    [Fact]
    public async Task UpdateAllThatWaits_DoesNotBringBackAModThatThePlayerRemoved()
    {
        using var harness = await CreateAsync();
        var instance = await InstalledContent.AddAsync(harness, Second, activate: true, ownership: ModInstallOwnership.Borea, version: "1.1.9");
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var updateAll = harness.ViewModel.UpdateAll!;
        await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            await updateAll.UpdateCommand.ExecuteAsync(null);
            var update = updateAll.ConfirmUpdateCommand.ExecuteAsync(null);
            await WaitUntilAsync(() => updateAll.Install.Run is { IsWaiting: true });

            await harness.Services.Uninstaller.UninstallAsync(instance.InstanceId, Second);
            _first.Go.SetResult();
            _second.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            await update.WaitAsync(Timeout);
            return true;
        });

        Assert.DoesNotContain(Second, await InstalledAsync(harness));
        Assert.Contains(harness.ViewModel.Tasks.History, task => task.FailureReason == harness.Localization.ManualInstallsInstanceChanged);
    }

    [Fact]
    public async Task RemovalDuringAnInstall_GoesNext_AndBothInstallsStillInstall()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, Third, activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        var third = viewModel.DiscoverItems.Single(row => row.ModId == Third);
        await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            var (_, secondInstall) = await StartAsync(harness, Second);
            await WaitUntilAsync(() => viewModel.InstallCard.Count == 2);

            var removal = third.ConfirmRemoveCommand.ExecuteAsync(null);
            Assert.Equal(InstallMarkState.Waiting, third.Install.Mark!.State);
            Assert.True(viewModel.Installs.Of(InstallTarget.ModOf(instance.InstanceId, Third)).IsInstalling);
            Assert.Equal(2, viewModel.InstallCard.Count);
            Assert.Contains(Third, await InstalledAsync(harness));

            _first.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            await removal.WaitAsync(Timeout);
            await _second.Started.Task.WaitAsync(Timeout);
            Assert.Equal([First], await InstalledAsync(harness));

            _second.Go.SetResult();
            await secondInstall.WaitAsync(Timeout);
            return true;
        });

        Assert.Equal([First, Second], await InstalledAsync(harness));
        Assert.False(third.Install.IsInstalling);
        Assert.False(viewModel.InstallCard.IsShown);
    }

    [Fact]
    public async Task UpdateAllThatWaits_StillUpdates_WhenThePlayerRemovesAModWithoutAnUpdate()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, Second, activate: true, ownership: ModInstallOwnership.Borea, version: "1.1.9");
        await InstalledContent.AddAsync(harness, Third, activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var updateAll = viewModel.UpdateAll!;
        await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            await updateAll.UpdateCommand.ExecuteAsync(null);
            var update = updateAll.ConfirmUpdateCommand.ExecuteAsync(null);
            await WaitUntilAsync(() => updateAll.Install.Run is { IsWaiting: true });

            var removal = viewModel.RemoveContentAsync(instance.InstanceId, Third);
            _first.Go.SetResult();
            _second.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            Assert.True(await removal.WaitAsync(Timeout));
            await update.WaitAsync(Timeout);
            return true;
        });

        Assert.Equal([First, Second], await InstalledAsync(harness));
        Assert.DoesNotContain(viewModel.Tasks.History, task => task.State == TaskState.Failed);
    }

    [Fact]
    public async Task RemovalThatIsCancelledWhileItWaits_KeepsTheMod()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, Third, activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);

            var removal = viewModel.RemoveContentAsync(instance.InstanceId, Third);
            var task = viewModel.Tasks.Running.Single(task => task.Kind == TaskKind.ModRemoval);
            Assert.False(task.CanPause);
            task.Run!.StopCommand.Execute(null);

            Assert.False(await removal.WaitAsync(Timeout));
            Assert.Contains(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.FormatToastRemoveStopped(Third));
            _first.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            return true;
        });

        Assert.Equal([First, Third], await InstalledAsync(harness));
    }

    [Fact]
    public async Task DeletedInstance_StopsItsOwnInstalls_AndLeavesThoseOfAnotherInstance()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var deleted = await InstalledContent.AddAsync(harness, Third, activate: true, ownership: ModInstallOwnership.Borea);
        var other = (await harness.Services.Instances.CreateAsync("Other", InstanceSource.Custom.Value)).Instance;
        await viewModel.LoadAsync();
        await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            var removal = viewModel.RemoveContentAsync(deleted.InstanceId, Third);
            await viewModel.ActivateInstanceAsync(other.InstanceId);
            var (second, secondInstall) = await StartAsync(harness, Second);
            await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });

            await viewModel.Instances.Single(instance => instance.InstanceId == deleted.InstanceId).OpenCommand.ExecuteAsync(null);
            viewModel.BeginDeleteInstance(viewModel.SelectedInstance!);
            await viewModel.ConfirmDeleteModalCommand.ExecuteAsync(null).WaitAsync(Timeout);
            await firstInstall.WaitAsync(Timeout);
            Assert.False(await removal.WaitAsync(Timeout));

            _second.Go.SetResult();
            await secondInstall.WaitAsync(Timeout);
            return true;
        });

        Assert.Null(await harness.Services.Instances.GetByIdAsync(deleted.InstanceId));
        Assert.False(Directory.Exists(harness.Services.Paths.GetInstanceRoot(deleted.InstanceId)));
        Assert.DoesNotContain(viewModel.Tasks.History, task => task.State == TaskState.Failed);
        Assert.DoesNotContain(viewModel.Toasts.Items, toast => toast.HasDetail);
        Assert.True(viewModel.CurrentWindowLibrary);
        Assert.Equal([Second], await InstalledAsync(harness));
    }

    [Fact]
    public async Task Removal_SaysSoFromTheStart()
    {
        using var harness = await CreateAsync();
        var registry = new TaskRegistry(harness.Localization, () => null, () => null, _ => Task.CompletedTask);

        var run = new InstallRun(harness.Localization, registry.Start(TaskKind.ModRemoval, null, null, null, null, null, TaskState.Running));

        Assert.Equal(harness.Localization.InstallWordRemoving, run.Mark.Word);
    }

    [Fact]
    public async Task ModLoader_GoesBeforeTheInstallsThatWait()
    {
        using var harness = await CreateAsync();
        var queue = new InstallQueue(new InstallCard(harness.Localization), new InstallStates());
        var registry = new TaskRegistry(harness.Localization, () => null, () => null, _ => Task.CompletedTask);
        InstallRun Run(TaskKind kind) => new(harness.Localization, registry.Start(kind, null, null, null, null, null, TaskState.Waiting));
        var (running, waiting, loader) = (Run(TaskKind.ModInstall), Run(TaskKind.ModInstall), Run(TaskKind.LoaderInstall));
        await queue.EnterAsync(running);
        var waits = queue.EnterAsync(waiting);
        var next = queue.EnterAsync(loader);

        queue.Leave(running);
        await next.WaitAsync(Timeout);
        Assert.False(waiting.Turn.IsCompleted);

        queue.Leave(loader);
        await waits.WaitAsync(Timeout);
    }

    [Fact]
    public async Task PackThatWaits_InstallsAfterTheInstallBeforeIt()
    {
        using var harness = await CreateAsync(PackViewModelTests.WithPacks(PackViewModelTests.Pack("tools", "Tools", PackViewModelTests.Version("1.0.0", PackViewModelTests.Pin(Second, "1.1.10")))));
        var pack = await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            harness.ViewModel.ShowDiscoverModpacksCommand.Execute(null);
            var pack = Assert.Single(harness.ViewModel.DiscoverPacks);
            await pack.InstallCommand.ExecuteAsync(null);
            var packInstall = pack.ConfirmInstallCommand.ExecuteAsync(null);
            await WaitUntilAsync(() => pack.Install.Run is { IsWaiting: true });

            _first.Go.SetResult();
            _second.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            await packInstall.WaitAsync(Timeout);
            return pack;
        });

        Assert.Null(pack.InstallError);
        Assert.Equal([First, Second], await InstalledAsync(harness));
    }

    [Fact]
    public async Task PackThatWaits_DoesNotBringBackAModThatThePlayerRemoved()
    {
        using var harness = await CreateAsync(PackViewModelTests.WithPacks(PackViewModelTests.Pack("tools", "Tools", PackViewModelTests.Version("1.0.0", PackViewModelTests.Pin(Second, "1.1.10"), PackViewModelTests.Pin(Third, "0.8.44")))));
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, Third, activate: true, ownership: ModInstallOwnership.Borea, version: "0.8.44");
        await viewModel.LoadAsync();
        var pack = await HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            viewModel.ShowDiscoverModpacksCommand.Execute(null);
            var pack = Assert.Single(viewModel.DiscoverPacks);
            await pack.InstallCommand.ExecuteAsync(null);
            var packInstall = pack.ConfirmInstallCommand.ExecuteAsync(null);
            await WaitUntilAsync(() => pack.Install.Run is { IsWaiting: true });

            var removal = viewModel.RemoveContentAsync(instance.InstanceId, Third);
            _first.Go.SetResult();
            _second.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            Assert.True(await removal.WaitAsync(Timeout));
            await packInstall.WaitAsync(Timeout);
            return pack;
        });

        Assert.Equal(harness.Localization.ManualInstallsInstanceChanged, pack.InstallError);
        Assert.Equal([First], await InstalledAsync(harness));
    }

    /// <summary>The question leaves with its confirmation, so a stopped wait leaves no question without a plan.</summary>
    [Fact]
    public async Task UpdateAllThatWaits_AsksNothingAnymore_AlsoAfterAStop()
    {
        using var harness = await CreateAsync();
        await InstalledContent.AddAsync(harness, Second, activate: true, ownership: ModInstallOwnership.Borea, version: "1.1.9");
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var updateAll = harness.ViewModel.UpdateAll!;
        var (_, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);
        await updateAll.UpdateCommand.ExecuteAsync(null);
        Assert.True(updateAll.IsConfirmingUpdate);
        updateAll.Changelogs = [new ReleaseChangelog("1.1.10", "- Fixes.", null)];

        var update = updateAll.ConfirmUpdateCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => updateAll.Install.Run is { IsWaiting: true });
        Assert.False(updateAll.IsConfirmingUpdate);

        updateAll.Install.Run!.StopCommand.Execute(null);
        await update.WaitAsync(Timeout);

        Assert.False(updateAll.IsConfirmingUpdate);
        Assert.Equal(harness.Localization.UpdateStopped, updateAll.ProgressStatus);
        _first.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
    }

    [Fact]
    public async Task UpdateAll_ShowsARingOnEachRowThatChanges_UntilItEnds()
    {
        using var harness = await CreateAsync();
        await InstalledContent.AddAsync(harness, First, activate: true, ownership: ModInstallOwnership.Borea, version: "0.7.4");
        await InstalledContent.AddAsync(harness, Second, activate: true, ownership: ModInstallOwnership.Borea, version: "1.1.9");
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        await harness.ViewModel.WhenContentUpdatesCheckedAsync();
        ContentItem Row(string modId) => harness.ViewModel.ContentGroups.SelectMany(group => group.Items).Single(item => item.ModId == modId);
        var updateAll = harness.ViewModel.UpdateAll!;
        await updateAll.UpdateCommand.ExecuteAsync(null);
        Assert.False(Row(First).Install.IsInstalling);

        var update = updateAll.ConfirmUpdateCommand.ExecuteAsync(null);
        await _first.Started.Task.WaitAsync(Timeout);
        await WaitUntilAsync(() => Row(First).Install.Mark?.State == InstallMarkState.Downloading);
        Assert.Equal(InstallMarkState.Waiting, Row(Second).Install.Mark!.State);
        Assert.False(Row("KSArmory").Install.IsInstalling);

        // a page that opens again builds new rows, and they show the same rings
        await harness.ViewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        Assert.Equal(InstallMarkState.Downloading, Row(First).Install.Mark!.State);

        _first.Go.SetResult();
        await _second.Started.Task.WaitAsync(Timeout);
        await WaitUntilAsync(() => Row(Second).Install.Mark?.State == InstallMarkState.Downloading);
        Assert.Equal((100.0, false, false), (Row(First).Install.Mark!.Progress, Row(First).Install.Mark!.IsTurning, Row(First).Install.Mark!.IsMuted));

        _second.Go.SetResult();
        await update.WaitAsync(Timeout);
        Assert.False(Row(First).Install.IsInstalling);
        Assert.False(Row(Second).Install.IsInstalling);
    }

    /// <summary>The page of a mod offers no second install while a version of it installs, also after the page was closed and opened again.</summary>
    [Fact]
    public async Task AVersionInstalls_TheModShowsItToo_AndAPageThatIsBuiltAgainKeepsItsRow()
    {
        using var harness = await CreateAsync();
        var mod = harness.ViewModel.DiscoverItems.Single(item => item.ModId == First);
        VersionItem Latest() => harness.ViewModel.ContentVersions[0];
        async Task OpenVersionsAsync()
        {
            await mod.OpenCommand.ExecuteAsync(null);
            await harness.ViewModel.ShowContentVersionsCommand.ExecuteAsync(null);
        }

        await OpenVersionsAsync();
        var version = Latest();
        await version.InstallCommand.ExecuteAsync(null);
        var install = version.ConfirmInstallCommand.ExecuteAsync(null);
        await _first.Started.Task.WaitAsync(Timeout);
        Assert.True(version.Install.IsInstalling);
        Assert.Same(version.Install.Mark, mod.Install.Mark);
        await mod.InstallCommand.ExecuteAsync(null).WaitAsync(Timeout);
        Assert.Single(harness.ViewModel.Tasks.Running);

        await harness.ViewModel.DiscoverItems.Single(item => item.ModId == Second).OpenCommand.ExecuteAsync(null);
        await OpenVersionsAsync();
        var again = Latest();
        Assert.Same(version, again);
        Assert.True(again.Install.IsInstalling);
        Assert.False(harness.ViewModel.ContentVersions[1].Install.IsInstalling);

        _first.Go.SetResult();
        await install.WaitAsync(Timeout);
        Assert.False(again.Install.IsInstalling);
        Assert.False(mod.Install.IsInstalling);
    }

    /// <summary>A settings change replaces the services, and the installs that run and wait keep the ones they started with.</summary>
    [Fact]
    public async Task SettingsChangeWhileInstallsRun_LeavesThemRunning()
    {
        using var harness = await CreateAsync();
        var (first, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);
        var (second, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });

        harness.ViewModel.SelectedReleaseChannel = harness.ViewModel.OptionFor(ReleaseChannel.Dev);
        await harness.ViewModel.WhenReleaseChannelSavedAsync().WaitAsync(Timeout);
        _first.Go.SetResult();
        _second.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
        await secondInstall.WaitAsync(Timeout);

        Assert.Null(first.InstallError);
        Assert.Null(second.InstallError);
        Assert.Equal([First, Second], await InstalledAsync(harness));
    }

    [Fact]
    public async Task Card_CountsTheInstalls_AndLeavesWithTheLastOne()
    {
        using var harness = await CreateAsync();
        var card = harness.ViewModel.InstallCard;
        Assert.False(card.IsShown);
        var (first, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);
        Assert.True(card.IsShown);
        Assert.False(card.HasCount);
        await WaitUntilAsync(() => card.Current!.IsDownloading);
        Assert.Equal(first.Name, card.Current!.Name);
        Assert.True(card.Current.TogglePauseCommand.CanExecute(null));
        Assert.True(card.Current.StopCommand.CanExecute(null));

        var (second, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });
        Assert.Equal(harness.Localization.FormatInstallCount(1, 2), card.CountText);
        Assert.False(second.Install.Run!.TogglePauseCommand.CanExecute(null));
        Assert.True(second.Install.Run.StopCommand.CanExecute(null));

        _first.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
        await _second.Started.Task.WaitAsync(Timeout);
        Assert.Equal(harness.Localization.FormatInstallCount(2, 2), card.CountText);

        _second.Go.SetResult();
        await secondInstall.WaitAsync(Timeout);
        Assert.False(card.IsShown);
        Assert.Equal((0, 0), (card.Position, card.Count));
    }

    [Fact]
    public async Task ClosedCard_StaysClosedUntilEveryInstallEnded()
    {
        using var harness = await CreateAsync();
        var card = harness.ViewModel.InstallCard;
        var (_, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);
        card.CloseCommand.Execute(null);
        var (second, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });
        Assert.False(card.IsShown);

        _first.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
        await _second.Started.Task.WaitAsync(Timeout);
        Assert.False(card.IsShown);
        Assert.Equal(2, harness.ViewModel.Tasks.Running.Count + harness.ViewModel.Tasks.History.Count(task => task.State == TaskState.Finished && task.Kind == TaskKind.ModInstall));

        _second.Go.SetResult();
        await secondInstall.WaitAsync(Timeout);
        Assert.False(card.IsClosed);
    }

    [Fact]
    public async Task UpdateOfBorea_WaitsForItsTurn_AndAsksForTheRestartAfterTheLastInstall()
    {
        using var harness = await CreateAsync(selfUpdater: new ReadySelfUpdater());
        var viewModel = harness.ViewModel;
        viewModel.AvailableUpdate = new BoreaRelease(ModVersion.Parse("999.0.0"), "v999.0.0", "https://github.com/KSAModding/Borea/releases/tag/v999.0.0", null);
        var (_, firstInstall) = await StartAsync(harness, First);
        await _first.Started.Task.WaitAsync(Timeout);

        var update = viewModel.SelfUpdateCommand.ExecuteAsync(null);
        var (_, secondInstall) = await StartAsync(harness, Second);
        await WaitUntilAsync(() => viewModel.InstallCard.Count == 3);
        Assert.False(viewModel.HasStagedSelfUpdate);

        _first.Go.SetResult();
        await firstInstall.WaitAsync(Timeout);
        await update.WaitAsync(Timeout);
        await _second.Started.Task.WaitAsync(Timeout);
        Assert.True(viewModel.HasStagedSelfUpdate);
        Assert.False(viewModel.IsSelfUpdateQuestionOpen);
        Assert.False(viewModel.InstallSelfUpdateCommand.CanExecute(null));

        _second.Go.SetResult();
        await secondInstall.WaitAsync(Timeout);
        Assert.True(viewModel.IsSelfUpdateQuestionOpen);
    }

    /// <summary>Lets the first install finish while the second one waits, and returns the row of the second once it ended too.</summary>
    private Task<DiscoverItem> InstallBothAsync(ViewModelHarness harness)
        => HeadlessApp.RunAsync(harness, async () =>
        {
            var (_, firstInstall) = await StartAsync(harness, First);
            await _first.Started.Task.WaitAsync(Timeout);
            var (second, secondInstall) = await StartAsync(harness, Second);
            await WaitUntilAsync(() => second.Install.Run is { IsWaiting: true });

            _first.Go.SetResult();
            await firstInstall.WaitAsync(Timeout);
            await secondInstall.WaitAsync(Timeout);
            return second;
        });

    private async Task<ViewModelHarness> CreateAsync(Func<string, string>? editSnapshot = null, ISelfUpdater? selfUpdater = null)
    {
        var harness = await ViewModelHarness.CreateAsync(
            respond: request => _first.Answer(request) ?? _second.Answer(request),
            selfUpdater: selfUpdater,
            editSnapshot: json => (editSnapshot ?? (text => text))(json)
                .Replace("AD14E4FE8111F4DAE8406D50459B7E5C42D58F1E01F549636946922CF72AE9E6", _first.Hash, StringComparison.Ordinal)
                .Replace("\"size\": 129696", $"\"size\": {_first.Archive.Length}", StringComparison.Ordinal)
                .Replace("8718558358629EFC3753ACFF9052851EFEB142A9343A1794485C177651265F15", _second.Hash, StringComparison.Ordinal)
                .Replace("\"size\": 41782", $"\"size\": {_second.Archive.Length}", StringComparison.Ordinal));
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.EnsureDiscoverLoadedAsync();
        return harness;
    }

    /// <summary>Adds the mod and confirms the question about its unknown compatibility.</summary>
    private static async Task<(DiscoverItem Item, Task Install)> StartAsync(ViewModelHarness harness, string modId)
    {
        var item = harness.ViewModel.DiscoverItems.Single(row => row.ModId == modId);
        await item.InstallCommand.ExecuteAsync(null);
        Assert.True(item.IsConfirmingInstall);
        return (item, item.ConfirmInstallCommand.ExecuteAsync(null));
    }

    private static async Task<IEnumerable<string>> InstalledAsync(ViewModelHarness harness)
    {
        var active = await harness.Services.Instances.GetActiveInstanceIdAsync();
        return (await harness.Services.Instances.GetByIdAsync(active!.Value))!.Mods.Select(mod => mod.ModId).Order();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    private sealed class ReadySelfUpdater : ISelfUpdater
    {
        public SelfUpdateReadiness GetReadiness() => SelfUpdateReadiness.Ready;

        public Task<StagedSelfUpdate> StageAsync(BoreaRelease release, IProgress<SelfUpdateProgress>? progress = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new StagedSelfUpdate(release.Version, "folder", "borea", "borea.old", () => { }, () => { }));
    }

    /// <summary>Shows a running install on the row, as <see cref="MainViewModel"/> does.</summary>
    internal static void ShowInstall(ViewModelHarness harness, IInstallRow row)
    {
        var task = new TaskRegistry(harness.Localization, () => null, () => null, _ => Task.CompletedTask).Start(TaskKind.ModInstall, null, null, null, null, null, TaskState.Running);
        var run = new InstallRun(harness.Localization, task);
        row.Install.Show(run, run.Mark);
    }

    /// <summary>The archive of a mod, whose download stalls after its first half until the test lets it go.</summary>
    private sealed class HeldDownload
    {
        private readonly string _modId;

        public HeldDownload(string modId)
        {
            _modId = modId;
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                using var writer = new StreamWriter(zip.CreateEntry($"{modId}/mod.toml").Open());
                writer.Write($"name = \"{modId}\"");
            }

            Archive = stream.ToArray();
        }

        public byte[] Archive { get; }

        public string Hash => Convert.ToHexString(SHA256.HashData(Archive));

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Go { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public HttpResponseMessage? Answer(HttpRequestMessage request)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith($"/{_modId}.zip", StringComparison.Ordinal) != true)
                return null;

            var content = new StreamContent(new HeldBody(this));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            content.Headers.ContentLength = Archive.Length;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }

        private sealed class HeldBody(HeldDownload owner) : MemoryStream(owner.Archive)
        {
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                if (Position == 0)
                    return Read(buffer.Span[..Math.Min(buffer.Length, owner.Archive.Length / 2)]);

                owner.Started.TrySetResult();
                await owner.Go.Task.WaitAsync(cancellationToken);
                return Read(buffer.Span);
            }
        }
    }
}
