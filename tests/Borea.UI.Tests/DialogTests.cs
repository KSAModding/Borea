using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The dialog: a dimmed backdrop over the window and a card in its middle, with the title and the close button, a
/// line, the body and the buttons. The body scrolls in a low window and the buttons stay.
/// </summary>
public sealed class DialogTests
{
    [Theory]
    [InlineData(null, 1000, 560)]
    [InlineData("large", 1000, 800)]
    [InlineData(null, 500, 452)]
    [InlineData("large", 500, 452)]
    public async Task TheCard_Is560WideOr800WhenLarge_AndNarrowerWhenTheWindowIs(string? size, double window, double width)
    {
        var look = await HeadlessApp.RunAsync(() => InWindow(new Dialog { Title = "Delete instance", Content = new Border { Height = 80 } }, window, 700, (dialog, _) =>
        {
            if (size is not null)
            {
                dialog.Classes.Add(size);
                dialog.UpdateLayout();
            }

            var card = Card(dialog);
            dialog.TryFindResource("Shadow.Large", dialog.ActualThemeVariant, out var shadow);
            return (Backdrop: dialog.Bounds.Size, card.BorderThickness, Shadowed: Equals(card.BoxShadow, shadow), Fill: Part<Panel>(dialog, "PART_Backdrop").Background, Dim: dialog.FindResource("Brush.Backdrop"),
                card.Bounds.Width, Left: card.Bounds.Left, Right: dialog.Bounds.Width - card.Bounds.Right, Top: card.Bounds.Top, Bottom: dialog.Bounds.Height - card.Bounds.Bottom);
        }));

        // the backdrop fills the window, and the card stands in its middle
        Assert.Equal(new Size(window, 700), look.Backdrop);
        Assert.Same(look.Dim, look.Fill);
        Assert.Equal(width, look.Width);
        Assert.Equal(look.Left, look.Right);
        Assert.InRange(look.Top - look.Bottom, -1, 1);
        // the dimmed window and the shadow set it off, so it has no line
        Assert.Equal(default, look.BorderThickness);
        Assert.True(look.Shadowed);
    }

    [Fact]
    public async Task TheCardKeepsItsInsetFromTheWindow_SoAnAppWithARailCentersItOverItsPages()
    {
        var card = await HeadlessApp.RunAsync(() => InWindow(new Dialog { Title = "Delete instance", Inset = new Thickness(104, 24, 24, 24), Content = new Border { Height = 80 } }, 1000, 700, (dialog, _) =>
            Card(dialog).Bounds));

        // 560 wide in the 872 that are left of the rail and the room around the card
        Assert.Equal(104 + (872 - 560) / 2, card.Left);
        Assert.Equal(560, card.Width);
    }

