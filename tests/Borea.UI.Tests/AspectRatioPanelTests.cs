using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Borea.UI.Tests;

/// <summary>The box that keeps its shape: its height follows the width it gets.</summary>
public sealed class AspectRatioPanelTests
{
    [Fact]
    public async Task ItAndWhatItHolds_TakeTheWidth_AndNineSixteenthsOfItAsHeight()
    {
        var sizes = await HeadlessApp.RunAsync(() =>
        {
            var child = new Border();
            var panel = new AspectRatioPanel { Width = 320, VerticalAlignment = VerticalAlignment.Top, Children = { child } };
            return ThemedWindow.Read(panel, _ => (panel.Bounds.Size, child.Bounds.Size));
        });

        Assert.Equal((new Size(320, 180), new Size(320, 180)), sizes);
    }

    [Fact]
    public async Task WithoutAWidthToFollow_ItTakesNoRoom()
    {
        var size = await HeadlessApp.RunAsync(() =>
        {
            var panel = new AspectRatioPanel { Children = { new Border { Width = 100, Height = 100 } } };
            return ThemedWindow.Read(new StackPanel { Orientation = Orientation.Horizontal, Children = { panel } }, _ => panel.DesiredSize);
        });

        Assert.Equal(default, size);
    }
}
