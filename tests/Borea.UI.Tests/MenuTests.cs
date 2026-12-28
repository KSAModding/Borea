using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The menu: Fluent's menu in Borea's look. An item is 36 high with its words 12 from the sides and its highlight 4 in
/// from the panel; a destroying item is red; an item with a tooltip shows a "?" at its right edge. The rows of a
/// select's list are 32 high with the same highlight.
/// </summary>
public sealed class MenuTests
{
    [Fact]
    public async Task AnItemIs36High_4InFromThePanel_WithItsWords12FromItsSide()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var item = new MenuItem { Header = "Open folder" };
            var small = new MenuItem { Header = "Name", Classes = { "small" } };
            var keyed = new MenuItem { Header = "Rename", InputGesture = new KeyGesture(Key.F2) };
            return ThemedWindow.Read(Panel(item, small, keyed), panel =>
            {
                var words = Words(item);
                return (item.Bounds.Height, Small: small.Bounds.Height, Inset: item.TranslatePoint(default, panel)!.Value.X - Inside(panel).Left,
                    Words: words.TranslatePoint(default, item)!.Value.X, item.CornerRadius, Corner: item.FindResource("Radius.Small"),
                    Shortcut: (Shortcut(item).IsVisible, Shortcut(keyed).IsVisible));
            });
        });

        Assert.Equal(36, look.Height);
        Assert.Equal(32, look.Small);
        Assert.Equal(4, look.Inset);
        Assert.Equal(12, look.Words);
        Assert.Equal(look.Corner, look.CornerRadius);
        // no room for a shortcut the item does not have
        Assert.Equal((false, true), look.Shortcut);
    }

    /// <summary>The red item keeps its red while it is chosen, and off it keeps it faded, as every item keeps its color.</summary>
    [Fact]
    public async Task ADangerItem_IsRed_AndOffEveryItemKeepsItsColorFaded()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var plain = new MenuItem { Header = "Rename" };
            var danger = new MenuItem { Header = "Delete", Classes = { "danger" } };
            return ThemedWindow.Read(Panel(plain, danger), panel =>
            {
                var red = (ISolidColorBrush)danger.FindResource("Brush.Danger")!;
                var text = ((ISolidColorBrush)Header(plain).Foreground!).Color;
                var off = (double)panel.FindResource("Opacity.Off")!;
                var rest = ReferenceEquals(Header(danger).Foreground, red);
                danger.IsSelected = true;
                var chosen = ReferenceEquals(Header(danger).Foreground, red);
                danger.IsSelected = false;
                plain.IsEnabled = danger.IsEnabled = false;
                panel.UpdateLayout();
                var plainOff = (ISolidColorBrush)Header(plain).Foreground!;
                var dangerOff = (ISolidColorBrush)Header(danger).Foreground!;
                return (AtRest: rest, Chosen: chosen, PlainOff: plainOff.Color == text && plainOff.Opacity == off, DangerOff: dangerOff.Color == red.Color && dangerOff.Opacity == off);
            });
        });

        Assert.Equal((true, true, true, true), look);
    }

    /// <summary>The chosen one of several has a fill in place of a dot, so no item keeps room for one. Off, the fill stays.</summary>
    [Fact]
    public async Task TheChosenRadioItem_HasAFill_AndNoDot()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var chosen = new MenuItem { Header = "Popularity", ToggleType = MenuItemToggleType.Radio, IsChecked = true };
            var other = new MenuItem { Header = "Name", ToggleType = MenuItemToggleType.Radio };
            return ThemedWindow.Read(Panel(chosen, other), panel =>
            {
                var fill = panel.FindResource("Brush.AccentSoft");
                bool Filled(MenuItem item) => ReferenceEquals(item.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "PART_LayoutRoot").Background, fill);
                double Left(MenuItem item) => Words(item).TranslatePoint(default, item)!.Value.X;
                var on = (Filled(chosen), Filled(other), Left(chosen), Left(other));
                chosen.IsEnabled = false;
                return (on, FilledOff: Filled(chosen));
            });
        });

        Assert.Equal((true, false, 12d, 12d), look.on);
        Assert.True(look.FilledOff);
    }

    /// <summary>An explanation is the item's tooltip. A "?" at the right edge says there is one, also while the item is off.</summary>
    [Fact]
    public async Task AnItemWithATooltip_ShowsAQuestionMarkAtItsRightEdge()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var plain = new MenuItem { Header = "Import a mod list" };
            var explained = new MenuItem { Header = "Import", [ToolTip.TipProperty] = "Copies the mods of the game profile." };
            var off = new MenuItem { Header = "Keep this game build for the instance", IsEnabled = false, [ToolTip.TipProperty] = "The game runs through a wrapper." };
            return ThemedWindow.Read(Panel(plain, explained, off), panel =>
            {
                Icon Mark(MenuItem item) => item.GetVisualDescendants().OfType<Icon>().Single();
                double Right(MenuItem item) => item.Bounds.Width - Mark(item).TranslatePoint(new Point(Mark(item).Bounds.Width, 0), item)!.Value.X;
                return (Plain: Mark(plain).IsVisible, Explained: Mark(explained).IsVisible && Mark(explained).Kind == IconKind.Question,
                    Right: (Right(explained), Right(off)), ShownOff: ToolTip.GetShowOnDisabled(off),
                    MarkStays: Mark(off).IsVisible && Header(off).Opacity == 1 && Mark(off).Opacity == 1,
                    WordsFade: ((ISolidColorBrush)Header(off).Foreground!).Opacity < 1);
            });
        });

        Assert.False(look.Plain);
        Assert.True(look.Explained);
        Assert.Equal((12d, 12d), look.Right);
        Assert.True(look.ShownOff);
        Assert.True(look.MarkStays);
        Assert.True(look.WordsFade);
    }

    [Fact]
    public async Task TheLineBetweenGroups_StartsAndEndsWhereTheWordsDo_With4AboveAndBelow()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var item = new MenuItem { Header = "Rename" };
            var line = new Separator();
            return ThemedWindow.Read(Panel(item, line, new MenuItem { Header = "Delete", Classes = { "danger" } }), panel =>
                (Left: line.TranslatePoint(default, panel)!.Value.X - Words(item).TranslatePoint(default, panel)!.Value.X,
                    Right: item.Bounds.Right - 12 - line.Bounds.Right,
                    line.Margin.Top, line.Margin.Bottom,
                    Divider: ReferenceEquals(line.Background, panel.FindResource("Brush.Divider"))));
        });

        Assert.Equal((0d, 0d, 4d, 4d, true), look);
    }

    [Fact]
    public async Task TheLineInASubmenu_HasTheSameSpace()
    {
        var margin = await HeadlessApp.RunAsync(() =>
        {
            var line = new Separator();
            var report = new MenuItem { Header = "Report", ItemsSource = new Control[] { new MenuItem { Header = "Mod" }, line, new MenuItem { Header = "Listing" } } };
            return ThemedWindow.Read(Panel(report), panel =>
            {
                report.IsSubMenuOpen = true;
                panel.UpdateLayout();
                return line.Margin;
            });
        });

        Assert.Equal(new Thickness(16, 4), margin);
    }

    /// <summary>
    /// A select's list has rows of 32 with the menu's highlight. A list wider than its box opens from the box's left
    /// edge, so its words stand under the words of the box.
    /// </summary>
    [Fact]
    public async Task ARowOfASelectsList_Is32High_WithItsWordsUnderTheBoxs()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { ItemsSource = new[] { "Stable", "Stable and testing releases" }, SelectedIndex = 0, Width = 120, Margin = new Thickness(40, 0, 0, 0), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            return ThemedWindow.Read(new StackPanel { Children = { select } }, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(select)!;
                double Left(Visual visual) => visual.PointToScreen(default).X;
                var boxWords = Left(select.GetVisualDescendants().OfType<ContentControl>().First(part => part.Name == "ContentPresenter")) - Left(select);
                select.IsDropDownOpen = true;
                window.UpdateLayout();
                var row = select.GetLogicalDescendants().OfType<ComboBoxItem>().First();
                var rowWords = row.GetVisualDescendants().OfType<TextBlock>().First();
                var popup = select.GetVisualDescendants().OfType<Popup>().Single();
                var list = popup.Child!;
                return (row.Bounds.Height, row.Margin, row.CornerRadius, Corner: row.FindResource("Radius.Small"), Wider: row.Bounds.Width > select.Bounds.Width,
                    popup.Placement, Under: rowWords.TranslatePoint(default, list)!.Value.X - boxWords);
            });
        });

        Assert.Equal(32, look.Height);
        Assert.Equal(new Thickness(4, 0), look.Margin);
        Assert.Equal(look.Corner, look.CornerRadius);
        Assert.True(look.Wider);
        Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, look.Placement);
        Assert.Equal(0, look.Under);
    }

    /// <summary>
    /// Every panel that floats is drawn inside the window, where nothing cuts its small shadow off. It touches what
    /// opened it, and a select's list is as wide as its box.
    /// </summary>
    [Fact]
    public async Task APanelThatFloats_HasTheSmallShadow_AndStaysAtWhatOpenedIt()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var report = new MenuItem { Header = "Report", ItemsSource = new[] { new MenuItem { Header = "Mod" } } };
            var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Items = { report } };
            var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = "Delete it?" };
            var button = new Button { Content = "More", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            var select = new ComboBox { ItemsSource = new[] { "On", "Off" }, SelectedIndex = 0, Width = 160, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            // its list is measured at its place, not on the way there
            DropdownAnimation.SetIsEnabled(select, false);
            return ThemedWindow.Read(new StackPanel { Margin = new Thickness(40, 20), Children = { button, select } }, panel =>
            {
                var window = TopLevel.GetTopLevel(panel)!;
                window.TryFindResource("Shadow.Small", window.ActualThemeVariant, out var shadow);
                bool Shadowed(Visual part) => part.GetSelfAndVisualDescendants().OfType<Border>().First() is var border
                    && Equals(border.BoxShadow, shadow) && border.GetSelfAndVisualAncestors().TakeWhile(visual => visual != window).All(visual => !visual.ClipToBounds);
                Point From(Visual part, Visual opener) => part.PointToScreen(default).ToPoint(1) - opener.PointToScreen(new Point(0, opener.Bounds.Height)).ToPoint(1);

                (bool Shadow, Point From) Opened(FlyoutBase opened, Func<Control> part)
                {
                    opened.ShowAt(button);
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    var seen = (Shadowed(part()), From(part(), button));
                    if (opened == menu)
                    {
                        report.IsSubMenuOpen = true;
                        window.UpdateLayout();
                    }

                    return seen;
                }

                var ofMenu = Opened(menu, () => menu.Popup.Child!);
                var ofSubmenu = Shadowed(report.GetVisualDescendants().OfType<Popup>().Single().Child!);
                menu.Hide();
                var ofFlyout = Opened(flyout, () => flyout.Popup.Child!);
                flyout.Hide();
                select.IsDropDownOpen = true;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                var list = select.GetVisualDescendants().OfType<Popup>().Single().Child!;
                return (Menu: ofMenu, Submenu: ofSubmenu, Flyout: ofFlyout, List: (Shadowed(list), From(list, select)), ListWidth: list.Bounds.Width);
            });
        });

        Assert.Equal((true, default), look.Menu);
        Assert.True(look.Submenu);
        Assert.Equal((true, default), look.Flyout);
        Assert.Equal((true, default), look.List);
        Assert.Equal(160, look.ListWidth);
    }

    /// <summary>
    /// A screen can build a header of its own, such as two lines. The item shows it with the item's data, so what the
    /// header binds still reads the screen's data, and still marks its tooltip.
    /// </summary>
    [Fact]
    public async Task AHeaderThatIsAControl_IsShownAsItIs()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var lines = new StackPanel { Children = { new TextBlock { [!TextBlock.TextProperty] = new Binding() }, new TextBlock { Text = "Ask a steward to stop offering a listing." } } };
            var item = new MenuItem { Header = lines, DataContext = "Takedown request", [ToolTip.TipProperty] = "Opens a form." };
            return ThemedWindow.Read(Panel(item), _ =>
                (Shown: lines.IsEffectivelyVisible && lines.Bounds.Height > 0, Texts: item.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsVisible).Select(text => text.Text).ToArray(),
                    Mark: item.GetVisualDescendants().OfType<Icon>().Single().IsVisible));
        });

        Assert.True(look.Shown);
        Assert.Equal<string?[]>(["Takedown request", "Ask a steward to stop offering a listing."], look.Texts);
        Assert.True(look.Mark);
    }

    /// <summary>A menu builds its items' headers again each time it opens; a header that is a control moves over whole.</summary>
    [Fact]
    public async Task AHeaderThatIsAControl_IsShownEachTimeTheMenuOpens()
    {
        var shown = await HeadlessApp.RunAsync(() =>
        {
            var lines = new StackPanel { Children = { new TextBlock { [!TextBlock.TextProperty] = new Binding() } } };
            var menu = new MenuFlyout { Items = { new MenuItem { Header = lines, DataContext = "Takedown request" } } };
            var button = new Button { Content = "More", Flyout = menu };
            return ThemedWindow.Read(new StackPanel { Children = { button } }, panel =>
            {
                var window = TopLevel.GetTopLevel(panel)!;
                var opens = new List<(bool, string?)>();
                for (var open = 0; open < 3; open++)
                {
                    menu.ShowAt(button);
                    window.UpdateLayout();
                    opens.Add((lines.IsEffectivelyVisible && lines.Bounds.Width > 0, ((TextBlock)lines.Children[0]).Text));
                    menu.Hide();
                    window.UpdateLayout();
                }

                return opens;
            });
        });

        Assert.Equal([(true, "Takedown request"), (true, "Takedown request"), (true, "Takedown request")], shown);
    }

    /// <summary>
    /// An item with the focus looks like the item under the pointer, so an opening menu keeps the focus on its panel.
    /// The arrow keys go to the first and the last item from there, and Escape closes the menu and gives the focus back.
    /// </summary>
    [Fact]
    public async Task AnOpeningMenu_HighlightsNoItem_AndTheArrowKeysReachItsItems()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var items = new[] { new MenuItem { Header = "Rename" }, new MenuItem { Header = "Duplicate" }, new MenuItem { Header = "Delete" } };
            var menu = new MenuFlyout();
            foreach (var item in items)
                menu.Items.Add(item);
            var button = new Button { Content = "More", Flyout = menu };
            return ThemedWindow.Read(new StackPanel { Children = { button } }, panel =>
            {
                var window = TopLevel.GetTopLevel(panel)!;
                int[] After(params PhysicalKey[] keys)
                {
                    menu.ShowAt(button);
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    foreach (var key in keys)
                        window.KeyPressQwerty(key, RawInputModifiers.None);
                    var highlighted = Enumerable.Range(0, items.Length).Where(index => items[index].IsSelected).ToArray();
                    menu.Hide();
                    return highlighted;
                }

                var looks = (Opened: After(), Down: After(PhysicalKey.ArrowDown), Up: After(PhysicalKey.ArrowUp));
                button.Focus();
                menu.ShowAt(button);
                Dispatcher.UIThread.RunJobs();
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                var closedAtOnce = !menu.IsOpen && button.IsFocused;
                menu.ShowAt(button);
                Dispatcher.UIThread.RunJobs();
                window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                return (looks, closedAtOnce, ClosedFromAnItem: !menu.IsOpen && button.IsFocused);
            });
        });

        Assert.Empty(seen.looks.Opened);
        Assert.Equal([0], seen.looks.Down);
        Assert.Equal([2], seen.looks.Up);
        Assert.True(seen.closedAtOnce);
        Assert.True(seen.ClosedFromAnItem);
    }

    private static MenuFlyoutPresenter Panel(params Control[] items) =>
        new() { ItemsSource = items, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };

    /// <summary>The panel's box inside its line.</summary>
    private static Rect Inside(MenuFlyoutPresenter panel) => new Rect(panel.Bounds.Size).Deflate(panel.BorderThickness);

    private static ContentPresenter Header(MenuItem item) =>
        item.GetVisualDescendants().OfType<ContentPresenter>().Single(part => part.Name == "PART_HeaderPresenter");

    private static TextBlock Shortcut(MenuItem item) => item.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_InputGestureText");

    private static TextBlock Words(MenuItem item) => Header(item).GetVisualDescendants().OfType<TextBlock>().First();
}
