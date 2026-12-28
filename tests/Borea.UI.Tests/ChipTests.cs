using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The chip: a small box that names or marks the thing beside it, with words and at times an icon. With no class it is
/// a grey line around grey words; a status class gives it that status's fill, line and color.
/// </summary>
public sealed class ChipTests
{
    [Fact]
    public async Task ItIs24High_WithMonoWordsAt11_AndAsWideAsItsWords()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chip = new Chip { Text = "0.8.44", HorizontalAlignment = HorizontalAlignment.Left };
            return ThemedWindow.Read(new StackPanel { Children = { chip } }, _ =>
            {
                var words = chip.GetVisualDescendants().OfType<TextBlock>().Single();
                var box = chip.GetVisualDescendants().OfType<Border>().First();
                return (chip.Bounds.Height, words.Text, words.FontSize, Mono: Equals(words.FontFamily, chip.FindResource("Font.Mono")),
                    Wide: chip.Bounds.Width - words.Bounds.Width, box.CornerRadius, Small: chip.FindResource("Radius.Small"),
                    Icon: chip.GetVisualDescendants().OfType<Icon>().Any(icon => icon.IsVisible));
            });
        });

        Assert.Equal(24, look.Height);
        Assert.Equal("0.8.44", look.Text);
        Assert.Equal(11, look.FontSize);
        Assert.True(look.Mono);
        // 6 at each side and the line
        Assert.Equal(14, look.Wide);
        Assert.Equal(look.Small, look.CornerRadius);
        Assert.False(look.Icon);
    }

    [Fact]
    public async Task AScreenReader_FindsTheWords()
    {
        var found = await HeadlessApp.RunAsync(() =>
        {
            var chip = new Chip { Text = "Starter" };
            return ThemedWindow.Read(new StackPanel { Children = { chip } }, _ =>
                ControlAutomationPeer.CreatePeerForElement(chip.GetVisualDescendants().OfType<TextBlock>().Single()).IsControlElement());
        });

        Assert.True(found);
    }

    /// <summary>With no class the chip is a grey line with no fill; a status takes its fill, its line and its color.</summary>
    [Theory]
    [InlineData(null, null, "Brush.BorderStrong", "Brush.TextSecondary")]
    [InlineData("positive", "Brush.PositiveFill", "Brush.PositiveLine", "Brush.Positive")]
    [InlineData("warning", "Brush.WarningFill", "Brush.WarningLine", "Brush.Warning")]
    [InlineData("danger", "Brush.DangerFill", "Brush.DangerLine", "Brush.Danger")]
    [InlineData("info", "Brush.InfoFill", "Brush.InfoLine", "Brush.Info")]
    [InlineData("alt-info", "Brush.AltInfoFill", "Brush.AltInfoLine", "Brush.AltInfo")]
    public async Task AStatus_TakesItsFill_ItsLine_AndItsColorForWordsAndIcon(string? status, string? fill, string line, string color)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chip = new Chip { Icon = IconKind.Check, Text = "Compatible" };
            if (status is not null)
                chip.Classes.Add(status);
            return ThemedWindow.Read(new StackPanel { Children = { chip } }, _ =>
            {
                var box = chip.GetVisualDescendants().OfType<Border>().First();
                var words = chip.GetVisualDescendants().OfType<TextBlock>().Single();
                var icon = chip.GetVisualDescendants().OfType<Icon>().Single();
                return (Fill: fill is null ? box.Background is ISolidColorBrush { Color.A: 0 } : ReferenceEquals(box.Background, chip.FindResource(fill)),
                    Line: ReferenceEquals(box.BorderBrush, chip.FindResource(line)),
                    Words: ReferenceEquals(words.Foreground, chip.FindResource(color)),
                    Icon: ReferenceEquals(icon.Foreground, chip.FindResource(color)));
            });
        });

        Assert.Equal((true, true, true, true), look);
    }

    /// <summary>The icon sits before the words as an icon beside words does: at 16, 6 before them.</summary>
    [Fact]
    public async Task AnIcon_SitsBeforeTheWords()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chip = new Chip { Icon = IconKind.Cube, Text = "Starter", HorizontalAlignment = HorizontalAlignment.Left };
            return ThemedWindow.Read(new StackPanel { Children = { chip } }, _ =>
            {
                var icon = chip.GetVisualDescendants().OfType<Icon>().Single();
                var words = chip.GetVisualDescendants().OfType<TextBlock>().Single();
                return (icon.Kind, icon.IsVisible, icon.Bounds.Size, Gap: words.Bounds.Left - icon.Bounds.Right);
            });
        });

        Assert.Equal((IconKind.Cube, true, new Avalonia.Size(16, 16), 6d), look);
    }

    /// <summary>In less room than its words need the chip stays in its place and ends the words in "…".</summary>
    [Fact]
    public async Task WordsThatDoNotFit_AreCutInsideTheChip()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chip = new Chip { Text = "Kitten Space Agency 2026.9.4.5400", MaxWidth = 90, HorizontalAlignment = HorizontalAlignment.Left };
            return ThemedWindow.Read(new StackPanel { Children = { chip } }, _ =>
            {
                var words = chip.GetVisualDescendants().OfType<TextBlock>().Single();
                return (Cut: words.TextLayout.TextLines.Any(line => line.HasCollapsed), Inside: words.Bounds.Width <= chip.Bounds.Width - 14);
            });
        });

        Assert.Equal((true, true), look);
    }
}
