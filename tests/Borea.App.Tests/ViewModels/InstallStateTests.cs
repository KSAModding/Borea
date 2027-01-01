using System;
using System.Threading.Tasks;
using Borea.App.ViewModels;
using Borea.Core.History;
using Borea.Core.Instances;

namespace Borea.App.Tests.ViewModels;

public sealed class InstallStateTests
{
    private static readonly Guid Instance = Guid.NewGuid();

    [Fact]
    public void AVehicleAndASaveWithTheSameFolderName_AreNotTheSameTarget()
    {
        var states = new InstallStates();

        Assert.NotSame(
            states.Of(InstallTarget.FolderOf(Instance, GameSaveKind.Vehicle, "Foo")),
            states.Of(InstallTarget.FolderOf(Instance, GameSaveKind.Save, "Foo")));
        Assert.Same(
            states.Of(InstallTarget.FolderOf(Instance, GameSaveKind.Save, "Foo")),
            states.Of(InstallTarget.FolderOf(Instance, GameSaveKind.Save, "foo")));
    }

    [Fact]
    public async Task AModThatAnotherInstallChanges_ShowsIt_AndHasNoRunOfItsOwn()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var run = new InstallRun(harness.Localization, harness.ViewModel.Tasks.Start(TaskKind.ModInstall, "Mod", null, null, null, null, TaskState.Running));
        run.MarkMods(["Library"]);
        var states = new InstallStates();
        var started = states.Of(InstallTarget.Mod("Mod"));
        var changed = states.Of(InstallTarget.ModOf(Instance, "Library"));

        started.Show(run, run.Mark);
        changed.Show(run, run.MarkOf("Library")!);

        Assert.Equal((true, true), (started.IsInstalling, started.HasOwnRun));
        Assert.Equal((true, false), (changed.IsInstalling, changed.HasOwnRun));

        states.Hide([run.Mark, .. run.ModMarks]);

        Assert.False(started.IsInstalling);
        Assert.False(changed.IsInstalling);
    }

    [Fact]
    public async Task AnInstallThatHasItsTurn_ShowsBeforeOneThatWaits()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var states = new InstallStates();
        var state = states.Of(InstallTarget.Mod("Mod"));
        var waiting = NewRun();
        var running = NewRun();
        state.Show(waiting, waiting.Mark);
        state.Show(running, running.Mark);
        Assert.Same(waiting, state.Run);
        InstallRun? told = null;
        state.PropertyChanged += (_, e) => told = e.PropertyName == nameof(state.Run) ? state.Run : told;

        new InstallQueue(new InstallCard(harness.Localization), states).EnterAsync(running);

        Assert.Same(running, told);
        Assert.Same(running.Mark, state.Mark);

        state.Hide([running.Mark]);

        Assert.Same(waiting, state.Run);

        InstallRun NewRun() => new(harness.Localization, harness.ViewModel.Tasks.Start(TaskKind.ModInstall, "Mod", null, null, null, null, TaskState.Running));
    }
}
