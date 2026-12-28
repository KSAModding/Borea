using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;

namespace Borea.UI.Tests;

/// <summary>
/// The thumbnail: a Border with the class thumbnail, the box of a small picture. A second class gives it one of
/// five square sizes.
/// </summary>
public sealed class ThumbnailTests
{
    /// <summary>The box has the fill that shows until the picture is there, a line of 1 and the small corner.</summary>
    [Fact]
    public async Task AThumbnail_HasItsFill_ALine_AndTheSmallCorner()
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Border { Classes = { "thumbnail" } }, box =>
            (Fill: ReferenceEquals(box.Background, box.FindResource("Brush.Thumbnail")),
             Line: ReferenceEquals(box.BorderBrush, box.FindResource("Brush.BorderStrong")),
             box.BorderThickness, Corner: box.CornerRadius == (CornerRadius)box.FindResource("Radius.Small")!)));

        Assert.True(look.Fill);
        Assert.True(look.Line);
        Assert.Equal(new Thickness(1), look.BorderThickness);
        Assert.True(look.Corner);
    }

    /// <summary>What it holds is cut at the inside of the line: the corner of 8 less half the line.</summary>
    [Fact]
    public async Task WhatItHolds_IsCutAtTheInsideOfItsLine()
    {
        var clip = await HeadlessApp.RunAsync(() =>
        {
            var picture = new Border();
            return ThemedWindow.Read(new Border { Classes = { "thumbnail", "small" }, Child = picture }, _ =>
                picture.Clip is RectangleGeometry shape ? (shape.Rect, shape.RadiusX, shape.RadiusY) : default);
        });

        Assert.Equal((new Rect(0, 0, 46, 46), 7.5, 7.5), clip);
    }

    [Theory]
    [InlineData("xlarge", 170)]
    [InlineData("large", 100)]
    [InlineData("medium", 70)]
    [InlineData("small", 48)]
    [InlineData("xsmall", 32)]
    public async Task ASize_MakesItASquare(string size, double side)
    {
        var bounds = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Border { Classes = { "thumbnail", size } }, box => box.Bounds.Size));

        Assert.Equal(new Size(side, side), bounds);
    }

    /// <summary>The thumbnail sets the size and the weight of an icon, also of one deeper inside it.</summary>
    [Theory]
    [InlineData("xlarge", 60, IconWeight.Thin)]
    [InlineData("large", 32, IconWeight.Regular)]
    [InlineData("medium", 32, IconWeight.Regular)]
    [InlineData("small", 24, IconWeight.Regular)]
    [InlineData("xsmall", 16, IconWeight.Regular)]
    [InlineData(null, 32, IconWeight.Regular)]
    public async Task AnIcon_TakesTheSizeAndTheWeightOfItsThumbnail(string? size, double side, IconWeight weight)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon { Kind = IconKind.PuzzlePiece };
            var box = new Border { Classes = { "thumbnail" }, Child = new Decorator { Child = icon } };
            if (size is not null)
                box.Classes.Add(size);
            return ThemedWindow.Read(box, _ => (icon.Size, icon.Weight));
        });

        Assert.Equal((side, weight), look);
    }

    /// <summary>The picture of a person is a round thumbnail of 32 on the sunken fill, with an icon of 16.</summary>
    [Fact]
    public async Task AnAvatar_IsRound_At32()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon { Kind = IconKind.User };
            return ThemedWindow.Read(new Border { Classes = { "thumbnail", "avatar" }, Child = icon }, box =>
                (box.Bounds.Size, Round: box.CornerRadius == (CornerRadius)box.FindResource("Radius.Pill")!,
                 Fill: ReferenceEquals(box.Background, box.FindResource("Brush.Sunken")), Icon: icon.Size));
        });

        Assert.Equal((new Size(32, 32), true, true, 16), look);
    }

    /// <summary>The line of a picture that is clicked takes the accent under the pointer and with the keyboard focus. In any other plain button it keeps its own.</summary>
    [Theory]
    [InlineData("thumbnail", "Brush.Accent")]
    [InlineData(null, "Brush.BorderStrong")]
    public async Task APictureThatIsClicked_TakesTheAccent_UnderThePointerAndWithTheKeyboardFocus(string? kind, string line)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var picture = new Border { Classes = { "thumbnail", "large" } };
            var button = new Button { Classes = { "plain" }, Content = picture };
            if (kind is not null)
                button.Classes.Add(kind);
            return ThemedWindow.Read(button, _ =>
            {
                var window = TopLevel.GetTopLevel(button)!;
                var atRest = ReferenceEquals(picture.BorderBrush, picture.FindResource("Brush.BorderStrong"));
                window.CaptureRenderedFrame();
                window.MouseMove(button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value);
                var over = button.IsPointerOver && ReferenceEquals(picture.BorderBrush, picture.FindResource(line));
                window.MouseMove(new Point(399, 199));
                button.Focus(NavigationMethod.Tab);
                var focused = !button.IsPointerOver && button.IsFocused && ReferenceEquals(picture.BorderBrush, picture.FindResource(line));
                return (AtRest: atRest, Over: over, Focused: focused);
            });
        });

        Assert.Equal((true, true, true), look);
    }

    /// <summary>A thumbnail without a size takes the place its container gives it, as a picture that fills a tile does.</summary>
    [Fact]
    public async Task WithoutASize_ItFillsItsPlace()
    {
        var bounds = await HeadlessApp.RunAsync(() =>
        {
            var box = new Border { Classes = { "thumbnail" } };
            return ThemedWindow.Read(new Grid { Width = 120, Height = 90, Children = { box } }, _ => box.Bounds.Size);
        });

        Assert.Equal(new Size(120, 90), bounds);
    }
}
