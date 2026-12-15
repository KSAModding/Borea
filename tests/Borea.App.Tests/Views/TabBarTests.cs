using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Borea.App.Views;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.Tests.Views;

/// <summary>
/// The bar of tabs: a pill that fills its column, with its tabs 16 apart and 16 of room at the sides of their words.
/// A narrow bar first brings its tabs closer, then gives them less room, then cuts the longest words with "…". The chosen tab is purple words, or filled in
/// a bar with the class filled.
/// </summary>
[Collection(HeadlessCollection.Name)]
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
    public void Fit_NarrowsTheGapFirst_ThenTheRoom_InWholePixels(double width, double words, int count, double room, double gap) =>
        Assert.Equal((room, gap), TabBarPanel.Fit(width, words, count));

    [Fact]
    public async Task Bar_FillsItsColumn_WithItsTabs16Apart_AndAHiddenTabTakesNoRoom()
    {
        var (bar, tabs) = await RenderAsync(600, filled: false, async (bar, tabs) =>
        {
            await HeadlessApp.FramesAsync(1);
            return (bar.Bounds, tabs.Where(tab => tab.IsVisible).Select(tab => (tab.Bounds, Words: Words(tab).Bounds.Width)).ToList());
        });

        Assert.Equal(600, bar.Width);
        Assert.Equal(2, tabs.Count);
        Assert.Equal(TabBarPanel.Gap, tabs[1].Bounds.X - tabs[0].Bounds.Right, 0.5);
        Assert.All(tabs, tab => Assert.Equal(TabBarPanel.Room, (tab.Bounds.Width - tab.Words) / 2, 0.5));
    }

    [Fact]
    public async Task NarrowBar_KeepsItsTabsInside_WithLessRoom()
    {
        var (panel, tabs) = await RenderAsync(200, filled: false, async (bar, tabs) =>
        {
            await HeadlessApp.FramesAsync(1);
            var row = bar.GetVisualDescendants().OfType<TabBarPanel>().Single();
            return (row.Bounds, tabs.Where(tab => tab.IsVisible).Select(tab => (tab.Bounds, Words: Words(tab).Bounds.Width)).ToList());
        });

        Assert.True(tabs[^1].Bounds.Right <= panel.Width + 0.5, $"The last tab ends at {tabs[^1].Bounds.Right}, past the row of {panel.Width}.");
        Assert.Equal(TabBarPanel.MinGap, tabs[1].Bounds.X - tabs[0].Bounds.Right, 0.5);
        Assert.All(tabs, tab => Assert.InRange((tab.Bounds.Width - tab.Words) / 2, TabBarPanel.MinRoom, TabBarPanel.Room - 1));
    }

    /// <summary>
    /// When even the least room and gap are too wide, the longest words end in "…", cut to one width, and show in
    /// full in the tooltip of their tab; the short words stay whole, with no tooltip.
    /// </summary>
    [Fact]
    public async Task TooNarrowBar_CutsTheLongestWords_ToOneWidth_AndShowsThemInTheirTooltips()
    {
        string[] words = ["Mods", "Loaders of all the barrels of fun", "Packs of all the barrels of fun", "Ships"];
        var (panel, tabs) = await RenderAsync(320, filled: false, async (bar, tabs) =>
        {
            await HeadlessApp.FramesAsync(1);
            var row = bar.GetVisualDescendants().OfType<TabBarPanel>().Single();
            return (row.Bounds, tabs.Select(tab => (
                tab.Bounds,
                Words: Words(tab).Bounds.Width,
                Cut: Words(tab).TextLayout.TextLines.Any(line => line.HasCollapsed),
                Tip: ToolTip.GetTip(tab) as string)).ToList());
        }, words);

        Assert.True(tabs[^1].Bounds.Right <= panel.Width + 0.5, $"The last tab ends at {tabs[^1].Bounds.Right}, past the row of {panel.Width}.");
        Assert.Equal([false, true, true, false], tabs.Select(tab => tab.Cut));
        Assert.Equal([null, words[1], words[2], null], tabs.Select(tab => tab.Tip));
        Assert.Equal(tabs[1].Bounds.Width, tabs[2].Bounds.Width);
        // the words are cut only once the gap and the room are at their least
        Assert.All(tabs.Zip(tabs.Skip(1)), pair => Assert.Equal(TabBarPanel.MinGap, pair.Second.Bounds.X - pair.First.Bounds.Right, 0.5));
        Assert.All(tabs.Where(tab => !tab.Cut), tab => Assert.Equal(TabBarPanel.MinRoom, (tab.Bounds.Width - tab.Words) / 2, 0.5));
    }

    /// <summary>A tab that was cut is whole again in a wider bar, without the "…" and without the tooltip.</summary>
    [Fact]
    public async Task CutTab_InAWiderBar_IsWholeAgain_WithoutItsTooltip()
    {
        string[] words = ["Mods", "Loaders of all the barrels of fun"];
        var (before, after) = await RenderAsync(150, filled: false, async (bar, tabs) =>
        {
            await HeadlessApp.FramesAsync(1);
            (bool, string?) Read() => (Words(tabs[1]).TextLayout.TextLines.Any(line => line.HasCollapsed), ToolTip.GetTip(tabs[1]) as string);
            var cut = Read();
            ((Window)TopLevel.GetTopLevel(bar)!).Width = 800;
            await HeadlessApp.FramesAsync(1);
            return (cut, Read());
        }, words);

        Assert.Equal((true, words[1]), before);
        Assert.Equal((false, (string?)null), after);
    }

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

    /// <summary>The chosen tab is purple words, or filled in a filled bar. One that is off, as while its page loads, keeps that look at 40%.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public async Task ChosenTab_IsPurpleWords_OrFilledInAFilledBar_AndKeepsItWhileOff(bool filled, bool enabled)
    {
        var (background, foreground, opacity, accent, header) = await RenderAsync(600, filled, async (bar, tabs) =>
        {
            var chosen = tabs[0];
            chosen.IsEnabled = enabled;
            // the fade of the theme
            await HeadlessApp.FramesAsync();
            var presenter = chosen.GetVisualDescendants().OfType<ContentPresenter>().First();
            return (ColorOf(presenter.Background), ColorOf(presenter.Foreground), presenter.Opacity, ColorOf(chosen, "Brush.Accent"), ColorOf(chosen, "Brush.SurfaceHeader"));
        });

        Assert.Equal(filled ? accent : Colors.Transparent, background);
        Assert.Equal(filled ? header : accent, foreground);
        Assert.Equal(enabled ? 1 : 0.4, opacity);
    }

    /// <summary>Under the pointer the purple chosen tab gets the grey of a tab under the pointer and keeps its purple words; the filled one stays as it is.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChosenTab_UnderThePointer_KeepsItsLook(bool filled)
    {
        var (background, foreground, accent, surface, header) = await RenderAsync(600, filled, async (bar, tabs) =>
        {
            var chosen = tabs[0];
            var window = TopLevel.GetTopLevel(chosen)!;
            window.MouseMove(chosen.TranslatePoint(new Point(chosen.Bounds.Width / 2, chosen.Bounds.Height / 2), window)!.Value);
            await HeadlessApp.FramesAsync();
            var presenter = chosen.GetVisualDescendants().OfType<ContentPresenter>().First();
            return (ColorOf(presenter.Background), ColorOf(presenter.Foreground), ColorOf(chosen, "Brush.Accent"), ColorOf(chosen, "Brush.Surface"), ColorOf(chosen, "Brush.SurfaceHeader"));
        });

        Assert.Equal(filled ? accent : surface, background);
        Assert.Equal(filled ? header : accent, foreground);
    }

    /// <summary>The keys work as they did on the hand-built bars: Tab stops on every tab that shows, Enter runs it, and the arrow keys move the focus nowhere.</summary>
    [Fact]
    public async Task Tab_StopsOnEveryTab_EnterRunsIt_AndTheArrowKeysMoveNothing()
    {
        var (stops, afterArrows, ran) = await RenderAsync(600, filled: false, async (bar, tabs) =>
        {
            var window = (Window)TopLevel.GetTopLevel(bar)!;
            var ran = new List<string>();
            foreach (var tab in tabs)
                tab.Command = new RelayCommand(() => ran.Add((string)tab.Content!));
            await HeadlessApp.FramesAsync(1);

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
    private static Task<T> RenderAsync<T>(double width, bool filled, Func<TabBar, Button[], Task<T>> read, string[]? words = null) =>
        HeadlessApp.RunAsync(async () =>
        {
            Button Tab(string words, bool chosen = false, bool visible = true)
            {
                var tab = new Button { Content = words, IsVisible = visible };
                tab.Classes.Add("tab");
                tab.Classes.Set("active", chosen);
                return tab;
            }

            Button[] tabs = words is null
                ? [Tab("Description", chosen: true), Tab("Dependencies", visible: false), Tab("Versions")]
                : words.Select((word, index) => Tab(word, chosen: index == 0)).ToArray();
            var bar = new TabBar();
            foreach (var tab in tabs)
                bar.Items.Add(tab);
            if (filled)
                bar.Classes.Add("filled");

            var window = new Window { Width = width, Height = 200, Content = new StackPanel { Children = { bar } } };
            window.Show();
            try
            {
                return await read(bar, tabs);
            }
            finally
            {
                window.Close();
            }
        });

    private static Color? ColorOf(IBrush? brush) => (brush as ISolidColorBrush)?.Color;

    private static Color? ColorOf(Control control, string key) => ColorOf(control.FindResource(key) as IBrush);

    private static TextBlock Words(Button tab) => tab.GetVisualDescendants().OfType<TextBlock>().First();
}
