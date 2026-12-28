using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The segmented input: the box of a field that holds buttons with the segment look in parts of equal width, 3 in from
/// its edge. The chosen part, which the screen marks active, is raised.
/// </summary>
public sealed class SegmentedInputTests
{
    [Theory]
    [InlineData(null, 38)]
    [InlineData("small", 32)]
    public async Task ItIsTheBoxOfAField_WithPartsOfEqualWidth_ThreeInFromItsEdge(string? size, double height)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var parts = new[] { "Vehicle", "A saved game" }.Select(words => new Button { Classes = { "segment" }, Content = words }).ToArray();
            var input = new SegmentedInput { Items = { parts[0], parts[1] } };
            if (size is not null)
                input.Classes.Add(size);
            return ThemedWindow.Read(new StackPanel { Children = { input } }, _ =>
                (Well: ReferenceEquals(input.Background, input.FindResource("Brush.Well")),
                 Corner: input.CornerRadius == (CornerRadius)input.FindResource("Radius.Small")!,
                 input.Bounds.Height,
                 Widths: parts.Select(part => part.Bounds.Width).ToArray(),
                 Left: parts[0].TranslatePoint(default, input)!.Value,
                 PartHeight: parts[0].Bounds.Height,
                 Whole: input.Bounds.Width));
        });

        Assert.True(look.Well);
        Assert.True(look.Corner);
        Assert.Equal(height, look.Height);
        Assert.Equal(look.Widths[0], look.Widths[1]);
        Assert.Equal(new Point(3, 3), look.Left);
        Assert.Equal(height - 6, look.PartHeight);
        Assert.Equal(look.Widths.Sum() + 6, look.Whole);
    }

    [Fact]
    public async Task TheChosenPart_IsRaised_WithWordsInTheTextColor_AndTheOthersAreGrey()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chosen = new Button { Classes = { "segment", "active" }, Content = "Vehicle" };
            var other = new Button { Classes = { "segment" }, Content = "Save" };
            return ThemedWindow.Read(new SegmentedInput { Items = { chosen, other } }, input =>
                (Raised: ReferenceEquals(chosen.Background, input.FindResource("Brush.Raised")),
                 Text: ReferenceEquals(chosen.Foreground, input.FindResource("Brush.Text")),
                 NoFill: other.Background is ISolidColorBrush { Color.A: 0 },
                 Grey: ReferenceEquals(other.Foreground, input.FindResource("Brush.TextSecondary")),
                 chosen.CornerRadius));
        });

        Assert.True(look.Raised);
        Assert.True(look.Text);
        Assert.True(look.NoFill);
        Assert.True(look.Grey);
        Assert.Equal(new CornerRadius(6), look.CornerRadius);
    }

    /// <summary>Under the pointer and while pressed only the words change color, so a raised part is always the chosen one.</summary>
    [Theory]
    [InlineData(":pointerover")]
    [InlineData(":pressed")]
    public async Task UnderThePointer_OnlyTheWordsChangeColor(string state)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chosen = new Button { Classes = { "segment", "active" }, Content = "Vehicle" };
            var other = new Button { Classes = { "segment" }, Content = "Save" };
            return ThemedWindow.Read(new SegmentedInput { Items = { chosen, other } }, input =>
            {
                foreach (var part in new[] { chosen, other })
                {
                    Presenter(part).Transitions = null; // the color the state ends in, not the fade to it
                    ((IPseudoClasses)part.Classes).Set(state, true);
                }

                return (Words: ReferenceEquals(Presenter(other).Foreground, input.FindResource("Brush.Text")),
                        NoFill: Presenter(other).Background is ISolidColorBrush { Color.A: 0 },
                        StaysRaised: ReferenceEquals(Presenter(chosen).Background, input.FindResource("Brush.Raised")),
                        StaysText: ReferenceEquals(Presenter(chosen).Foreground, input.FindResource("Brush.Text")));
            });
        });

        Assert.True(look.Words);
        Assert.True(look.NoFill);
        Assert.True(look.StaysRaised);
        Assert.True(look.StaysText);
    }

    private static ContentPresenter Presenter(Button button) => button.GetVisualDescendants().OfType<ContentPresenter>().First();

    /// <summary>A part the screen hides leaves no gap: the others share the box.</summary>
    [Fact]
    public async Task AHiddenPart_LeavesNoGap()
    {
        var widths = await HeadlessApp.RunAsync(() =>
        {
            var shown = new Button { Classes = { "segment" }, Content = "Vehicle" };
            var hidden = new Button { Classes = { "segment" }, Content = "Save", IsVisible = false };
            return ThemedWindow.Read(new StackPanel { Children = { new SegmentedInput { Items = { shown, hidden } } } }, panel =>
                (Part: shown.Bounds.Width, Whole: panel.Children[0].Bounds.Width));
        });

        Assert.Equal(widths.Part + 6, widths.Whole);
    }
}
