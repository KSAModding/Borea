using Avalonia;
using Avalonia.Controls;

namespace Borea.UI.Tests;

/// <summary>The line between two parts of a page. MenuTests has the line of a menu.</summary>
public sealed class SeparatorTests
{
    [Fact]
    public async Task TheLine_Is1High_AsWideAsItsPlace_InTheDividerColor_WithNoSpaceOfItsOwn()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var line = new Separator();
            return ThemedWindow.Read(new StackPanel { Width = 200, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Children = { line } }, panel =>
                (line.Bounds, panel.Bounds.Height, Divider: ReferenceEquals(line.Background, panel.FindResource("Brush.Divider"))));
        });

        Assert.Equal((new Rect(0, 0, 200, 1), 1d, true), look);
    }
}
