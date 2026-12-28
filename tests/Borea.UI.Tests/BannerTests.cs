using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The banner: a message that stays on a page, with an icon, a title, the actions a screen writes and a close button.
/// With no class it is neutral; a status class gives it that status's colors and the triangle.
/// </summary>
public sealed class BannerTests
{
    [Fact]
    public async Task AMessageAlone_ShowsTheIconAndTheMessage_In16By10_WithACornerOf12()
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Banner { Message = "A newer release is available." }, banner =>
        {
            var message = Part<TextBlock>(banner, "PART_Message");
            return (banner.Bounds.Height, Icon: In(Part<Icon>(banner, "PART_Icon"), banner), Message: In(message, banner), message.TextWrapping,
                Title: Part<TextBlock>(banner, "PART_Title").IsVisible, Close: Part<Button>(banner, "PART_CloseButton").IsVisible,
                Box(banner).CornerRadius, Medium: banner.FindResource("Radius.Medium"));
        }));

        // the icon is the first line: 24, with 10 above and below it and the line around the banner
        Assert.Equal(46, look.Height);
        Assert.Equal(new Rect(17, 11, 24, 24), look.Icon);
        Assert.Equal(12, look.Message.Left - look.Icon.Right);
        // the words stand in the middle of the icon's line, and reach the other edge
        Assert.InRange(look.Message.Center.Y - look.Icon.Center.Y, -1, 1);
        Assert.Equal(600 - 17, look.Message.Right);
        Assert.Equal(TextWrapping.Wrap, look.TextWrapping);
        Assert.False(look.Title);
        Assert.False(look.Close);
        Assert.Equal(look.Medium, look.CornerRadius);
    }

    [Fact]
    public async Task ItsLiveSetting_ReachesTheMessage()
    {
        var setting = await HeadlessApp.RunAsync(() =>
        {
            var banner = new Banner { Message = "The saves are backed up." };
            AutomationProperties.SetLiveSetting(banner, AutomationLiveSetting.Polite);
            return Show(banner, shown => AutomationProperties.GetLiveSetting(Part<TextBlock>(shown, "PART_Message")));
        });

        Assert.Equal(AutomationLiveSetting.Polite, setting);
    }

    [Fact]
    public async Task AScreenReader_FindsTheTitleAndTheMessage()
    {
        var found = await HeadlessApp.RunAsync(() => Show(new Banner { Title = "The game changed", Message = "Some mods may not load." }, banner =>
            new[] { "PART_Title", "PART_Message" }.Select(name => ControlAutomationPeer.CreatePeerForElement(Part<TextBlock>(banner, name)).IsControlElement()).ToList()));

        Assert.Equal([true, true], found);
    }

    /// <summary>Neutral is the sunken fill with no line and grey words; a status takes its fill, its line, its color and the triangle.</summary>
    [Theory]
    [InlineData(null, "Brush.Sunken", null, "Brush.TextSecondary", "Brush.Text", IconKind.Info, "Brush.TextSecondary")]
    [InlineData("warning", "Brush.WarningFill", "Brush.WarningLine", "Brush.Warning", "Brush.Warning", IconKind.Warning, "Brush.Text")]
    [InlineData("danger", "Brush.DangerFill", "Brush.DangerLine", "Brush.Danger", "Brush.Danger", IconKind.Warning, "Brush.Text")]
    public async Task AStatus_TakesItsFill_ItsLine_ItsColor_AndItsIcon(string? status, string fill, string? line, string words, string title, IconKind icon, string close)
    {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            var look = await HeadlessApp.RunAsync(() =>
            {
                var banner = new Banner { Title = "Untested build", Message = "Tell us if something does not work.", CloseCommand = new Counter() };
                if (status is not null)
                    banner.Classes.Add(status);
                return Show(banner, _ =>
                {
                    Color? Of(string? key) => key is null ? null : ((ISolidColorBrush)banner.FindResource(key)!).Color;
                    Color Drawn(IBrush? brush) => ((ISolidColorBrush)brush!).Color;
                    var box = Box(banner);
                    var shown = Part<Icon>(banner, "PART_Icon");
                    var x = Part<Icon>(banner, "PART_CloseIcon");
                    return (Fill: Drawn(box.Background), Line: Drawn(box.BorderBrush), box.BorderThickness,
                        Message: Drawn(Part<TextBlock>(banner, "PART_Message").Foreground), Title: Drawn(Part<TextBlock>(banner, "PART_Title").Foreground),
                        shown.Kind, Icon: Drawn(shown.Foreground), Close: Drawn(x.Foreground),
                        Expected: (Fill: Of(fill), Line: Of(line), Words: Of(words), Title: Of(title), Close: Of(close)));
                }, theme);
            });

            Assert.Equal(look.Expected.Fill, look.Fill);
            Assert.Equal(look.Expected.Line ?? Colors.Transparent, look.Line);
            // the line takes its room in every banner, so a neutral one and a status one are of one size
            Assert.Equal(new Thickness(1), look.BorderThickness);
            Assert.Equal(look.Expected.Words, look.Message);
            Assert.Equal(look.Expected.Words, look.Icon);
            Assert.Equal(look.Expected.Title, look.Title);
            Assert.Equal(icon, look.Kind);
            // the x is grey as an icon by itself is, and in the text color on a status's fill
            Assert.Equal(look.Expected.Close, look.Close);
        }
    }

    [Fact]
    public async Task ATitle_StandsAboveTheMessage_OnTheIconsLine()
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Banner { Title = "Testers wanted", Message = "Try the beta of the next release." }, banner =>
        {
            var title = Part<TextBlock>(banner, "PART_Title");
            return (Title: In(title, banner), Message: In(Part<TextBlock>(banner, "PART_Message"), banner), Icon: In(Part<Icon>(banner, "PART_Icon"), banner),
                title.FontWeight, banner.Bounds.Height);
        }));

        Assert.Equal(FontWeight.SemiBold, look.FontWeight);
        Assert.InRange(look.Title.Center.Y - look.Icon.Center.Y, -1, 1);
        Assert.Equal(8, look.Message.Top - look.Title.Bottom);
        Assert.Equal(look.Title.Left, look.Message.Left);
        // the words have as much room under them as above them
        Assert.Equal(look.Title.Top, look.Height - look.Message.Bottom);
    }

    [Fact]
    public async Task TheActions_StandBesideTheWords_OnTheFirstLine_WithTheirWordsAtTheBannersEdge()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var first = new Button { Classes = { "tertiary" }, Content = "Update" };
            var second = new Button { Classes = { "tertiary" }, Content = "More" };
            var banner = new Banner { Message = "A newer release.", Actions = { first, second } };
            return Show(banner, _ => (First: In(first, banner), Second: In(second, banner), Message: In(Part<TextBlock>(banner, "PART_Message"), banner),
                Icon: In(Part<Icon>(banner, "PART_Icon"), banner), banner.Bounds.Height));
        });

        // a button keeps 8 around its words, so it stands 8 past the padding and its words end at it
        Assert.Equal(600 - 17 + 8, look.Second.Right);
        Assert.Equal(8, look.Second.Left - look.First.Right);
        Assert.Equal(16, look.First.Left - look.Message.Right);
        // a button is taller than the line and stands in its middle, so the banner is no higher for it
        Assert.Equal(look.Icon.Center.Y, look.First.Center.Y);
        Assert.Equal(look.Icon.Center.Y, look.Second.Center.Y);
        Assert.Equal(46, look.Height);
    }

    [Fact]
    public async Task ActionsWiderThanAThirdOfTheBanner_GoUnderTheWords_AtTheirLeftEdge()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var first = new Button { Classes = { "tertiary" }, Content = "Keep this build of the game" };
            var second = new Button { Classes = { "tertiary" }, Content = "See more" };
            var banner = new Banner { Message = "A newer build is available.", Actions = { first, second } };
            return Show(banner, _ =>
            {
                var message = Part<TextBlock>(banner, "PART_Message");
                var words = first.GetVisualDescendants().OfType<TextBlock>().First();
                return (First: In(first, banner), Second: In(second, banner), Words: In(words, banner), Message: In(message, banner), banner.Bounds.Height,
                    Wide: second.Bounds.Right - first.Bounds.Left);
            });
        });

        // the two take more than a third of the 566 inside the banner
        Assert.True(look.Wide > 566 / 3.0);
        Assert.True(look.First.Top > look.Message.Top);
        Assert.Equal(look.Message.Left, look.Words.Left);
        Assert.Equal(look.First.Top, look.Second.Top);
        Assert.InRange(look.Words.Top - look.Message.Bottom, 6, 10);
        // the words reach the banner's other edge, since nothing stands beside them
        Assert.Equal(600 - 17, look.Message.Right);
        // under the actions' words there is as much room as above the message
        Assert.InRange(look.Height - look.Words.Bottom - look.Message.Top, -1, 1);
    }

    [Fact]
    public async Task AnActionThatIsHidden_TakesNoRoom()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var banner = new Banner { Message = "A newer release is available.", Actions = { new Button { Classes = { "tertiary" }, Content = "Update now", IsVisible = false } } };
            return Show(banner, _ => In(Part<TextBlock>(banner, "PART_Message"), banner).Right);
        });

        Assert.Equal(600 - 17, look);
    }

    [Fact]
    public async Task TheCloseButton_ShowsWithItsCommand_AtTheEnd_AndRunsIt()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var action = new Button { Classes = { "tertiary" }, Content = "See more" };
            var banner = new Banner { Message = "A newer release is available.", CloseCommand = command, CloseText = "Dismiss", Actions = { action } };
            return Show(banner, _ =>
            {
                var close = Part<Button>(banner, "PART_CloseButton");
                var x = Part<Icon>(banner, "PART_CloseIcon");
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(close)).Invoke();
                return (close.IsVisible, Look: close.Classes.Contains("icon"), Name: AutomationProperties.GetName(close), Tip: ToolTip.GetTip(close),
                    X: In(x, banner), x.Kind, Close: In(close, banner), Action: In(action, banner), Icon: In(Part<Icon>(banner, "PART_Icon"), banner),
                    Message: In(Part<TextBlock>(banner, "PART_Message"), banner), command.Runs);
            });
        });

        Assert.True(look.IsVisible);
        Assert.True(look.Look);
        Assert.Equal(("Dismiss", "Dismiss", IconKind.X), (look.Name, look.Tip, look.Kind));
        // the x ends where the padding starts, and stands on the first line
        Assert.Equal(600 - 17, look.X.Right);
        Assert.Equal(look.Icon.Center.Y, look.Close.Center.Y);
        // the action's words end 16 before the x: the two buttons touch
        Assert.Equal(look.Close.Left, look.Action.Right);
        Assert.Equal(16, look.Action.Left - look.Message.Right);
        Assert.Equal(1, look.Runs);
    }

    [Fact]
    public async Task WithACloseButtonAlone_TheWordsEnd16BeforeTheX()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var banner = new Banner { Message = string.Join(' ', Enumerable.Repeat("A newer release is available.", 6)), CloseCommand = new Counter() };
            return Show(banner, _ => (Words: In(Part<StackPanel>(banner, "PART_Words"), banner), X: In(Part<Icon>(banner, "PART_CloseIcon"), banner),
                Lines: Part<TextBlock>(banner, "PART_Message").TextLayout.TextLines.Count));
        });

        Assert.True(look.Lines > 1);
        Assert.Equal(16, look.X.Left - look.Words.Right);
    }

    [Fact]
    public async Task TheMessage_CanBeSelected()
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Banner { Classes = { "danger" }, Message = "Cannot reach GitHub." }, banner =>
        {
            var message = Part<SelectableTextBlock>(banner, "PART_Message");
            message.SelectAll();
            return (message.SelectedText, message.Focusable, message.IsTabStop);
        }));

        Assert.Equal("Cannot reach GitHub.", look.SelectedText);
        // a press gives it the focus, which the copy keys need, and Tab goes on to the buttons
        Assert.True(look.Focusable);
        Assert.False(look.IsTabStop);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("warning")]
    [InlineData("danger")]
    public async Task Compact_Is12By6_WithoutAnIcon(string? status)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var banner = new Banner { Classes = { "compact" }, Message = "The game is running." };
            if (status is not null)
                banner.Classes.Add(status);
            return Show(banner, _ => (banner.Bounds.Height, Icon: Part<Icon>(banner, "PART_Icon").IsVisible, Message: In(Part<TextBlock>(banner, "PART_Message"), banner)));
        });

        Assert.Equal(38, look.Height);
        Assert.False(look.Icon);
        // the words start at the padding, where the icon would be, and stand in the middle of the height
        Assert.Equal(13, look.Message.Left);
        Assert.InRange(look.Message.Center.Y, 18, 20);
    }

    [Fact]
    public async Task WhatAScreenWritesIntoTheActions_ReadsTheBannersData()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var action = new Button { [!Button.CommandProperty] = new Binding(), Content = "See more" };
            var banner = new Banner { Message = "A newer release is available.", Actions = { action } };
            return Show(new Border { DataContext = command, Child = banner }, _ =>
            {
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(action)).Invoke();
                return (Same: ReferenceEquals(action.Command, command), command.Runs);
            });
        });

        Assert.True(look.Same);
        Assert.Equal(1, look.Runs);
    }

    /// <summary>Shows the banner 600 wide in the library's theme.</summary>
    private static T Show<TControl, T>(TControl content, Func<TControl, T> read, ThemeVariant? theme = null)
        where TControl : Control
    {
        var window = new Window { Styles = { new BoreaTheme() }, Width = 800, Height = 400, RequestedThemeVariant = theme ?? ThemeVariant.Dark };
        window.Content = new StackPanel { Width = 600, Children = { content } };
        window.Show();
        try
        {
            window.UpdateLayout();
            return read(content);
        }
        finally
        {
            window.Close();
        }
    }

    private static Rect In(Visual visual, Visual banner) => new(visual.TranslatePoint(default, banner)!.Value, visual.Bounds.Size);

    private static Border Box(Banner banner) => banner.GetVisualDescendants().OfType<Border>().First();

    private static T Part<T>(Banner banner, string name)
        where T : Control => banner.GetVisualDescendants().OfType<T>().Single(part => part.Name == name);

    private sealed class Counter : ICommand
    {
        public int Runs { get; private set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Runs++;
    }
}
