using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.App.Tests.Views;

/// <summary>
/// One row for a menu: 36 high with 12 at the sides, the item under the pointer a shape 4 in from the panel with
/// corners of 8, and the line between groups where the words start and end. A list of choices, the list of a select
/// and the menu of an inline dropdown, takes a compact row of 32; a select's list puts its words under its box's.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class MenuStyleTests
{
    [Fact]
    public async Task MenuItem_Is36High_InsetFromThePanel_WithItsWords12InAtBothSides()
    {
        var (item, words, corner) = await InThemeAsync("Dark", async window =>
        {
            var (presenter, items, _) = ShowMenu(window);
            await HeadlessApp.FramesAsync(3);
            var first = items[0];
            var header = first.GetVisualDescendants().OfType<ContentPresenter>().Single(part => part.Name == "PART_HeaderPresenter");
            var root = first.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "PART_LayoutRoot");
            return (Bounds(first, presenter), Bounds(header, presenter), root.CornerRadius);
        });

        // the panel has a line of 1 around it
        Assert.Equal(36, item.Height);
        Assert.Equal(1 + 4, item.X);
        Assert.Equal(1 + 4, item.Y);
        Assert.Equal(item.X + 12, words.X);
        Assert.Equal(item.Right - 12, words.Right);
        Assert.Equal(new CornerRadius(8), corner);
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task Separator_StartsAndEndsWhereTheWordsDo_InTheTextColorAt16(string theme)
    {
        var (line, item, color, opacity, text) = await InThemeAsync(theme, async window =>
        {
            var (presenter, items, separator) = ShowMenu(window);
            await HeadlessApp.FramesAsync(3);
            var brush = (ISolidColorBrush)separator.Background!;
            return (Bounds(separator, presenter), Bounds(items[0], presenter), brush.Color, brush.Opacity, ColorOf(window, "Color.Text"));
        });

        Assert.Equal(item.X + 12, line.X);
        Assert.Equal(item.Right - 12, line.Right);
        Assert.Equal(1, line.Height);
        Assert.Equal(text, color);
        Assert.Equal(0.16, opacity);
    }

    [Theory]
    [InlineData("Deutsch")]
    [InlineData("A choice far longer than the box it opens from")]
    public async Task SelectListItem_TakesTheCompactRow_WithItsWordsUnderTheWordsOfTheBox(string other)
    {
        var (row, words, listWords, boxWords, corner) = await InThemeAsync("Dark", async window =>
        {
            var select = new ComboBox { ItemsSource = new[] { "English", other }, SelectedIndex = 0, Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(40, 0) };
            window.Content = select;
            await HeadlessApp.FramesAsync(2);
            select.IsDropDownOpen = true;
            await HeadlessApp.FramesUntilAsync(() => select.ContainerFromIndex(0) is { Bounds.Height: > 0 });
            // the list grows in with the dropdown animation; it is measured once it stands still
            await HeadlessApp.FramesAsync();
            var first = Assert.IsType<ComboBoxItem>(select.ContainerFromIndex(0));
            var text = first.GetVisualDescendants().OfType<TextBlock>().Single();
            var chosen = select.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "English" && !block.GetVisualAncestors().OfType<ComboBoxItem>().Any());
            var result = (first.Bounds, Bounds(text, first), Bounds(text, window).X, Bounds(chosen, window).X, first.CornerRadius);
            select.IsDropDownOpen = false;
            return result;
        });

        Assert.Equal(32, row.Height);
        Assert.Equal(4, row.X);
        Assert.Equal(boxWords, listWords);
        Assert.Equal((row.Height - words.Height) / 2, words.Y, 0.5);
        Assert.Equal(new CornerRadius(8), corner);
    }

    [Theory]
    [InlineData("dropdown", 32)]
    [InlineData("tertiary", 36)]
    public async Task InlineDropdownMenu_TakesTheCompactRow_AndAnyOtherButtonsMenuTheMenuRow(string opens, double height)
    {
        var (item, words) = await InThemeAsync("Dark", async window =>
        {
            var choice = new MenuItem { Header = "Recently updated" };
            var opener = new Button { Classes = { opens }, Content = "Sort by", Flyout = new MenuFlyout { Items = { choice } }, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            window.Content = opener;
            await HeadlessApp.FramesAsync(2);
            opener.Flyout!.ShowAt(opener);
            await HeadlessApp.FramesUntilAsync(() => choice.Bounds.Height > 0);
            await HeadlessApp.FramesAsync();
            var presenter = choice.GetVisualAncestors().OfType<MenuFlyoutPresenter>().Single();
            var header = choice.GetVisualDescendants().OfType<ContentPresenter>().Single(part => part.Name == "PART_HeaderPresenter");
            var result = (Bounds(choice, presenter), Bounds(header, presenter));
            opener.Flyout.Hide();
            return result;
        });

        Assert.Equal(height, item.Height);
        Assert.Equal(1 + 4, item.X);
        Assert.Equal(item.X + 12, words.X);
        Assert.Equal(item.Right - 12, words.Right);
    }

    [Fact]
    public async Task HelpItem_WithATip_ShowsAQuestionMarkAtTheRightEdge_AndOneWithoutDoesNot()
    {
        var (item, mark, withoutTip, showOnDisabled) = await InThemeAsync("Dark", async window =>
        {
            var (presenter, items, _) = ShowMenu(window);
            items[0].Classes.Add("help");
            ToolTip.SetTip(items[0], "Why");
            items[1].Classes.Add("help");
            await HeadlessApp.FramesAsync(3);
            var icon = QuestionMark(items[0]);
            var drawn = new Rect(icon.TranslatePoint(default, presenter)!.Value, icon.TranslatePoint(new Point(icon.Bounds.Width, icon.Bounds.Height), presenter)!.Value);
            return (Bounds(items[0], presenter), drawn, QuestionMark(items[1]).IsVisible, ToolTip.GetShowOnDisabled(items[0]));
        });

        Assert.Equal(16, mark.Width, 0.01);
        Assert.Equal(item.Right - 12, mark.Right, 0.01);
        Assert.False(withoutTip);
        Assert.True(showOnDisabled);
    }

    [Fact]
    public async Task OffDangerHelpItem_DimsItsWords_AndKeepsTheQuestionMarkAtFull()
    {
        var (words, mark) = await InThemeAsync("Dark", async window =>
        {
            var (_, items, _) = ShowMenu(window);
            var remove = items[1];
            remove.Classes.Add("danger");
            remove.Classes.Add("help");
            remove.IsEnabled = false;
            ToolTip.SetTip(remove, "Another mod needs it");
            await HeadlessApp.FramesAsync(3);
            var text = remove.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Classes.Contains("words"));
            return (EffectiveOpacity(text, remove), EffectiveOpacity(QuestionMark(remove), remove));
        });

        Assert.Equal(0.4, words, 3);
        Assert.Equal(1, mark);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task HelpItem_DrawsItsWordsInTheColorOfAnItemWithoutHelp(bool danger, bool off)
    {
        var (helped, plain) = await InThemeAsync("Dark", async window =>
        {
            var (_, items, _) = ShowMenu(window);
            foreach (var item in items)
            {
                if (danger)
                    item.Classes.Add("danger");
                item.IsEnabled = !off;
            }

            items[0].Classes.Add("help");
            ToolTip.SetTip(items[0], "Why");
            await HeadlessApp.FramesAsync(3);
            return (DrawnColor(items[0]), DrawnColor(items[1]));
        });

        Assert.Equal(plain, helped);
    }

    /// <summary>The color the words of an item are drawn in, as its text layout holds it.</summary>
    private static Color DrawnColor(MenuItem item)
    {
        var words = item.GetVisualDescendants().OfType<TextBlock>().Single(block => !string.IsNullOrEmpty(block.Text));
        var run = words.TextLayout.TextLines.SelectMany(line => line.TextRuns).First(textRun => textRun.Length > 0);
        return ((ISolidColorBrush)run.Properties!.ForegroundBrush!).Color;
    }

    private static Path QuestionMark(MenuItem item) => item.GetVisualDescendants().OfType<Path>().Single(path => path.Classes.Contains("icon"));

    /// <summary>The opacity a visual is drawn with, up to and including <paramref name="top"/>.</summary>
    private static double EffectiveOpacity(Visual visual, Visual top)
    {
        var opacity = 1.0;
        for (Visual? at = visual; at is not null; at = at.GetVisualParent())
        {
            opacity *= at.Opacity;
            if (at == top)
                break;
        }

        return opacity;
    }

    /// <summary>An open menu laid in the window: two items with a line between them.</summary>
    private static (MenuFlyoutPresenter Presenter, MenuItem[] Items, Separator Separator) ShowMenu(Window window)
    {
        var items = new[] { new MenuItem { Header = "Open page" }, new MenuItem { Header = "Add to favorites" } };
        var separator = new Separator();
        var presenter = new MenuFlyoutPresenter { Width = 240, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        presenter.Items.Add(items[0]);
        presenter.Items.Add(separator);
        presenter.Items.Add(items[1]);
        window.Content = presenter;
        return (presenter, items, separator);
    }

    private static async Task<T> InThemeAsync<T>(string theme, Func<Window, Task<T>> read)
    {
        return await HeadlessApp.RunAsync(async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var window = new Window { Width = 400, Height = 300 };
            window.Show();
            try
            {
                return await read(window);
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });
    }

    private static Color ColorOf(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out var value), $"{key} is not a resource");
        return Assert.IsType<Color>(value);
    }

    private static Rect Bounds(Visual visual, Visual relativeTo) =>
        new(visual.TranslatePoint(default, relativeTo)!.Value, visual.Bounds.Size);
}
