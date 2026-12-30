using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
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

    /// <summary>The x shows only while a value is chosen, and a click on it takes the value away and leaves the list closed.</summary>
    [Fact]
    public async Task WithAClearText_ItShowsAnXWhileAValueIsChosen_ThatClearsIt()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { ItemsSource = new[] { "0.4.6" }, Width = 200 };
            ClearButton.SetText(select, "Clear Max");
            return ThemedWindow.Read(select, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(select)!;
                var clear = Clear(select);
                var empty = clear.IsEffectivelyVisible;
                select.SelectedIndex = 0;
                window.UpdateLayout();
                var chosen = clear.IsEffectivelyVisible;
                var middle = clear.TranslatePoint(new Point(12, 12), window)!.Value;
                window.MouseDown(middle, MouseButton.Left);
                window.MouseUp(middle, MouseButton.Left);
                return (empty, chosen, select.SelectedItem, After: clear.IsEffectivelyVisible, select.IsDropDownOpen, Tip: ToolTip.GetTip(clear), clear.Focusable);
            });
        });

        Assert.Equal((false, true, null, false, false, "Clear Max", false), seen);
    }

    /// <summary>The text of the x can come after the select is on the screen, as a bound one may.</summary>
    [Fact]
    public async Task AClearTextThatComesLate_StillGivesItOneX()
    {
        var count = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { ItemsSource = new[] { "0.4.6" }, SelectedIndex = 0, Width = 200 };
            return ThemedWindow.Read(select, _ =>
            {
                ClearButton.SetText(select, "Clear Max");
                ClearButton.SetText(select, "Max zurücksetzen");
                return (select.GetVisualDescendants().OfType<ClearButton>().Count(), Clear(select).IsVisible, ToolTip.GetTip(Clear(select)));
            });
        });

        Assert.Equal((1, true, "Max zurücksetzen"), count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ItsX_StandsBetweenItsWordsAndItsCaret_AndChangesNeitherItsHeightNorTheCaret(bool small)
    {
        var (plain, cleared, words, x) = await HeadlessApp.RunAsync(() =>
        {
            const string Long = "A version with a name that is far too long for the box";
            var plain = new ComboBox { ItemsSource = new[] { Long }, SelectedIndex = 0, Width = 200 };
            var cleared = new ComboBox { ItemsSource = new[] { Long }, SelectedIndex = 0, Width = 200 };
            ClearButton.SetText(cleared, "Clear Max");
            plain.Classes.Set("small", small);
            cleared.Classes.Set("small", small);
            return ThemedWindow.Read(new StackPanel { Children = { plain, cleared } }, _ =>
            {
                var words = cleared.GetVisualDescendants().OfType<ContentControl>().Single(part => part.Name == "ContentPresenter");
                var clear = Clear(cleared);
                return (Box(plain), Box(cleared), words.TranslatePoint(new Point(words.Bounds.Width, 0), cleared)!.Value.X,
                    (Left: Start(cleared, clear), Right: Start(cleared, clear) + clear.Bounds.Width, Middle: clear.TranslatePoint(new Point(0, 12), cleared)!.Value.Y));
            });
        });

        Assert.Equal(plain, cleared);
        Assert.Equal(small ? 32 : 38, cleared.Height);
        Assert.Equal((140, 144, 168), (words, x.Left, x.Right));
        Assert.Equal(cleared.Height / 2, x.Middle);

        static (double Height, double Caret) Box(ComboBox select) =>
            (select.Bounds.Height, Start(select, select.GetVisualDescendants().OfType<PathIcon>().Single()));
    }

    [Fact]
    public async Task WithoutAClearText_ItHasNoX()
    {
        var any = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new ComboBox { ItemsSource = new[] { "0.4.6" }, SelectedIndex = 0 }, select =>
            select.GetVisualDescendants().OfType<ClearButton>().Any()));

        Assert.False(any);
    }

    /// <summary>The whole select fades while it is off, so the x in it does not fade once more.</summary>
    [Fact]
    public async Task WhileOff_ItsXFadesWithItAndNotASecondTime()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { ItemsSource = new[] { "0.4.6" }, SelectedIndex = 0, IsEnabled = false };
            ClearButton.SetText(select, "Clear Max");
            return ThemedWindow.Read(select, _ =>
                (select.Opacity, Clear(select).Opacity * Clear(select).GetVisualDescendants().OfType<ContentPresenter>().First().Opacity));
        });

        Assert.Equal((0.4, 1d), seen);
    }

    private static ClearButton Clear(ComboBox select) => select.GetVisualDescendants().OfType<ClearButton>().Single();

    private static double Start(Control box, Control words) => words.TranslatePoint(default, box)!.Value.X;
}
