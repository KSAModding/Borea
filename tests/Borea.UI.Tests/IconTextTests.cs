using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The icon and words of a button, the icon at 16, 2 past the edge and 6 before the words, in the words' color; and the fact that meta makes of them.</summary>
public sealed class IconTextTests
{
    [Fact]
    public async Task TheIcon_Is16_And6BeforeTheWords()
    {
        var (icon, words) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new IconText { Icon = IconKind.Plus, Text = "Add dependency" }, content =>
        {
            var (shape, text) = Parts(content);
            return ((shape.Kind, shape.Size, shape.Bounds), (text.Text, text.Bounds));
        }));

        Assert.Equal(IconKind.Plus, icon.Kind);
        Assert.Equal(16, icon.Size);
        Assert.Equal(6, words.Bounds.X - icon.Bounds.Right);
        Assert.Equal("Add dependency", words.Text);
    }

    /// <summary>Most icons leave about 2 of empty space in their box, so the icon sits 2 past the left edge, drawn whole.</summary>
    [Fact]
    public async Task TheIcon_Sits2OutOfTheEdge()
    {
        var (left, beforeWords, clips) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new IconText { Icon = IconKind.Plus, Text = "Add", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left }, content =>
        {
            var (shape, text) = Parts(content);
            return (shape.TranslatePoint(default, content)!.Value.X, content.Bounds.Width - text.Bounds.Width, content.ClipToBounds);
        }));

        Assert.Equal(-2, left);
        Assert.Equal(16 - 2 + 6, beforeWords);
        Assert.False(clips);
    }

    /// <summary>The capital letters stand a little below the middle of their line, and the icon is level with them. The line's height leaves whole pixels around the icon.</summary>
    [Theory]
    [InlineData("tertiary", 1, 2)]
    [InlineData("secondary", 1, 2)]
    [InlineData("chip", 1, 2)]
    [InlineData("tertiary", 2, 2.5)]
    [InlineData("secondary", 2, 2.5)]
    [InlineData("chip", 2, 2.5)]
    public async Task InAButton_TheIconIsLevelWithTheCapitals(string look, double scale, double below)
    {
        var (icon, line) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { look }, Content = new IconText { Icon = IconKind.Plus, Text = "Add" } }, button =>
        {
            var window = (Window)TopLevel.GetTopLevel(button)!;
            window.SetRenderScaling(scale);
            window.UpdateLayout();
            var (shape, words) = Parts(button.GetVisualDescendants().OfType<IconText>().Single());
            return (shape.Bounds.Y - words.Bounds.Y, words.Bounds.Height);
        }));

        Assert.Equal(20, line);
        Assert.Equal(below, icon);
    }

    /// <summary>A fact is as high as its icon, so its line does not make the row it stands in higher.</summary>
    [Fact]
    public async Task Meta_IsAsHighAsItsIcon()
    {
        var height = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new IconText { Icon = IconKind.HardDrive, Text = "12 MB", Classes = { "meta" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top }, content => content.Bounds.Height));

        Assert.Equal(16, height);
    }

    [Fact]
    public async Task TheIconsWeight_IsPassedOn()
    {
        var weight = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new IconText { Icon = IconKind.Play, IconWeight = IconWeight.Fill, Text = "Play" }, content => Parts(content).Icon.Weight));

        Assert.Equal(IconWeight.Fill, weight);
    }

    /// <summary>In a button, the words take the button's size, weight and color, and the icon takes the words' color.</summary>
    [Theory]
    [InlineData("primary large", 16, "Brush.OnAccent")]
    [InlineData("tertiary", 14, "Brush.Accent")]
    [InlineData("danger", 14, "Brush.Danger")]
    [InlineData("secondary", 14, "Brush.Text")]
    public async Task InAButton_TheIconAndTheWordsTakeTheButtonsColor(string classes, double size, string color)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var content = new IconText { Icon = IconKind.Plus, Text = "Add" };
            var button = new Button { Content = content };
            button.Classes.AddRange(classes.Split(' '));
            return ThemedWindow.Read(button, _ =>
            {
                var (icon, words) = Parts(content);
                var brush = button.FindResource(color);
                return (Icon: Same(icon.Foreground, brush), Words: Same(words.Foreground, brush), words.FontSize, words.FontWeight);
            });
        });

        Assert.True(look.Icon);
        Assert.True(look.Words);
        Assert.Equal(size, look.FontSize);
        Assert.Equal(FontWeight.SemiBold, look.FontWeight);
    }

    /// <summary>A fact, such as a size: small grey mono words, 4 after an icon that is not moved. The space between them takes the pointer too, for the tooltip.</summary>
    [Fact]
    public async Task Meta_IsSmallGreyMonoWords_4AfterAnIconInItsPlace()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var content = new IconText { Icon = IconKind.HardDrive, Text = "12 MB", Classes = { "meta" } };
            return ThemedWindow.Read(new StackPanel { Children = { content } }, panel =>
            {
                var (icon, words) = Parts(content);
                var grey = panel.FindResource("Brush.TextSecondary");
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                return (Icon: icon.TranslatePoint(default, content)!.Value.X, Words: words.TranslatePoint(default, content)!.Value.X, words.FontSize,
                    Mono: Equals(words.FontFamily, panel.FindResource("Font.Mono")), Grey: Same(icon.Foreground, grey) && Same(words.Foreground, grey),
                    Gap: content.InputHitTest(new Point(18, 8)) is not null);
            });
        });

        Assert.Equal((0d, 20d, 12d, true, true, true), look);
    }

    [Fact]
    public async Task Meta_EndsWordsThatDoNotFit()
    {
        var trimmed = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new IconText { Icon = IconKind.GitCommit, Text = "1.4.2-beta.20261223.build.77", MaxWidth = 100, Classes = { "meta" } },
            content => Parts(content).Words.TextLayout.TextLines[0].HasCollapsed));

        Assert.True(trimmed);
    }

    [Fact]
    public async Task AScreenReader_FindsTheWords()
    {
        var read = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new IconText { Icon = IconKind.HardDrive, Text = "12 MB", Classes = { "meta" } },
            content => ControlAutomationPeer.CreatePeerForElement(Parts(content).Words).IsControlElement()));

        Assert.True(read);
    }

    private static bool Same(IBrush? brush, object? expected) =>
        brush is ISolidColorBrush solid && expected is ISolidColorBrush other && solid.Color == other.Color;

    private static (Icon Icon, TextBlock Words) Parts(IconText content) =>
        (content.GetVisualDescendants().OfType<Icon>().Single(), content.GetVisualDescendants().OfType<TextBlock>().Single());
}