    [Fact]
    public async Task TheHeader_IsTheTitleAndTheCloseButton_24In_WithALineUnderIt_AndTheBodyStarts32UnderTheLine()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var body = new Border { Height = 80 };
            return InWindow(new Dialog { Title = "Delete instance", CloseCommand = new Counter(), CloseText = "Close", Content = body }, 1000, 700, (dialog, _) =>
            {
                var card = Card(dialog);
                var title = Part<TextBlock>(dialog, "PART_Title");
                var close = Part<Button>(dialog, "PART_CloseButton");
                var line = card.GetVisualDescendants().OfType<Separator>().Single();
                Rect In(Visual visual) => new(visual.TranslatePoint(default, card)!.Value, visual.Bounds.Size);
                return (title.Text, title.FontSize, title.TextWrapping, Title: In(title), Close: In(close), Name: AutomationProperties.GetName(close),
                    Icon: close.GetVisualDescendants().OfType<Icon>().Single().Kind, Look: close.Classes.Contains("icon"),
                    Line: In(line), Body: In(body), Card: card.Bounds.Size, LineFill: line.Background, Page: dialog.FindResource("Brush.Background"));
            });
        });

        Assert.Equal(("Delete instance", 24, TextWrapping.Wrap), (look.Text, look.FontSize, look.TextWrapping));
        Assert.Equal(24, look.Title.Left);
        Assert.Equal(24, look.Close.Top);
        Assert.Equal(24, look.Card.Width - look.Close.Right);
        Assert.Equal(("Close", IconKind.X, true), (look.Name, look.Icon, look.Look));
        Assert.Equal(24, look.Line.Top - look.Close.Bottom);
        Assert.Equal((0, look.Card.Width), (look.Line.Left, look.Line.Width));
        Assert.Same(look.Page, look.LineFill);
        Assert.Equal(32, look.Body.Top - look.Line.Bottom);
        Assert.Equal((24, 24), (look.Body.Left, look.Card.Width - look.Body.Right));
        // with no buttons the body ends 24 above the card's edge
        Assert.Equal(24, look.Card.Height - look.Body.Bottom);
    }

    [Fact]
    public async Task AHeaderOfTheScreensOwn_StandsInTheTitlesPlace()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var header = new StackPanel { Children = { new TextBlock { Text = "Borea 1.4" }, new TextBlock { Text = "2026-12-01" } } };
            return InWindow(new Dialog { Title = "Unused", Header = header, Content = new Border { Height = 80 } }, 1000, 700, (dialog, _) =>
                (Title: Part<TextBlock>(dialog, "PART_Title").IsVisible, Header: header.IsEffectivelyVisible && header.Bounds.Width > 0,
                    Left: header.TranslatePoint(default, Card(dialog))!.Value.X));
        });

        Assert.False(look.Title);
        Assert.True(look.Header);
        Assert.Equal(24, look.Left);
    }

    [Fact]
    public async Task WhatAScreenWritesIntoTheHeaderAndTheFooter_ReadsTheDialogsData()
    {
        var texts = await HeadlessApp.RunAsync(() =>
        {
            var header = new TextBlock { [!TextBlock.TextProperty] = new Binding() };
            var footer = new Button { [!ContentControl.ContentProperty] = new Binding() };
            return InWindow(new Dialog { DataContext = "Delete", Header = header, Footer = footer, Content = new Border { Height = 80 } }, 1000, 700, (dialog, _) =>
                (header.Text, footer.Content, Parents: (header.Parent == dialog, footer.Parent == dialog)));
        });

        Assert.Equal(("Delete", "Delete", (true, true)), texts);
    }

    [Fact]
    public async Task TheFooter_Stands24UnderTheBody_With24AtItsSidesAndUnderIt()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var body = new Border { Height = 80 };
            var footer = new Border { Height = 40 };
            return InWindow(new Dialog { Title = "Delete instance", Content = body, Footer = footer }, 1000, 700, (dialog, _) =>
            {
                var card = Card(dialog);
                Rect In(Visual visual) => new(visual.TranslatePoint(default, card)!.Value, visual.Bounds.Size);
                return (Body: In(body), Footer: In(footer), Card: card.Bounds.Size, Line: Part<Border>(dialog, "PART_Footer").BorderThickness);
            });
        });

        Assert.Equal(24, look.Footer.Top - look.Body.Bottom);
        Assert.Equal((24, 24, 24), (look.Footer.Left, look.Card.Width - look.Footer.Right, look.Card.Height - look.Footer.Bottom));
        Assert.Equal(default, look.Line);
    }

    [Fact]
    public async Task ABodyTooHighForTheWindow_Scrolls_AndTheButtonsStayUnderALine()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var body = new Border { Height = 900 };
            var footer = new Border { Height = 40 };
            return InWindow(new Dialog { Title = "Delete instance", Content = body, Footer = footer }, 1000, 500, (dialog, _) =>
            {
                var card = Card(dialog);
                var holder = Part<Border>(dialog, "PART_Footer");
                var scroll = dialog.Scroll!;
                return (Card: card.Bounds, Scrolls: scroll.Extent.Height > scroll.Viewport.Height, Extent: scroll.Extent.Height,
                    FooterBottom: footer.TranslatePoint(new Point(0, 40), card)!.Value.Y, FooterTop: footer.TranslatePoint(default, holder)!.Value.Y,
                    holder.BorderThickness, Line: holder.BorderBrush, Page: dialog.FindResource("Brush.Background"));
            });
        });

        // the card keeps 24 from the window above and below
        Assert.Equal((24, 452), (look.Card.Top, look.Card.Height));
        Assert.True(look.Scrolls);
        // the body's 32 above and 24 under it scroll with it
        Assert.Equal(900 + 32 + 24, look.Extent);
        Assert.Equal(new Thickness(0, 1, 0, 0), look.BorderThickness);
        Assert.Same(look.Page, look.Line);
        // 24 between the line and the buttons, and 24 under them
        Assert.Equal(25, look.FooterTop);
        Assert.Equal(24, look.Card.Height - look.FooterBottom);
    }

    /// <summary>The line takes room from the body, so it comes and goes at the same height of the body, growing or shrinking.</summary>
    [Fact]
    public async Task TheLineOverTheButtons_ComesWhenTheBodyStopsFitting_AndGoesWhenItFitsAgain()
    {
        var lines = await HeadlessApp.RunAsync(() =>
        {
            var body = new Border { Height = 100 };
            return InWindow(new Dialog { Title = "Delete instance", CloseCommand = new Counter(), Content = body, Footer = new Border { Height = 40 } }, 1000, 500, (dialog, window) =>
            {
                var footer = Part<Border>(dialog, "PART_Footer");
                bool LineAt(double height)
                {
                    body.Height = height;
                    window.UpdateLayout();
                    return footer.BorderThickness.Top == 1;
                }

                // the card may be 452 high: the header, the room around the body and the footer leave the body 251
                return (Fits: LineAt(251), Over: LineAt(252), StillOver: LineAt(400), Back: LineAt(252), FitsAgain: LineAt(251), Small: LineAt(100));
            });
        });

        Assert.Equal((false, true, true, true, false, false), lines);
    }

    [Theory]
    [InlineData(900, 760)]
    [InlineData(500, 452)]
    public async Task ATallDialogThatDoesNotScroll_TakesTheWindowsHeightUpTo760_AndItsBodyFillsWhatIsLeft(double window, double height)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var body = new Border();
            var dialog = new Dialog { Title = "Settings", Classes = { "large", "tall" }, Padding = default, Content = body };
            ScrollViewer.SetVerticalScrollBarVisibility(dialog, ScrollBarVisibility.Disabled);
            return InWindow(dialog, 1000, window, (_, _) =>
            {
                var card = Card(dialog);
                return (card.Bounds.Height, Body: body.Bounds.Size, Under: card.Bounds.Height - body.TranslatePoint(default, card)!.Value.Y);
            });
        });

        Assert.Equal(height, look.Height);
        // edge to edge, down to the card's lower edge
        Assert.Equal(new Size(800, look.Under), look.Body);
    }

    [Fact]
    public async Task APressOnTheBackdrop_ClosesTheDialog_ButNotOneOnTheCard_NorWhileItMayNotClose()
    {
        var closes = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            return InWindow(new Dialog { Title = "Delete instance", CloseCommand = command, Content = new Border { Height = 80 } }, 1000, 700, (dialog, window) =>
            {
                var card = Card(dialog);
                Press(window, card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height - 8), window)!.Value);
                var onCard = command.Runs;
                Press(window, new Point(10, 10));
                var onBackdrop = command.Runs;
                dialog.IsCloseEnabled = false;
                Press(window, new Point(10, 10));
                var atWork = (command.Runs, dialog.TryClose(), Part<Button>(dialog, "PART_CloseButton").IsEffectivelyEnabled);
                dialog.IsCloseEnabled = true;
                dialog.IsLightDismissEnabled = false;
                Press(window, new Point(10, 10));
                var buttonsOnly = (command.Runs, dialog.TryClose());
                Click(Part<Button>(dialog, "PART_CloseButton"));
                var closeButton = command.Runs;
                dialog.IsLightDismissEnabled = true;
                command.Refuses = true;
                Press(window, new Point(10, 10));
                return (onCard, onBackdrop, atWork, buttonsOnly, closeButton, Refused: (command.Runs, dialog.TryClose()));
            });
        });

        Assert.Equal(0, closes.onCard);
        Assert.Equal(1, closes.onBackdrop);
        Assert.Equal((1, false, false), closes.atWork);
        Assert.Equal((1, false), closes.buttonsOnly);
        // the close button still closes a dialog that a press beside it does not
        Assert.Equal(2, closes.closeButton);
        Assert.Equal((2, false), closes.Refused);
    }

    [Fact]
    public async Task TryClose_RunsTheCloseCommand_ForTheScreensEscapeKey_AndADialogWithoutOneStays_WithNoCloseButton()
    {
        var closed = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            return InWindow(new Dialog { Title = "Delete instance", CloseCommand = command }, 1000, 700, (dialog, _) =>
            {
                var button = Part<Button>(dialog, "PART_CloseButton");
                var ran = (dialog.TryClose(), command.Runs, button.IsVisible);
                dialog.CloseCommand = null;
                return (ran, None: (dialog.TryClose(), button.IsVisible));
            });
        });

        Assert.Equal(((true, 1, true), (false, false)), closed);
    }

    [Fact]
    public async Task AButtonGroup_PutsItsButtonsAtTheRight_8Apart_AndAHiddenOneLeavesNoGap()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var cancel = new Button { Classes = { "secondary" }, Content = "Cancel" };
            var retry = new Button { Classes = { "secondary", "large" }, Content = "Retry", IsVisible = false };
            var save = new Button { Classes = { "primary", "large" }, Content = "Save" };
            var group = new ButtonGroup { Children = { cancel, retry, save } };
            return ThemedWindow.Read(group, _ =>
            {
                var hidden = (Right: group.Bounds.Width - save.Bounds.Right, Gap: save.Bounds.Left - cancel.Bounds.Right, Heights: (cancel.Bounds.Height, save.Bounds.Height));
                retry.IsVisible = true;
                group.UpdateLayout();
                return (hidden, Shown: (group.Bounds.Width - save.Bounds.Right, save.Bounds.Left - retry.Bounds.Right, retry.Bounds.Left - cancel.Bounds.Right));
            });
        });

        // each button keeps the size it wrote
        Assert.Equal((0, 8, (32, 38)), look.hidden);
        Assert.Equal((0, 8, 8), look.Shown);
    }

    [Fact]
    public async Task AButtonGroupThatDoesNotFit_Wraps_AndTheMainButtonKeepsTheRightEdgeOfTheLastLine()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var cancel = new Button { Classes = { "secondary", "large" }, Content = "Cancel", Width = 160 };
            var other = new Button { Classes = { "secondary", "large" }, Content = "Play anyway", Width = 160 };
            var main = new Button { Classes = { "primary", "large" }, Content = "Install", Width = 160 };
            var group = new ButtonGroup { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, Children = { cancel, other, main } };
            return ThemedWindow.Read(group, _ => (First: (cancel.Bounds.Top, other.Bounds.Top, other.Bounds.Right), Main: (main.Bounds.Top - other.Bounds.Bottom, main.Bounds.Right)));
        });

        Assert.Equal((0, 0, 360), look.First);
        Assert.Equal((8, 360), look.Main);
    }

    /// <summary>Shows the dialog as the whole content of a themed window of this size and reads it.</summary>
    private static T InWindow<T>(Dialog dialog, double width, double height, Func<Dialog, Window, T> read)
    {
        var window = new Window { Styles = { new BoreaTheme() }, Content = dialog, Width = width, Height = height };
        window.Show();
        try
        {
            window.UpdateLayout();
            return read(dialog, window);
        }
        finally
        {
            window.Close();
        }
    }

    private static Border Card(Dialog dialog) => Part<Border>(dialog, "PART_Card");

    private static T Part<T>(Dialog dialog, string name)
        where T : Control => dialog.GetVisualDescendants().OfType<T>().Single(part => part.Name == name);

    private static void Press(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static void Click(Button button) => ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)).Invoke();

    private sealed class Counter : ICommand
    {
        public int Runs { get; private set; }

        public bool Refuses { get; set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => !Refuses;

        public void Execute(object? parameter) => Runs++;
    }
}
