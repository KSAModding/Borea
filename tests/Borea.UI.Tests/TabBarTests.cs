using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The bar of tabs: a pill that fills its column, with its tabs 16 apart and 16 of room at the sides of their words.
/// A narrow bar first brings its tabs closer, then gives them less room, then cuts the longest words with "…". The
/// chosen tab has its words in the accent, or is a filled pill with the class filled.
/// </summary>
public sealed class TabBarTests
{
    [Theory]
    [InlineData(500, 200, 3, 16, 16)]
    [InlineData(328, 200, 3, 16, 16)]
    [InlineData(327, 200, 3, 16, 15)]
    [InlineData(321, 200, 3, 16, 12)]
    [InlineData(304, 200, 3, 16, 4)]
    [InlineData(303, 200, 3, 15, 4)]
    [InlineData(300, 200, 3, 15, 4)]
    [InlineData(100, 200, 3, 4, 4)]
    [InlineData(60, 50, 1, 5, 4)]
    [InlineData(100, 0, 0, 16, 16)]
    [InlineData(double.PositiveInfinity, 200, 3, 16, 16)]
    public void Fit_NarrowsTheGapFirst_ThenTheRoom_InWholePixels(double width, double words, int count, double room, double gap) =>
        Assert.Equal((room, gap), TabBarPanel.Fit(width, words, count));

    [Theory]
    [InlineData(100, new[] { 30.0, 40.0 }, double.PositiveInfinity)]
    [InlineData(100, new[] { 20.0, 50.0, 60.0 }, 40)]
    [InlineData(100, new[] { 70.0, 80.0 }, 50)]
    [InlineData(100, new[] { 10.0, 10.0, 200.0 }, 80)]
    [InlineData(10, new[] { 30.0, 40.0 }, 5)]
    [InlineData(100, new double[0], double.PositiveInfinity)]
    [InlineData(double.PositiveInfinity, new[] { 300.0, 400.0 }, double.PositiveInfinity)]
    [InlineData(100, new[] { 150.0 }, 100)]
    [InlineData(100, new[] { 50.0, 60.0 }, 50)]
    [InlineData(81, new[] { 40.0, 50.0 }, 41)]
    [InlineData(-10, new[] { 30.0, 40.0 }, 0)]
    public void Cap_KeepsTheShortWordsWhole_AndSharesTheRestAmongTheLongOnes(double width, double[] words, double cap) =>
        Assert.Equal(cap, TabBarPanel.Cap(width, words));

    /// <summary>The bar is a sunken pill, 6 around its tabs.</summary>
    [Fact]
    public async Task TheBar_IsASunkenPill()
    {
        var look = await ShowAsync(600, (bar, _) =>
        {
            var pill = bar.GetVisualDescendants().OfType<Border>().First();
            return (Fill: ReferenceEquals(pill.Background, bar.FindResource("Brush.Sunken")),
                Round: pill.CornerRadius == (CornerRadius)bar.FindResource("Radius.Pill")!, pill.Padding);
        });

        Assert.Equal((true, true, new Thickness(6)), look);
    }

    [Fact]
    public async Task TheBar_FillsItsColumn_WithItsTabs16Apart_AndAHiddenTabTakesNoRoom()
    {
        var (bar, tabs) = await ShowAsync(600, (bar, tabs) =>
            (bar.Bounds, tabs.Where(tab => tab.IsVisible).Select(tab => (tab.Bounds, Words: Words(tab).Bounds.Width)).ToList()));

        Assert.Equal(600, bar.Width);
        Assert.Equal(2, tabs.Count);
        Assert.Equal(TabBarPanel.Gap, tabs[1].Bounds.X - tabs[0].Bounds.Right, 0.5);
        Assert.All(tabs, tab => Assert.Equal(TabBarPanel.Room, (tab.Bounds.Width - tab.Words) / 2, 0.5));
    }

    [Fact]
    public async Task ANarrowBar_KeepsItsTabsInside_CloserAndWithLessRoom()
    {
        var (panel, tabs) = await ShowAsync(200, (bar, tabs) =>
            (Row(bar).Bounds, tabs.Where(tab => tab.IsVisible).Select(tab => (tab.Bounds, Words: Words(tab).Bounds.Width)).ToList()));

        Assert.True(tabs[^1].Bounds.Right <= panel.Width + 0.5, $"The last tab ends at {tabs[^1].Bounds.Right}, past the row of {panel.Width}.");
        Assert.Equal(TabBarPanel.MinGap, tabs[1].Bounds.X - tabs[0].Bounds.Right, 0.5);
        Assert.All(tabs, tab => Assert.InRange((tab.Bounds.Width - tab.Words) / 2, TabBarPanel.MinRoom, TabBarPanel.Room - 1));
    }

