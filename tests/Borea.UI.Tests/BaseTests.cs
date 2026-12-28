using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>What every screen starts from: the color of the window, the color of selected text and the scrollbars.</summary>
public sealed class BaseTests
{
    [Fact]
    public async Task AWindow_TakesTheColorOfThePage()
    {
        var same = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Border(), content =>
            TopLevel.GetTopLevel(content)!.Background is { } color && ReferenceEquals(color, content.FindResource("Brush.Background"))));

        Assert.True(same);
    }

    [Fact]
    public async Task SelectedText_TakesTheColorOfASelection()
    {
        var same = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new SelectableTextBlock { Text = "Words" }, words =>
            words.SelectionBrush is { } color && ReferenceEquals(color, words.FindResource("Brush.Selection"))));

        Assert.True(same);
    }

    /// <summary>A scrollbar expands under the pointer and shrinks after it without a wait.</summary>
    [Fact]
    public async Task Scrollbars_AnswerAtOnce()
    {
        var delays = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new ScrollViewer { Content = new Border { Height = 1000 } }, viewer =>
            viewer.GetVisualDescendants().OfType<ScrollBar>().Select(bar => (bar.ShowDelay, bar.HideDelay)).ToList()));

        Assert.NotEmpty(delays);
        Assert.All(delays, delay => Assert.Equal((TimeSpan.Zero, TimeSpan.Zero), delay));
    }
}
