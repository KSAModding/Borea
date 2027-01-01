using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.UI;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class InstallPillTests
{
    private sealed record Shown(string? Word, double Width, bool IsTurning, double Value, bool IsMuted);

    [Fact]
    public async Task ThePill_ShowsTheRingAndTheWholeWord_AndIsAsWideAsTheWord()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var text = harness.Localization;
        var mark = new InstallMark(text);

        var (planning, downloading, waiting, paused) = await HeadlessApp.RunAsync(harness, async () =>
        {
            var pill = new InstallPill { Mark = mark, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var window = new Window { Width = 400, Height = 200, Content = pill };
            window.Show();
            try
            {
                async Task<Shown> Read()
                {
                    // longer than the glide
                    await Task.Delay(300);
                    await HeadlessApp.FramesAsync(5);
                    var word = pill.GetVisualDescendants().OfType<TextBlock>().Single();
                    var ring = pill.GetVisualDescendants().OfType<ProgressRing>().Single();
                    Assert.True(word.Bounds.Width <= ((Control)word.Parent!).Bounds.Width);
                    Assert.Equal(38, pill.Bounds.Height);
                    return new Shown(word.Text, pill.Bounds.Width, ring.IsIndeterminate, ring.Value, ring.Classes.Contains("muted"));
                }

                var before = await Read();
                (mark.State, mark.Percent) = (InstallMarkState.Downloading, 40);
                var running = await Read();
                mark.State = InstallMarkState.Waiting;
                var queued = await Read();
                mark.State = InstallMarkState.Paused;
                var held = await Read();
                pill.Mark = null;
                Assert.Equal(held.Width, (await Read()).Width);
                return (before, running, queued, held);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((text.InstallWordDownloading, true), (planning.Word, planning.IsTurning));
        Assert.Equal((text.InstallWordDownloading, false, 40.0, false), (downloading.Word, downloading.IsTurning, downloading.Value, downloading.IsMuted));
        Assert.Equal((text.TaskWaiting, true), (waiting.Word, waiting.IsMuted));
        Assert.True(waiting.Width < downloading.Width);
        Assert.Equal((text.TaskPaused, true), (paused.Word, paused.IsMuted));
    }
}
