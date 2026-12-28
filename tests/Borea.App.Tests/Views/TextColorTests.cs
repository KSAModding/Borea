using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.App.Tests.Views;

/// <summary>
/// A text that sets no color of its own is drawn in Borea's text color, wherever Fluent places it: in the window,
/// in a flyout, a menu and a tooltip, which open in popups of their own, and inside a button or a list that is off,
/// which Borea fades as a whole. A flyout's panel gives its text no color, so that text takes the popup's.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class TextColorTests
{
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ATextWithNoColorOfItsOwn_IsInTheTextColor_InTheWindowPopupsAndOffControls(string theme)
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var flyout = new MenuFlyout { Items = { new MenuItem { Header = "Open page" } } };
            var opener = new Button { Content = "Opener", Flyout = flyout };
            var flyoutWords = new TextBlock { Text = "In a flyout" };
            var panel = new Flyout { Content = flyoutWords };
            var panelOpener = new Button { Content = "Panel", Flyout = panel };
            var tip = new ToolTip { Content = "A tip" };
            ToolTip.SetTip(opener, tip);
            var words = new TextBlock { Text = "Words" };
            var offButton = new Button { IsEnabled = false, Content = new TextBlock { Text = "Off" }, Classes = { "secondary" } };
            var offList = new ListBox { Classes = { "radio-rows" }, IsEnabled = false, ItemsSource = new[] { "First", "Second" } };
            var window = new Window
            {
                Width = 400,
                Height = 300,
                Content = new StackPanel { Children = { opener, panelOpener, words, offButton, offList } },
            };
            window.Show();
            try
            {
                panel.ShowAt(panelOpener);
                flyout.ShowAt(opener);
                ToolTip.SetIsOpen(opener, true);
                await HeadlessApp.FramesUntilAsync(() => panel.IsOpen && flyout.IsOpen && ToolTip.GetIsOpen(opener));
                Assert.True(panel.IsOpen);
                Assert.True(flyout.IsOpen);
                Assert.True(ToolTip.GetIsOpen(opener));
                var places = new (string Name, Visual Visual)[]
                {
                    ("window", words),
                    ("flyout", flyoutWords),
                    ("menu", (Visual)flyout.Items[0]!),
                    ("tooltip", tip),
                    ("off button", offButton),
                    ("off list", offList),
                };
                var colors = places
                    .SelectMany(place => Texts(place.Visual).Select(text => (place.Name, Color: (text.Foreground as ISolidColorBrush)?.Color)))
                    .ToList();
                return (Text: (Color)window.FindResource(window.ActualThemeVariant, "Color.Text")!, Colors: colors);
            }
            finally
            {
                ToolTip.SetIsOpen(opener, false);
                panel.Hide();
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });

        Assert.Equal(["window", "flyout", "menu", "tooltip", "off button", "off list"], seen.Colors.Select(text => text.Name).Distinct());
        Assert.All(seen.Colors, text => Assert.True(seen.Text == text.Color, $"the {text.Name}'s text is {text.Color}, not {seen.Text}"));
    }

    private static IEnumerable<TextBlock> Texts(Visual visual) =>
        (visual is TextBlock text ? [text] : Enumerable.Empty<TextBlock>())
            .Concat(visual.GetVisualDescendants().OfType<TextBlock>())
            .Where(block => !string.IsNullOrWhiteSpace(block.Text));
}
