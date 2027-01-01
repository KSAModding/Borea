using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.Core.History;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.UI;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class InstallProgressViewTests
{
    private sealed record Shown(double Value, bool Moves, double Line, bool[] Enabled, IconKind?[] Icons, object?[] Commands, object?[] Tips, object?[] Words);

    [Fact]
    public async Task ARow_ShowsItsProgressWithPauseAndCancel_AndWhatItsRunDoes()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var text = harness.Localization;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var row = harness.ViewModel.ContentGroups.Single().Items.Single();
        var task = harness.ViewModel.Tasks.Start(TaskKind.ModInstall, "KSArmory", null, null, null, null, TaskState.Running);
        var run = new InstallRun(text, task);

        var (withoutRun, planning, downloading, paused, stopping) = await HeadlessApp.RunAsync(harness, () =>
        {
            var view = new InstallProgressView { DataContext = row, VerticalAlignment = VerticalAlignment.Top };
            var window = new Window { Width = 400, Height = 200, Content = view };
            window.Show();
            try
            {
                Shown Read(Action change)
                {
                    change();
                    window.UpdateLayout();
                    var visible = view.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible).ToList();
                    var bar = visible.OfType<ProgressBar>().Single();
                    var buttons = visible.OfType<Button>().ToList();
                    return new Shown(bar.Value, bar.IsIndeterminate, bar.TranslatePoint(new Point(0, bar.Bounds.Height / 2), window)!.Value.Y, [.. buttons.Select(button => button.IsEffectivelyEnabled)], [.. visible.OfType<Icon>().Select(icon => icon.Kind)], [.. buttons.Select(button => button.Command)],
                        [.. buttons.Select(button => ToolTip.GetTip(button) as string)], [.. visible.OfType<TextBlock>().Select(block => block.Text)]);
                }

                return Task.FromResult((
                    Read(() => { }),
                    Read(() => row.Run = run),
                    Read(() => (run.IsDownloading, row.Progress) = (true, 40)),
                    Read(() => run.IsPaused = true),
                    Read(() => run.Stop())));
            }
            finally
            {
                window.Close();
            }
        });

        // the plan of a vehicle or save has no run, so both buttons are there but off
        Assert.True(withoutRun.Moves);
        Assert.Equal([IconKind.Pause, IconKind.X], withoutRun.Icons);
        Assert.Equal([false, false], withoutRun.Enabled);
        Assert.Empty(withoutRun.Words);

        // the plan of a mod or pack can stop but not pause
        Assert.True(planning.Moves);
        Assert.Equal([false, true], planning.Enabled);

        Assert.Equal((40, false), (downloading.Value, downloading.Moves));
        Assert.Equal([true, true], downloading.Enabled);
        Assert.Equal([run.TogglePauseCommand, run.StopCommand], downloading.Commands);
        Assert.Equal([IconKind.Pause, IconKind.X], downloading.Icons);
        Assert.Equal([text.InstallPause, text.LibraryCancel], downloading.Tips);
        Assert.Empty(downloading.Words);

        Assert.Equal([IconKind.Play, IconKind.X], paused.Icons);
        Assert.Equal([text.InstallResume, text.LibraryCancel], paused.Tips);

        Assert.Empty(stopping.Commands);
        Assert.Equal([text.InstallStopping], stopping.Words);

        Assert.All([planning, downloading, paused, stopping], shown => Assert.Equal(withoutRun.Line, shown.Line));
    }

    [Fact]
    public async Task TheBar_IsLongerOnAPageThanInARow()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var (row, page) = await HeadlessApp.RunAsync(harness, () =>
        {
            var views = new[] { new InstallProgressView(), new InstallProgressView { Classes = { "long" } } };
            var panel = new StackPanel();
            panel.Children.AddRange(views);
            var window = new Window { Width = 400, Height = 200, Content = panel };
            window.Show();
            try
            {
                window.UpdateLayout();
                var widths = views.Select(view => view.GetVisualDescendants().OfType<ProgressBar>().Single().Bounds.Width).ToList();
                return Task.FromResult((widths[0], widths[1]));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((38, 96), (row, page));
    }
}
