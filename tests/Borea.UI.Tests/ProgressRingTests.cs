using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The progress ring: 32 wide or 38 with large, closing clockwise from the top around an arrow, grey with muted.</summary>
public sealed class ProgressRingTests
{
    [Theory]
    [InlineData("", 32, 14)]
    [InlineData("large", 38, 16)]
    public async Task TheSize_IsThatOfTheButtonItReplaces(string size, double width, double icon)
    {
        var shown = await HeadlessApp.RunAsync(() => ThemedWindow.Read(Ring(size, 45), ring => (ring.Bounds.Width, ring.Bounds.Height, Part<Icon>(ring).Size)));

        Assert.Equal((width, width, icon), shown);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(25, 90)]
    [InlineData(100, 360)]
    [InlineData(140, 360)]
    public async Task TheValue_ClosesTheRingFromTheTop(double value, double sweep)
    {
        var arc = await HeadlessApp.RunAsync(() => ThemedWindow.Read(Ring("", value), ring => (Part<Arc>(ring).StartAngle, Part<Arc>(ring).SweepAngle)));

        Assert.Equal((-90, sweep), arc);
    }

    [Fact]
    public async Task WithoutAKnownEnd_APartOfTheRingShowsAtAnyValue()
    {
        var sweep = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new ProgressRing { IsIndeterminate = true }, ring => Part<Arc>(ring).SweepAngle));

        Assert.InRange(sweep, 1, 359);
    }

    [Theory]
    [InlineData("", "Brush.Accent")]
    [InlineData("muted", "Brush.TextMuted")]
    public async Task TheRingAndItsIcon_ShareOneColor(string look, string brush)
    {
        var (arc, icon) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(Ring(look, 45), ring =>
            (ReferenceEquals(Part<Arc>(ring).Stroke, ring.FindResource(brush)), ReferenceEquals(Part<Icon>(ring).Foreground, ring.FindResource(brush)))));

        Assert.True(arc);
        Assert.True(icon);
    }

    private static ProgressRing Ring(string look, double value)
    {
        var ring = new ProgressRing { Value = value };
        if (look.Length > 0)
            ring.Classes.Add(look);
        return ring;
    }

    private static T Part<T>(ProgressRing ring) where T : Control => ring.GetVisualDescendants().OfType<T>().Single();
}
