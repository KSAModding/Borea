using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;

namespace Borea.UI.Tests;

/// <summary>
/// The "?" button: a round button with a question mark that explains the control next to it, in a tooltip under the
/// pointer and in a flyout on a click or a key press.
/// </summary>
public sealed class InfoButtonTests
{
    private const string Text = "The game profile is the folder KSA uses when you play without Borea.";

    [Fact]
    public async Task ItIsARound24ButtonWithAQuestionMark()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var button = new InfoButton { Text = Text };
            return ThemedWindow.Read(new StackPanel { Children = { button } }, _ =>
                (button.Bounds.Size, Kind: (button.Content as Icon)?.Kind, Info: button.Classes.Contains("info")));
        });

        Assert.Equal(new Avalonia.Size(24, 24), look.Size);
        Assert.Equal(IconKind.Question, look.Kind);
        Assert.True(look.Info);
    }

    [Fact]
    public async Task TabAndEnter_OpenTheFlyoutWithTheText()
    {
        var shown = await HeadlessApp.RunAsync(() =>
        {
            var button = new InfoButton { Text = Text };
            var window = new Window { Styles = { new BoreaTheme() }, Width = 400, Height = 300, Content = new StackPanel { Children = { button } } };
            window.Show();
            try
            {
                window.UpdateLayout();
                window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                var focused = button.IsFocused;
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                var flyout = (Flyout)button.Flyout!;
                var text = (TextBlock)flyout.Content!;
                var result = (Focused: focused, flyout.IsOpen, FlyoutText: text.Text, Wraps: (text.MaxWidth, text.TextWrapping), Tip: ToolTip.GetTip(button), HelpText: AutomationProperties.GetHelpText(button));
                flyout.Hide();
                return result;
            }
            finally
            {
                window.Close();
            }
        });

        Assert.True(shown.Focused);
        Assert.True(shown.IsOpen);
        Assert.Equal(Text, shown.FlyoutText);
        Assert.Equal((320d, TextWrapping.Wrap), shown.Wraps);
        Assert.Equal(Text, shown.Tip);
        Assert.Equal(Text, shown.HelpText);
    }

    /// <summary>The flyout holds only text, so the focus stays on the "?" and does not go to another button of the page.</summary>
    [Fact]
    public async Task TheOpenFlyout_LeavesTheFocusOnTheButton_AndEscapeClosesIt()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var button = new InfoButton { Text = Text };
            return ThemedWindow.Read(new StackPanel { Children = { new Button { Content = "Tasks" }, button } }, panel =>
            {
                var window = TopLevel.GetTopLevel(panel)!;
                void Press(PhysicalKey key)
                {
                    window.KeyPressQwerty(key, RawInputModifiers.None);
                    window.KeyReleaseQwerty(key, RawInputModifiers.None);
                }

                button.Focus();
                Press(PhysicalKey.Enter);
                var open = (button.Flyout!.IsOpen, button.IsFocused);
                Press(PhysicalKey.Escape);
                return (Open: open, Closed: (button.Flyout!.IsOpen, button.IsFocused));
            });
        });

        Assert.Equal((true, true), seen.Open);
        Assert.Equal((false, true), seen.Closed);
    }
}
