using Avalonia;
using Avalonia.Controls;

namespace Borea.UI.Tests;

/// <summary>The card that is not clicked: its class sets, by kind, its fill, its corner and its room.</summary>
public sealed class CardTests
{
    [Theory]
    [InlineData("card", 24, 24, "Brush.Surface", "Radius.Large")]
    [InlineData("card list", 24, 16, "Brush.Surface", "Radius.Large")]
    [InlineData("card row", 12, 12, "Brush.Surface", "Radius.Large")]
    [InlineData("card inset", 12, 12, "Brush.Background", "Radius.Medium")]
    [InlineData("card large", 32, 32, "Brush.Surface", "Radius.Large")]
    public async Task EachKind_HasItsRoom_ItsFillAndItsCorner(string kind, double side, double above, string fill, string corner)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var card = new Border { Child = new Border { Height = 40 } };
            card.Classes.AddRange(kind.Split(' '));
            return ThemedWindow.Read(card, _ => (card.Padding, card.Background, card.CornerRadius, Fill: card.FindResource(fill), Corner: card.FindResource(corner)));
        });

        Assert.Equal(new Thickness(side, above), look.Padding);
        Assert.Same(look.Fill, look.Background);
        Assert.Equal(look.Corner, look.CornerRadius);
    }
}
