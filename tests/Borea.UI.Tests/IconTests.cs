using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Borea.UI.Tests;

/// <summary>
/// The Icon control: it takes the box of its size and keeps it in a larger slot, draws nothing
/// without a kind, is Regular unless told otherwise, and is grey unless a style colors it. Every
/// icon the script wrote exists in every weight and fits Phosphor's 256 grid.
/// </summary>
public sealed class IconTests
{
    /// <summary>A shape that leaves the grid would draw outside its box and over its neighbours.</summary>
    [Fact]
    public async Task EveryKindInEveryWeight_ParsesInsideTheGrid()
    {
        var outside = await HeadlessApp.RunAsync(() =>
            (from kind in Enum.GetValues<IconKind>()
             from weight in Enum.GetValues<IconWeight>()
             let bounds = Icon.ShapeOf(kind, weight).Bounds
             where bounds.Width <= 0 || bounds.Left < -0.01 || bounds.Top < -0.01 || bounds.Right > 256.01 || bounds.Bottom > 256.01
             select $"{kind} {weight}: {bounds}").ToList());

        Assert.Empty(outside);
    }

    [Fact]
    public async Task ShapeOf_ParsesOnce_AndSharesTheShape()
    {
        var same = await HeadlessApp.RunAsync(() =>
            ReferenceEquals(Icon.ShapeOf(IconKind.House, IconWeight.Bold), Icon.ShapeOf(IconKind.House, IconWeight.Bold)));

        Assert.True(same);
    }

    [Fact]
    public async Task ANewIcon_IsRegular_At24_WithoutAKind()
    {
        var (kind, weight, size) = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon();
            return (icon.Kind, icon.Weight, icon.Size);
        });

        Assert.Null(kind);
        Assert.Equal(IconWeight.Regular, weight);
        Assert.Equal(24, size);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(60)]
    public async Task AnIcon_TakesTheBoxOfItsSize(double size)
    {
        var desired = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon { Kind = IconKind.Plus, Size = size };
            icon.Measure(Size.Infinity);
            return icon.DesiredSize;
        });

        Assert.Equal(new Size(size, size), desired);
    }

    /// <summary>A slot larger than the icon does not stretch it: the box stays its size, in the middle.</summary>
    [Fact]
    public async Task InALargerSlot_TheIconKeepsItsBoxInTheMiddle()
    {
        var bounds = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon { Kind = IconKind.Plus, Size = 16 };
            var slot = new Border { Width = 100, Height = 60, Child = icon };
            slot.Measure(Size.Infinity);
            slot.Arrange(new Rect(0, 0, 100, 60));
            return icon.Bounds;
        });

        Assert.Equal(new Rect(42, 22, 16, 16), bounds);
    }

    [Fact]
    public async Task TheTheme_MakesAnIconGrey_AndAStyleRecolorsIt()
    {
        var (greyByTheme, redByStyle) = await HeadlessApp.RunAsync(() =>
        {
            // the library's theme is there before any control, as in the app
            var window = new Window { Styles = { new BoreaTheme() } };
            window.Styles.Add(new Style(x => x.OfType<Icon>().Class("chosen"))
            {
                Setters = { new Setter(Icon.ForegroundProperty, Brushes.Red) },
            });
            var plain = new Icon { Kind = IconKind.House };
            var chosen = new Icon { Kind = IconKind.House, Classes = { "chosen" } };
            window.Content = new StackPanel { Children = { plain, chosen } };
            window.Show();
            var result = (plain.Foreground is { } grey && ReferenceEquals(grey, window.FindResource("Brush.TextSecondary")), ReferenceEquals(chosen.Foreground, Brushes.Red));
            window.Close();
            return result;
        });

        Assert.True(greyByTheme);
        Assert.True(redByStyle);
    }

    /// <summary>The caret of something that opens turns upside down with open, and back without it.</summary>
    [Fact]
    public async Task Open_TurnsTheIconUpsideDown()
    {
        var turned = await HeadlessApp.RunAsync(() =>
        {
            var caret = new Icon { Kind = IconKind.CaretDown };
            bool Turned() => caret.RenderTransform is { } turn && turn.Value == Matrix.CreateRotation(Math.PI);
            return ThemedWindow.Read(caret, _ =>
            {
                var closed = Turned();
                caret.Classes.Add("open");
                var open = Turned();
                caret.Classes.Remove("open");
                return (closed, open, Turned());
            });
        });

        Assert.Equal((false, true, false), turned);
    }
}
