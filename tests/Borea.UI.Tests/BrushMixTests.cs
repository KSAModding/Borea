using Avalonia.Media;

namespace Borea.UI.Tests;

/// <summary>The mix of two brushes, which counts the transparency of each color in.</summary>
public sealed class BrushMixTests
{
    [Fact]
    public async Task HalfWay_IsTheMiddleOfTheTwoColors()
    {
        var middle = await HalfWay(Color.FromRgb(0, 40, 200), Color.FromRgb(100, 80, 0));

        Assert.Equal(Color.FromRgb(50, 60, 100), middle);
    }

    [Fact]
    public async Task WithNothing_KeepsTheOtherColor()
    {
        var middle = await HalfWay(null, Color.FromRgb(100, 80, 200));

        Assert.Equal(Color.FromArgb(128, 100, 80, 200), middle);
    }

    /// <summary>The color half way between two brushes; no color is no brush.</summary>
    private static Task<Color> HalfWay(Color? from, Color to) => HeadlessApp.RunAsync(() =>
        ((ISolidColorBrush)BrushMix.Mix(from is { } color ? new SolidColorBrush(color) : null, new SolidColorBrush(to), 0.5)!).Color);
}
