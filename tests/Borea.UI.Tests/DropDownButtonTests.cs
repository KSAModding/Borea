using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The dropdown button: a label, the chosen value and a caret in one line that opens a menu.</summary>
public sealed class DropDownButtonTests
{
    [Fact]
    public async Task ItShowsItsLabelItsValueAndACaretInOneLine()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var button = new DropDownButton { Header = "Sort by", Content = "Name" };
            return ThemedWindow.Read(new StackPanel { Children = { button } }, _ => (
                button.Bounds.Height,
                Words: button.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text!).ToArray(),
                Caret: button.GetVisualDescendants().OfType<Icon>().Single().Kind));
        });

        Assert.Equal(32, look.Height);
        Assert.Equal(["Sort by:", "Name"], look.Words);
        Assert.Equal(IconKind.CaretDown, look.Caret);
    }

    /// <summary>The item with the button's words is marked each time the menu opens, also after the value changed.</summary>
    [Fact]
    public async Task ItsMenuMarksTheChosenValue()
    {
        var marked = await HeadlessApp.RunAsync(() =>
        {
            var items = new[] { "Popularity", "Recently listed", "Name" }.Select(words => new MenuItem { Classes = { "small" }, DataContext = words, [!HeaderedSelectingItemsControl.HeaderProperty] = new Binding() }).ToArray();
            var menu = new MenuFlyout();
            foreach (var item in items)
                menu.Items.Add(item);
            var button = new DropDownButton { Header = "Sort by", Content = "Name", Flyout = menu };
            return ThemedWindow.Read(new StackPanel { Children = { button } }, panel =>
            {
                string[] Marked()
                {
                    menu.ShowAt(button);
                    TopLevel.GetTopLevel(panel)!.UpdateLayout();
                    var words = items.Where(item => item.IsChecked).Select(item => (string)item.Header!).ToArray();
                    menu.Hide();
                    return words;
                }

                var before = Marked();
                button.Content = "Popularity";
                return (before, after: Marked());
            });
        });

        Assert.Equal(["Name"], marked.before);
        Assert.Equal(["Popularity"], marked.after);
    }

    [Fact]
    public async Task ItsLabelNamesItForAScreenReader_UntilAScreenGivesAName()
    {
        var names = await HeadlessApp.RunAsync(() =>
        {
            var button = new DropDownButton { Header = "Sort by" };
            var before = AutomationProperties.GetName(button);
            button.Header = "Sortieren nach";
            var after = AutomationProperties.GetName(button);
            AutomationProperties.SetName(button, "Order of the list");
            button.Header = "Sort by";
            return (before, after, own: AutomationProperties.GetName(button));
        });

        Assert.Equal(("Sort by", "Sortieren nach", "Order of the list"), names);
    }
}
