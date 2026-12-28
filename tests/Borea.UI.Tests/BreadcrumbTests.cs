using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The breadcrumb: the row at the top of a page with an arrow back, the crumbs and what the page adds at its end.
/// The first crumb has the icon of its section, the others follow a "/", and a crumb with a command is a link.
/// </summary>
public sealed class BreadcrumbTests
{
    /// <summary>The row is 24 high, its pieces are 4 apart, and a crumb that is hidden takes no room and leaves no "/".</summary>
    [Fact]
    public async Task TheRow_Is24High_WithItsPieces4Apart_AndAHiddenCrumbTakesNoRoom()
    {
        var look = await ShowAsync((row, crumbs) =>
        {
            var back = Part<Button>(row, "PART_BackButton");
            var shown = crumbs.Where(crumb => crumb.IsVisible).ToList();
            return (row.Bounds.Height, FromBack: Left(shown[0], row) - Right(back, row), Between: Left(shown[1], row) - Right(shown[0], row),
                Inside: Left(Part<Button>(shown[0], "PART_Link"), row) - Right(Part<Icon>(shown[0], "PART_Icon"), row),
                Separators: row.GetVisualDescendants().OfType<TextBlock>().Count(text => text.IsEffectivelyVisible && text.Text == "/"));
        });

        Assert.Equal((24, 4, 4, 4, 1), look);
    }

    /// <summary>The first crumb shows the icon of its section and no "/"; a crumb without an icon follows a "/".</summary>
    [Fact]
    public async Task ACrumb_ShowsItsIcon_OrFollowsASlash()
    {
        var look = await ShowAsync((_, crumbs) => crumbs.Where(crumb => crumb.IsVisible).Select(crumb =>
            (Icon: Part<Icon>(crumb, "PART_Icon").IsVisible ? Part<Icon>(crumb, "PART_Icon").Kind : null, Slash: Part<TextBlock>(crumb, "PART_Separator").IsVisible)).ToList());

        Assert.Equal([(IconKind.Compass, false), (null, true)], look);
    }

    /// <summary>A crumb with a command is a link that runs it; one without is plain words. Both are in the grey of the row.</summary>
    [Fact]
    public async Task ACrumbWithACommand_IsALink_AndOneWithoutIsWords()
    {
        var look = await ShowAsync((row, crumbs) =>
        {
            var link = crumbs[0];
            var place = crumbs[^1];
            var ran = new List<string>();
            link.Command = new Run(() => ran.Add("Discover"));
            var button = Part<Button>(link, "PART_Link");
            Click(button);
            var grey = row.FindResource("Brush.TextSecondary");
            return (Ran: ran.ToArray(), LinkIsButton: button.IsVisible && !Part<TextBlock>(link, "PART_Text").IsVisible,
                PlaceIsWords: Part<TextBlock>(place, "PART_Text").IsVisible && !Part<Button>(place, "PART_Link").IsVisible,
                Words: (Part<TextBlock>(link, "PART_LinkText").Text, Part<TextBlock>(place, "PART_Text").Text),
                Grey: ReferenceEquals(Part<TextBlock>(place, "PART_Text").Foreground, grey));
        });

        Assert.Equal(["Discover"], look.Ran);
        Assert.True(look.LinkIsButton);
        Assert.True(look.PlaceIsWords);
        Assert.Equal(("Discover", "Mod"), look.Words);
        Assert.True(look.Grey);
    }

    /// <summary>Under the pointer the words of a link and the arrow back turn to the accent; at rest both are grey.</summary>
    [Fact]
    public async Task UnderThePointer_ALinkAndTheArrowBack_TurnToTheAccent()
    {
        var look = await ShowAsync((row, crumbs) =>
        {
            var back = Part<Button>(row, "PART_BackButton");
            var arrow = Part<Icon>(row, "PART_BackIcon");
            var link = Part<Button>(crumbs[0], "PART_Link");
            var words = Part<TextBlock>(crumbs[0], "PART_LinkText");
            // the color the pointer ends in, not the way to it
            arrow.Transitions = null;
            words.Transitions = null;
            var grey = row.FindResource("Brush.TextSecondary");
            var accent = row.FindResource("Brush.Accent");
            var rest = (ReferenceEquals(arrow.Foreground, grey), ReferenceEquals(words.Foreground, grey));
            ((IPseudoClasses)back.Classes).Set(":pointerover", true);
            ((IPseudoClasses)link.Classes).Set(":pointerover", true);
            return (AtRest: rest, Over: (ReferenceEquals(arrow.Foreground, accent), ReferenceEquals(words.Foreground, accent)));
        });

        Assert.Equal((true, true), look.AtRest);
        Assert.Equal((true, true), look.Over);
    }

