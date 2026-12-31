using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The search box: a text field with a magnifier at its start and a circled x at its end that empties it.</summary>
public sealed class SearchBoxTests
{
    /// <summary>Its theme sits on the text field's, so a search box has a field's look and sizes.</summary>
    [Theory]
    [InlineData(null, 38)]
    [InlineData("small", 32)]
    public async Task ItIsATextField_WithItsContentInTheMiddle(string? size, double height)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var box = new SearchBox { Width = 240 };
            if (size is not null)
                box.Classes.Add(size);
            return ThemedWindow.Read(new StackPanel { Children = { box } }, _ =>
                (BasedOnTheField: ReferenceEquals(((ControlTheme)box.FindResource(typeof(SearchBox))!).BasedOn, box.FindResource(typeof(TextBox))),
                 Well: ReferenceEquals(box.Background, box.FindResource("Brush.Well")),
                 box.Bounds.Height, box.VerticalContentAlignment));
        });

        Assert.True(look.BasedOnTheField);
        Assert.True(look.Well);
        Assert.Equal(height, look.Height);
        Assert.Equal(VerticalAlignment.Center, look.VerticalContentAlignment);
    }

    [Fact]
    public async Task Round_ChangesOnlyItsCorners()
    {
        var (regular, round) = await HeadlessApp.RunAsync(() =>
        {
            var regular = new SearchBox { Width = 240 };
            var round = new SearchBox { Width = 240, Classes = { "round" } };
            return ThemedWindow.Read(new StackPanel { Children = { regular, round } }, _ => (Look(regular), Look(round)));
        });

        Assert.Equal(new CornerRadius(8), regular.CornerRadius);
        Assert.Equal(new CornerRadius(16), round.CornerRadius);
        Assert.Equal(regular with { CornerRadius = round.CornerRadius }, round);

        static (CornerRadius CornerRadius, double Height, IBrush? Background, IBrush? BorderBrush, Thickness Padding) Look(SearchBox box) =>
            (box.CornerRadius, box.Bounds.Height, box.Background, box.BorderBrush, box.Padding);
    }

    [Fact]
    public async Task ItBringsItsMagnifier_AndAnXThatShowsOnlyWhileItHoldsText()
    {
        var seen = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new SearchBox { Width = 240, ClearText = "Clear search" }, box =>
        {
            var clear = box.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_ClearButton");
            var empty = clear.IsVisible;
            box.Text = "KSA";
            var typed = clear.IsVisible;
            clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            return (Magnifier: (box.InnerLeftContent as Icon)?.Kind, Empty: empty, Typed: typed, box.Text, After: clear.IsVisible, Tip: ToolTip.GetTip(clear), clear.Focusable, Icon: ((Icon)clear.Content!).Kind, ((Icon)clear.Content!).Weight);
        }));

        Assert.Equal(IconKind.MagnifyingGlass, seen.Magnifier);
        Assert.False(seen.Empty);
        Assert.True(seen.Typed);
        Assert.True(string.IsNullOrEmpty(seen.Text));
        Assert.False(seen.After);
        Assert.Equal("Clear search", seen.Tip);
        Assert.False(seen.Focusable);
        Assert.Equal((IconKind.XCircle, IconWeight.Fill), (seen.Icon, seen.Weight));
    }

    /// <summary>The whole field fades while it is off, so the x in it, which is off too, does not fade once more.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhileOff_ItsXFadesWithTheFieldAndNotASecondTime(bool throughItsParent)
    {
        var seen = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Panel { IsEnabled = !throughItsParent, Children = { new SearchBox { Width = 240, Text = "KSA", IsEnabled = throughItsParent } } }, panel =>
        {
            var box = (SearchBox)panel.Children[0];
            var clear = box.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_ClearButton");
            var drawn = clear.GetVisualDescendants().OfType<ContentPresenter>().First();
            return (Field: box.Opacity, X: clear.Opacity * drawn.Opacity, clear.IsEffectivelyEnabled);
        }));

        Assert.Equal((0.4, 1d, false), seen);
    }
}