    /// <summary>
    /// When even the least room and gap are too wide, the longest words end in "…", cut to one width; the short
    /// words stay whole. A cut text shows its whole words in a tooltip by itself.
    /// </summary>
    [Fact]
    public async Task ABarThatIsTooNarrow_CutsTheLongestWords_ToOneWidth()
    {
        string[] words = ["Mods", "Loaders of all the barrels", "Packs of all the barrels", "Ships"];
        var (panel, tabs) = await ShowAsync(420, (bar, tabs) =>
            (Row(bar).Bounds, tabs.Select(tab => (tab.Bounds, Words: Words(tab).Bounds.Width, Cut: IsCut(tab))).ToList()), words);

        Assert.True(tabs[^1].Bounds.Right <= panel.Width + 0.5, $"The last tab ends at {tabs[^1].Bounds.Right}, past the row of {panel.Width}.");
        Assert.Equal([false, true, true, false], tabs.Select(tab => tab.Cut));
        Assert.Equal(tabs[1].Bounds.Width, tabs[2].Bounds.Width);
        // the words are cut only once the gap and the room are at their least
        Assert.All(tabs.Zip(tabs.Skip(1)), pair => Assert.Equal(TabBarPanel.MinGap, pair.Second.Bounds.X - pair.First.Bounds.Right, 0.5));
        Assert.All(tabs.Where(tab => !tab.Cut), tab => Assert.Equal(TabBarPanel.MinRoom, (tab.Bounds.Width - tab.Words) / 2, 0.5));
    }

    /// <summary>A tab that was cut is whole again in a wider bar, without the "…".</summary>
    [Fact]
    public async Task ACutTab_InAWiderBar_IsWholeAgain()
    {
        string[] words = ["Mods", "Loaders of all the barrels"];
        var (before, after) = await ShowAsync(150, (bar, tabs) =>
        {
            var cut = IsCut(tabs[1]);
            ((Control)bar.Parent!).Width = 800;
            TopLevel.GetTopLevel(bar)!.UpdateLayout();
            return (cut, IsCut(tabs[1]));
        }, words);

        Assert.True(before);
        Assert.False(after);
    }

    /// <summary>
    /// A tab is grey words on nothing. The chosen one has its words in the accent, or with filled is a pill in the
    /// accent. One that is off, as while its page loads, keeps its look and fades.
    /// </summary>
    [Theory]
    [InlineData("tab", "Brush.TextSecondary", null)]
    [InlineData("tab active", "Brush.Accent", null)]
    [InlineData("tab filled", "Brush.TextSecondary", null)]
    [InlineData("tab filled active", "Brush.OnAccent", "Brush.Accent")]
    public async Task ATab_IsGreyWords_AndTheChosenOneIsInTheAccentOrFilled_OnAndOff(string classes, string words, string? fill)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            Button Tab(bool on)
            {
                var tab = new Button { Content = "Mods", IsEnabled = on };
                tab.Classes.AddRange(classes.Split(' '));
                return tab;
            }

