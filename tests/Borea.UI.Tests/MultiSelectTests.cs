using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The multi-select: the box of a select that opens whatever a screen writes.</summary>
public sealed class MultiSelectTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ItsBoxWordsAndCaretStandWhereASelectsDo(bool small)
    {
        var (select, multi) = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { PlaceholderText = "Exact license", Width = 200 };
            var multi = new MultiSelect { Content = "Exact license", Width = 200 };
            select.Classes.Set("small", small);
            multi.Classes.Set("small", small);
            return ThemedWindow.Read(new StackPanel { Children = { select, multi } }, _ => (
                Places(select, select.GetVisualDescendants().OfType<PathIcon>().Single()),
                Places(multi, multi.GetVisualDescendants().OfType<Icon>().Single())));
        });

        Assert.Equal(small ? 32 : 38, select.Height);
        Assert.Equal(select, multi);
    }

    [Fact]
    public async Task WhileEmpty_ItsWordsAreAsFaintAsASelectsPlaceholder()
    {
        var (placeholder, empty, chosen) = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { PlaceholderText = "Exact license" };
            var multi = new MultiSelect { Classes = { "empty" }, Content = "Exact license" };
            return ThemedWindow.Read(new StackPanel { Children = { select, multi } }, _ =>
            {
                var words = multi.GetVisualDescendants().OfType<ContentPresenter>().Single();
                var faint = words.Opacity;
                multi.Classes.Remove("empty");
                return (select.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Exact license").Opacity, faint, words.Opacity);
            });
        });

        Assert.Equal(placeholder, empty);
        Assert.Equal(1, chosen);
    }

    private static (double Height, Point Words, Point Caret) Places(Control field, Control caret)
    {
        var words = field.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Exact license");
        return (field.Bounds.Height, words.TranslatePoint(default, field)!.Value,
            caret.TranslatePoint(new Point(caret.Bounds.Width / 2, caret.Bounds.Height / 2), field)!.Value);
    }
}
