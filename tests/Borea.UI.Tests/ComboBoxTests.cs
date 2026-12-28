using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The select: Fluent's ComboBox in the look of a text field.</summary>
public sealed class ComboBoxTests
{
    [Theory]
    [InlineData(false, 38)]
    [InlineData(true, 32)]
    public async Task AChipAmongItsWords_DoesNotMakeItTaller(bool small, double height)
    {
        var heights = await HeadlessApp.RunAsync(() =>
        {
            var words = new ComboBox { ItemsSource = new[] { "0.4.6" }, SelectedIndex = 0 };
            var chip = new ComboBox { Items = { new ComboBoxItem { Content = new Chip { Text = "Untested" } } }, SelectedIndex = 0 };
            words.Classes.Set("small", small);
            chip.Classes.Set("small", small);
            return ThemedWindow.Read(new StackPanel { Children = { words, chip } }, _ => (words.Bounds.Height, chip.Bounds.Height));
        });

        Assert.Equal((height, height), heights);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TypedWords_StandInTheMiddle(bool small)
    {
        var (middle, half) = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { IsEditable = true, Text = "0.4.6", Width = 200 };
            select.Classes.Set("small", small);
            return ThemedWindow.Read(select, _ =>
            {
                var words = select.GetVisualDescendants().OfType<TextPresenter>().Single();
                return (words.TranslatePoint(new Point(0, words.Bounds.Height / 2), select)!.Value.Y, select.Bounds.Height / 2);
            });
        });

        Assert.InRange(middle, half - 1, half + 1);
    }

    [Fact]
    public async Task ItsWordsStartWhereATextFieldsDo()
    {
        var (field, select, typed) = await HeadlessApp.RunAsync(() =>
        {
            var field = new TextBox { Text = "0.4.6", Width = 200 };
            var select = new ComboBox { ItemsSource = new[] { "0.4.6" }, SelectedIndex = 0, Width = 200 };
            var typed = new ComboBox { IsEditable = true, Text = "0.4.6", Width = 200 };
            return ThemedWindow.Read(new StackPanel { Children = { field, select, typed } }, _ => (
                Start(field, field.GetVisualDescendants().OfType<TextPresenter>().Single()),
                Start(select, select.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "0.4.6" && text.IsEffectivelyVisible)),
                Start(typed, typed.GetVisualDescendants().OfType<TextPresenter>().Single())));
        });

        Assert.Equal((12, 12, 12), (field, select, typed));
    }

    /// <summary>A warning under the words of an item stands in a box in the color of the list, so it stays readable on the chosen item.</summary>
    [Fact]
    public async Task AWarningInItsList_StandsInABoxInTheColorOfTheList()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var mark = new Border { Classes = { "mark" }, Child = new TextBlock { Text = "Too old" } };
            var select = new ComboBox { Items = { new ComboBoxItem { Content = "0.4.6" }, new ComboBoxItem { Content = mark } }, SelectedIndex = 0 };
            return ThemedWindow.Read(select, _ =>
            {
                select.IsDropDownOpen = true;
                ((Window)TopLevel.GetTopLevel(select)!).UpdateLayout();
                return (Fill: ReferenceEquals(mark.Background, select.FindResource("Brush.Surface")), mark.CornerRadius, mark.Padding);
            });
        });

        Assert.Equal((true, new CornerRadius(6), new Thickness(6, 2)), look);
    }

    private static double Start(Control box, Control words) => words.TranslatePoint(default, box)!.Value.X;
}