            var on = Tab(true);
            var off = Tab(false);
            return ThemedWindow.Read(new TabBar { Items = { on, off } }, bar =>
            {
                (bool Words, Color Fill, double Opacity) Read(Button tab) =>
                    (ReferenceEquals(Presenter(tab).Foreground, bar.FindResource(words)), ((ISolidColorBrush)Presenter(tab).Background!).Color, Presenter(tab).Opacity);
                return (On: Read(on), Off: Read(off), Fill: fill is null ? Colors.Transparent : ((ISolidColorBrush)bar.FindResource(fill)!).Color,
                    Faded: (double)bar.FindResource("Opacity.Off")!, on.FontSize, on.FontWeight, Round: on.CornerRadius == (CornerRadius)bar.FindResource("Radius.Pill")!);
            });
        });

        Assert.Equal((true, look.Fill, 1), look.On);
        Assert.Equal((true, look.Fill, look.Faded), look.Off);
        Assert.Equal((14, FontWeight.SemiBold, true), (look.FontSize, look.FontWeight, look.Round));
    }

    /// <summary>
    /// Under the pointer only a tab's words change, to the text color, and no box shows around them. The chosen one
    /// stays as it is. A press looks the same, from the keyboard too, where the pointer is elsewhere.
    /// </summary>
    [Theory]
    [InlineData("tab", "Brush.Text", null)]
    [InlineData("tab active", "Brush.Accent", null)]
    [InlineData("tab filled", "Brush.Text", null)]
    [InlineData("tab filled active", "Brush.OnAccent", "Brush.Accent")]
    public async Task UnderThePointerOrPressed_OnlyTheWordsOfATabChange_AndTheChosenOneKeepsItsLook(string classes, string words, string? fill)
    {
        foreach (var way in new[] { "pointer", "mouse press", "key press" })
        {
            var look = await HeadlessApp.RunAsync(() =>
            {
                var tab = new Button { Content = "Mods" };
                tab.Classes.AddRange(classes.Split(' '));
                return ThemedWindow.Read(new TabBar { Items = { tab } }, bar =>
                {
                    Presenter(tab).Transitions = null; // the color the state ends in, not the fade to it
                    var window = (Window)TopLevel.GetTopLevel(tab)!;
                    if (way == "key press")
                    {
                        tab.Focus();
                        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                    }
                    else
                    {
                        window.CaptureRenderedFrame(); // the pointer finds what a frame has drawn
                        var middle = tab.TranslatePoint(new Point(tab.Bounds.Width / 2, tab.Bounds.Height / 2), window)!.Value;
                        window.MouseMove(middle);
                        if (way == "mouse press")
                            window.MouseDown(middle, MouseButton.Left);
                    }

                    return (tab.IsPointerOver, tab.IsPressed, Words: ReferenceEquals(Presenter(tab).Foreground, bar.FindResource(words)),
                        Fill: ((ISolidColorBrush)Presenter(tab).Background!).Color, Expected: fill is null ? Colors.Transparent : ((ISolidColorBrush)bar.FindResource(fill)!).Color);
                });
            });

            Assert.Equal((way != "key press", way != "pointer"), (look.IsPointerOver, look.IsPressed));
            Assert.True(look.Words);
            Assert.Equal(look.Expected, look.Fill);
        }
    }

    /// <summary>The fill, the words and the fading of a tab that goes off change over a moment, not at once.</summary>
    [Fact]
    public async Task ATab_FadesItsFillItsWordsAndItsOffState()
    {
        var faded = await HeadlessApp.RunAsync(() =>
        {
            var tab = new Button { Classes = { "tab" }, Content = "Mods" };
            return ThemedWindow.Read(new TabBar { Items = { tab } }, _ =>
                Presenter(tab).Transitions!.OfType<TransitionBase>().Select(fade => fade.Property!.Name).ToArray());
        });

        Assert.Equal(["Background", "Foreground", "Opacity"], faded);
    }

    /// <summary>
    /// The keys work as in a row of buttons: Tab stops on every tab that shows and Enter runs it. The arrow keys move
    /// the focus nowhere, which holds as long as the bar's panel is not one that moves the focus itself.
    /// </summary>
    [Fact]
    public async Task Tab_StopsOnEveryTab_EnterRunsIt_AndTheArrowKeysMoveNothing()
    {
        var (stops, afterArrows, ran) = await ShowAsync(600, (bar, tabs) =>
        {
            var window = (Window)TopLevel.GetTopLevel(bar)!;
            var ran = new List<string>();
            foreach (var tab in tabs)
                tab.Command = new Run(() => ran.Add((string)tab.Content!));

            string Focused() => (window.FocusManager?.GetFocusedElement() as Button)?.Content as string ?? "";
            void Press(PhysicalKey key)
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }

            var stops = new List<string>();
            var afterArrows = new List<string>();
            for (var step = 0; step < 2; step++)
            {
                Press(PhysicalKey.Tab);
                stops.Add(Focused());
                Press(PhysicalKey.ArrowRight);
                Press(PhysicalKey.ArrowLeft);
                afterArrows.Add(Focused());
            }

            Press(PhysicalKey.Enter);
            return (stops, afterArrows, ran);
        });

        Assert.Equal(["Description", "Versions"], stops);
        Assert.Equal(["Description", "Versions"], afterArrows);
        Assert.Equal(["Versions"], ran);
    }

    /// <summary>
    /// A bar in a column <paramref name="width"/> wide, of three tabs with the first one chosen and the second one
    /// hidden, or of a tab for each of <paramref name="words"/> with the first one chosen.
    /// </summary>
    private static Task<T> ShowAsync<T>(double width, Func<TabBar, Button[], T> read, string[]? words = null) =>
        HeadlessApp.RunAsync(() =>
        {
            Button Tab(string words, bool chosen = false, bool visible = true)
            {
                var tab = new Button { Classes = { "tab" }, Content = words, IsVisible = visible };
                tab.Classes.Set("active", chosen);
                return tab;
            }

            Button[] tabs = words is null
                ? [Tab("Description", chosen: true), Tab("Dependencies", visible: false), Tab("Versions")]
                : words.Select((word, index) => Tab(word, chosen: index == 0)).ToArray();
            var bar = new TabBar();
            foreach (var tab in tabs)
                bar.Items.Add(tab);

            var window = new Window { Styles = { new BoreaTheme() }, Width = 1000, Height = 200, Content = new StackPanel { Width = width, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, Children = { bar } } };
            window.Show();
            try
            {
                window.UpdateLayout();
                return read(bar, tabs);
            }
            finally
            {
                window.Close();
            }
        });

    private static TabBarPanel Row(TabBar bar) => bar.GetVisualDescendants().OfType<TabBarPanel>().Single();

    private static TextBlock Words(Button tab) => tab.GetVisualDescendants().OfType<TextBlock>().First();

    private static bool IsCut(Button tab) => Words(tab).TextLayout.TextLines.Any(line => line.HasCollapsed);

    private static ContentPresenter Presenter(Button tab) => tab.GetVisualDescendants().OfType<ContentPresenter>().First();

    private sealed class Run(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => run();
    }
}
