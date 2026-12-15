using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.App.Tests.Views;

/// <summary>
/// One row for a menu and for the list of a select: 36 high with 12 at the sides, the item under the pointer a
/// shape 4 in from the panel with corners of 8, and the line between groups where the words start and end.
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

    [Fact]
    public async Task SelectListItem_TakesTheRowOfAMenu()
    {
        var (row, words, corner) = await InThemeAsync("Dark", async window =>
        {
            var select = new ComboBox { ItemsSource = new[] { "English", "Deutsch" }, SelectedIndex = 0, Width = 200 };
            window.Content = select;
            await HeadlessApp.FramesAsync(2);
            select.IsDropDownOpen = true;
            await HeadlessApp.FramesUntilAsync(() => select.ContainerFromIndex(0) is { Bounds.Height: > 0 });
            var first = Assert.IsType<ComboBoxItem>(select.ContainerFromIndex(0));
            var text = first.GetVisualDescendants().OfType<TextBlock>().Single();
            var result = (first.Bounds, Bounds(text, first), first.CornerRadius);
            select.IsDropDownOpen = false;
            return result;
        });

        Assert.Equal(36, row.Height);
        Assert.Equal(4, row.X);
        Assert.Equal(12, words.X);
        Assert.Equal((row.Height - words.Height) / 2, words.Y, 0.5);
        Assert.Equal(new CornerRadius(8), corner);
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
