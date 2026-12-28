using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.Core.History;
using Borea.UI;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class TasksDrawerTests
{
    /// <summary>A name long enough that the title needs the second line the row offers.</summary>
    private const string LongSubject = "Advanced Flight Computer and Powered Guidance for Kittens 1.2.3";

    private sealed record Row(bool TitleTrimmed, int TitleLines, double TitleTop, double StateCenter, double TimeCenter);

    [Fact]
    public async Task HistoryRow_WrapsALongTitle_AndPutsTheTimeOnTheStateLine()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var task = viewModel.Tasks.Start(TaskKind.ModInstall, LongSubject, instanceId: null, instanceName: null, contentId: null, version: null, TaskState.Running);
        viewModel.Tasks.End(task, TaskState.Finished);

        var row = await HeadlessApp.RunAsync(harness, () =>
        {
            var drawer = new TasksDrawer();
            var window = new Window { Width = 1280, Height = 832, DataContext = viewModel, Content = drawer };
            window.Show();
            try
            {
                drawer.UpdateLayout();
                var title = drawer.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == task.Title);
                var card = title.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("card"));
                TextBlock Block(string text) => card.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == text);
                double Top(TextBlock block) => block.TranslatePoint(default, card)!.Value.Y;
                double Center(TextBlock block) => block.TranslatePoint(new Point(0, block.Bounds.Height / 2), card)!.Value.Y;

                return Task.FromResult(new Row(
                    title.TextLayout.TextLines.Any(line => line.HasCollapsed),
                    title.TextLayout.TextLines.Count,
                    Top(title),
                    Center(Block(task.StateText)),
                    Center(Block(task.TimeText))));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(2, row.TitleLines);
        Assert.False(row.TitleTrimmed);
        Assert.True(row.TitleTop < row.StateCenter);
        Assert.Equal(row.StateCenter, row.TimeCenter, 1);
    }

    [Fact]
    public async Task AFailedTask_ShowsItsReasonAndTryAgain_AndARunningOneItsProgressAndStop()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var failed = viewModel.Tasks.Start(TaskKind.IndexRefresh, subject: null, instanceId: null, instanceName: null, contentId: null, version: null, TaskState.Running);
        viewModel.Tasks.End(failed, TaskState.Failed, "The content index host is offline.");
        var running = viewModel.Tasks.Start(TaskKind.ModInstall, LongSubject, Guid.NewGuid(), "Main", contentId: "KSArmory", version: null, TaskState.Running);
        running.Run = new InstallRun(harness.Localization, running);
        running.Report("Downloading KSArmory", 33);

        var (ended, active, time) = await HeadlessApp.RunAsync(harness, () =>
        {
            var drawer = new TasksDrawer();
            var window = new Window { Width = 1280, Height = 832, DataContext = viewModel, Content = drawer };
            window.Show();
            try
            {
                drawer.UpdateLayout();
                Border Card(TaskItem task) => drawer.GetVisualDescendants().OfType<Border>().Single(border => border.DataContext == task && border.Classes.Contains("card"));
                List<T> Shown<T>(Border card)
                    where T : Control => [.. card.GetVisualDescendants().OfType<T>().Where(part => part.IsEffectivelyVisible)];
                List<string?> Words(Border card) => [.. Shown<TextBlock>(card).Select(block => block.Text)];
                var (first, second) = (Card(failed), Card(running));
                return Task.FromResult((
                    (Red: Shown<Chip>(first).Where(chip => chip.Classes.Contains("danger")).Select(chip => chip.Text).ToList(), Words: Words(first),
                        Tip: ToolTip.GetTip(Shown<TextBlock>(first).Single(block => block.Text == failed.TimeText)),
                        Bars: Shown<ProgressBar>(first).Count, Commands: Shown<Button>(first).Select(button => button.Command).ToList()),
                    (Chips: Shown<Chip>(second).Select(chip => chip.Text).ToList(), Words: Words(second),
                        Bars: Shown<ProgressBar>(second).Select(bar => (bar.Value, bar.IsIndeterminate)).ToList(), Commands: Shown<Button>(second).Select(button => button.Command).ToList()),
                    failed.TimeToolTip));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal([failed.StateText], ended.Red);
        // the state is said once, in the chip
        Assert.Single(ended.Words, failed.StateText);
        Assert.Contains(failed.FailureReason, ended.Words);
        Assert.Equal(time, ended.Tip);
        Assert.Equal(0, ended.Bars);
        Assert.Equal([failed.RetryCommand], ended.Commands);
        Assert.Contains("Downloading KSArmory", active.Words);
        Assert.Equal(["Main"], active.Chips);
        Assert.Equal([(33.0, false)], active.Bars);
        Assert.Equal([running.Run.TogglePauseCommand, running.Run.StopCommand], active.Commands);
    }

    [Fact]
    public async Task ALongInstanceName_IsCut_AndLeavesTheStateAndTheTimeWhole()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        harness.Localization.TrySetCulture("de");
        var viewModel = harness.ViewModel;
        var task = viewModel.Tasks.Start(TaskKind.ModInstall, LongSubject, Guid.NewGuid(), "A long name for an instance", contentId: null, version: null, TaskState.Running);
        viewModel.Tasks.End(task, TaskState.Failed);

        var cut = await HeadlessApp.RunAsync(harness, () =>
        {
            var drawer = new TasksDrawer();
            var window = new Window { Width = 1280, Height = 832, DataContext = viewModel, Content = drawer };
            window.Show();
            try
            {
                drawer.UpdateLayout();
                var card = drawer.GetVisualDescendants().OfType<Border>().Single(border => border.DataContext == task && border.Classes.Contains("card"));
                bool Cut(string? text) => card.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == text && block.IsEffectivelyVisible)
                    .TextLayout.TextLines.Any(line => line.HasCollapsed);
                return Task.FromResult((State: Cut(task.StateText), Time: Cut(task.TimeText), Instance: Cut(task.InstanceName)));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((false, false, true), cut);
    }
}
