using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The switch: its words, which can be left out, and the track 16 after them. One that fills its place has the track
/// at its right edge.
/// </summary>
public sealed class ToggleSwitchTests
{
    [Fact]
    public async Task ItsTrack_Follows16AfterItsWords_OrStandsAtTheRightEdgeOfItsPlace()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var tight = new ToggleSwitch { Content = "Show closed" };
            var wide = new ToggleSwitch { Content = "Show closed", Width = 340 };
            var full = new ToggleSwitch { Content = "Show closed", HorizontalAlignment = HorizontalAlignment.Stretch };
            return ThemedWindow.Read(new StackPanel { Children = { tight, wide, full } }, panel =>
                (Gap: Left(Track(tight), tight) - Words(tight).Bounds.Width,
                 TightEnd: tight.Bounds.Width - Left(Track(tight), tight),
                 Wide: Left(Track(wide), wide),
                 Full: Left(Track(full), full),
                 Place: panel.Bounds.Width,
                 WordsAt: Left(Words(full), full)));
        });

        Assert.Equal(16, look.Gap, 1.0);
        Assert.Equal(40, look.TightEnd);
        Assert.Equal(300, look.Wide);
        Assert.Equal(look.Place - 40, look.Full);
        Assert.Equal(0, look.WordsAt);
    }

    [Fact]
    public async Task LongWords_WrapBesideTheTrack()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var toggle = new ToggleSwitch { Content = "Load the pictures of a description from the hosts its author chose", Width = 200 };
            return ThemedWindow.Read(new StackPanel { Children = { toggle } }, _ => (Words(toggle).TextLayout.TextLines.Count, Words(toggle).Bounds.Width, Track: Left(Track(toggle), toggle)));
        });

        Assert.True(look.Count > 1);
        Assert.True(look.Width <= 144);
        Assert.Equal(160, look.Track);
    }

    [Theory]
    [InlineData(null, FontWeight.Normal)]
    [InlineData("heading-sm", FontWeight.SemiBold)]
    public async Task ItsWords_AreBodyText_OrALabel(string? style, FontWeight weight)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var toggle = new ToggleSwitch { Content = "Hide installed" };
            var text = new TextBlock { Text = "Hide installed", Classes = { style ?? "body-md" } };
            if (style is not null)
                toggle.Classes.Add(style);
            return ThemedWindow.Read(new StackPanel { Children = { toggle, text } }, _ =>
                (Words(toggle).FontWeight, Words(toggle).FontSize, Same: Words(toggle).Bounds.Size == text.DesiredSize, Color: ReferenceEquals(Words(toggle).Foreground, toggle.FindResource("Brush.Text"))));
        });

        Assert.Equal(weight, look.FontWeight);
        Assert.Equal(14, look.FontSize);
        Assert.True(look.Same);
        Assert.True(look.Color);
    }

    [Fact]
    public async Task AClickOnItsWords_FlipsIt_AndAScreenReaderSaysThem()
    {
        var (flipped, name) = await HeadlessApp.RunAsync(() =>
        {
            var toggle = new ToggleSwitch { Content = "Show closed", Width = 340 };
            return ThemedWindow.Read(new StackPanel { Children = { toggle } }, panel =>
            {
                var window = (Window)TopLevel.GetTopLevel(panel)!;
                var words = Words(toggle).TranslatePoint(new Point(5, 5), window)!.Value;
                window.MouseDown(words, MouseButton.Left);
                window.MouseUp(words, MouseButton.Left);
                return (toggle.IsChecked, ControlAutomationPeer.CreatePeerForElement(toggle).GetName());
            });
        });

        Assert.True(flipped);
        Assert.Equal("Show closed", name);
    }

    private static TextBlock Words(ToggleSwitch toggle) => toggle.GetVisualDescendants().OfType<TextBlock>().First();

    private static Border Track(ToggleSwitch toggle) => toggle.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "OuterBorder");

    private static double Left(Visual part, Visual toggle) => part.TranslatePoint(default, toggle)!.Value.X;
}