    /// <summary>
    /// The arrow back shows on a page under another: when it has a command, and the page has not hidden it. It
    /// carries the words the page gives it as its tooltip and its name, and a click runs the command.
    /// </summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task TheArrowBack_ShowsWithACommand_UnlessThePageHidesIt(bool command, bool visible, bool shown)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var runs = 0;
            var row = new Breadcrumb { BackText = "Back", IsBackButtonVisible = visible, Items = { new Crumb { Icon = IconKind.Compass, Text = "Discover" } } };
            if (command)
                row.BackCommand = new Run(() => runs++);
            return ThemedWindow.Read(row, _ =>
            {
                var back = Part<Button>(row, "PART_BackButton");
                if (back.IsVisible)
                    Click(back);
                return (back.IsVisible, Tip: ToolTip.GetTip(back) as string, Name: AutomationProperties.GetName(back), Runs: runs,
                    First: Left(row.GetVisualDescendants().OfType<Crumb>().First(), row));
            });
        });

        Assert.Equal(shown, look.IsVisible);
        Assert.Equal(("Back", "Back"), (look.Tip, look.Name));
        Assert.Equal(shown ? 1 : 0, look.Runs);
        // without the arrow the first crumb starts the row
        Assert.Equal(shown ? 28 : 0, look.First);
    }

    /// <summary>A page that is under another only some of the time shows and hides the arrow while the row is on screen.</summary>
    [Fact]
    public async Task TheArrowBack_ComesAndGoes_WhileTheRowShows()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var row = new Breadcrumb { BackCommand = new Run(() => { }), IsBackButtonVisible = false, Items = { new Crumb { Icon = IconKind.Compass, Text = "Steward" } } };
            return ThemedWindow.Read(row, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(row)!;
                var back = Part<Button>(row, "PART_BackButton");
                var crumb = row.GetVisualDescendants().OfType<Crumb>().First();
                var states = new List<(bool, double)>();
                foreach (var open in new[] { true, false })
                {
                    row.IsBackButtonVisible = open;
                    window.UpdateLayout();
                    states.Add((back.IsVisible, Left(crumb, row)));
                }

                return states;
            });
        });

        Assert.Equal([(true, 28), (false, 0)], look);
    }

    /// <summary>
    /// Tab stops on the arrow back, on every link, on a button a page writes among the crumbs, and then on what the
    /// page adds at the end. The arrow keys move the focus nowhere.
    /// </summary>
    [Fact]
    public async Task Tab_StopsOnEveryLinkAndButtonInTheRowsOrder_AndTheArrowKeysMoveNothing()
    {
        var (stops, afterArrows) = await HeadlessApp.RunAsync(() =>
        {
            var row = new Breadcrumb
            {
                BackCommand = new Run(() => { }),
                BackText = "Back",
                Actions = new Button { Name = "End", Content = "End" },
                Items =
                {
                    new Crumb { Icon = IconKind.Compass, Text = "Discover", Command = new Run(() => { }) },
                    new Button { Name = "Refresh", Content = "Refresh" },
                    new Crumb { Text = "Mods", Command = new Run(() => { }) },
                    new Crumb { Text = "Mod" },
                },
            };
            return ThemedWindow.Read(row, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(row)!;
                string Focused() => window.FocusManager?.GetFocusedElement() switch
                {
                    Button { Name: "PART_BackButton" } => "Back",
                    Button { Name: "PART_Link" } link => link.FindAncestorOfType<Crumb>()!.Text!,
                    Button button => button.Name ?? "",
                    _ => "",
                };
                void Press(PhysicalKey key)
                {
                    window.KeyPressQwerty(key, RawInputModifiers.None);
                    window.KeyReleaseQwerty(key, RawInputModifiers.None);
                }

                var stops = new List<string>();
                var afterArrows = new List<string>();
                for (var step = 0; step < 5; step++)
                {
                    Press(PhysicalKey.Tab);
                    stops.Add(Focused());
                    Press(PhysicalKey.ArrowRight);
                    afterArrows.Add(Focused());
                    Press(PhysicalKey.ArrowLeft);
                    afterArrows.Add(Focused());
                }

                return (stops, afterArrows);
            });
        });

        Assert.Equal(["Back", "Discover", "Refresh", "Mods", "End"], stops);
        Assert.Equal(["Back", "Back", "Discover", "Discover", "Refresh", "Refresh", "Mods", "Mods", "End", "End"], afterArrows);
    }

    /// <summary>
    /// What the page adds takes the rest of the row, so a button can sit at its far end. It is the breadcrumb's own
    /// child, so it reads the page's data.
    /// </summary>
    [Fact]
    public async Task Actions_TakeTheRestOfTheRow_AndReadThePagesData()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var action = new Button { Classes = { "tertiary" }, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
            action.Bind(ContentControl.ContentProperty, new Avalonia.Data.Binding());
            var row = new Breadcrumb { DataContext = "Refresh", Actions = action, Items = { new Crumb { Icon = IconKind.Compass, Text = "Discover" } } };
            var owned = ReferenceEquals(action.GetLogicalParent(), row);
            var readBeforeShown = action.Content as string;
            return ThemedWindow.Read(row, _ => (Owned: owned, Before: readBeforeShown, Right: Right(action, row), row.Bounds.Width));
        });

        Assert.True(look.Owned);
        Assert.Equal("Refresh", look.Before);
        Assert.Equal(look.Width, look.Right);
    }

    /// <summary>A quiet button is higher than the row. It shows whole, and a click at its very top or bottom reaches it.</summary>
    [Fact]
    public async Task AButtonInActions_IsNotCutToTheHeightOfTheRow()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var clicks = 0;
            var action = new Button { Classes = { "tertiary" }, Content = "Refresh", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
            action.Click += (_, _) => clicks++;
            var row = new Breadcrumb { Margin = new Thickness(20), Actions = action, Items = { new Crumb { Icon = IconKind.Compass, Text = "Discover" } } };
            return ThemedWindow.Read(row, _ =>
            {
                Click(action, at: 1);
                Click(action, at: action.Bounds.Height - 1);
                return (Row: row.Bounds.Height, Button: action.Bounds.Height, Clicks: clicks);
            });
        });

        Assert.Equal((24, 32, 2), look);
    }

    /// <summary>A split button takes the height it is given, so the place for it is as high as a button and not as the row.</summary>
    [Fact]
    public async Task ASplitButtonInActions_KeepsItsHeight()
    {
        var heights = await HeadlessApp.RunAsync(() =>
        {
            var action = new SplitButton { Content = "Launch", Flyout = new MenuFlyout(), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
            var row = new Breadcrumb { Margin = new Thickness(20), Actions = action, Items = { new Crumb { Icon = IconKind.House, Text = "Home" } } };
            return ThemedWindow.Read(row, _ => (Row: row.Bounds.Height, Button: action.Bounds.Height));
        });

        Assert.Equal((24, 32), heights);
    }

    /// <summary>A name longer than the row is cut at the row's end, so it does not run over what stands beside the row.</summary>
    [Fact]
    public async Task ALongCrumb_IsCutAtTheEndOfTheRow()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var crumb = new Crumb { Icon = IconKind.Compass, Text = "An instance with a name that is much longer than the row" };
            var row = new Breadcrumb { Width = 160, Items = { crumb } };
            return ThemedWindow.Read(row, _ => crumb.GetVisualAncestors().TakeWhile(visual => visual != row).Where(visual => visual.ClipToBounds).Min(visual => Right(visual, row)));
        });

        Assert.Equal(160, look);
    }

    /// <summary>
    /// A row with an arrow back and three crumbs, the second one hidden: Discover with its icon and a command, a
    /// hidden one, and the place the page shows.
    /// </summary>
    private static Task<T> ShowAsync<T>(Func<Breadcrumb, Crumb[], T> read) =>
        HeadlessApp.RunAsync(() =>
        {
            Crumb[] crumbs =
            [
                new Crumb { Icon = IconKind.Compass, Text = "Discover", Command = new Run(() => { }) },
                new Crumb { Text = "Hidden", IsVisible = false },
                new Crumb { Text = "Mod" },
            ];
            var row = new Breadcrumb { BackCommand = new Run(() => { }), BackText = "Back" };
            foreach (var crumb in crumbs)
                row.Items.Add(crumb);
            return ThemedWindow.Read(row, _ => read(row, crumbs));
        });

    private static void Click(Button button, double? at = null)
    {
        var window = (Window)TopLevel.GetTopLevel(button)!;
        window.UpdateLayout();
        var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, at ?? button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static T Part<T>(Visual owner, string name) where T : Control =>
        owner.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

    private static double Left(Visual part, Visual row) => part.TranslatePoint(default, row)!.Value.X;

    private static double Right(Visual part, Visual row) => Left(part, row) + part.Bounds.Width;

    private sealed class Run(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => run();
    }
}
