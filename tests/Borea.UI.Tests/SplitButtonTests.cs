using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The split button: a pill cut in two, the main action at the left and a caret that opens the menu at the right.
/// Both halves are primary buttons. The main half can be off while the menu half stays on.
/// </summary>
public sealed class SplitButtonTests
{
    [Fact]
    public async Task ItIsTwoPrimaryButtons_TwoApart_EachRoundAtItsOuterEnd()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var split = new SplitButton { Content = "Play" };
            return ThemedWindow.Read(new StackPanel { Children = { split } }, _ =>
            {
                var (main, menu) = Halves(split);
                return (Accent: ReferenceEquals(main.Background, split.FindResource("Brush.Accent")) && ReferenceEquals(menu.Background, split.FindResource("Brush.Accent")),
                    Primary: main.Classes.Contains("primary") && menu.Classes.Contains("primary"),
                    Height: (main.Bounds.Height, menu.Bounds.Height, split.Bounds.Height),
                    Gap: menu.Bounds.Left - main.Bounds.Right,
                    Corners: (main.CornerRadius, menu.CornerRadius),
                    Caret: menu.GetVisualDescendants().OfType<Icon>().Single().Kind,
                    CaretOnAccent: ReferenceEquals(menu.GetVisualDescendants().OfType<Icon>().Single().Foreground, split.FindResource("Brush.OnAccent")),
                    Whole: split.Bounds.Width,
                    Parts: main.Bounds.Width + menu.Bounds.Width);
            });
        });

        Assert.True(look.Accent);
        Assert.True(look.Primary);
        Assert.Equal((32d, 32d, 32d), look.Height);
        Assert.Equal(2, look.Gap);
        Assert.Equal((new CornerRadius(100, 0, 0, 100), new CornerRadius(0, 100, 100, 0)), look.Corners);
        Assert.Equal(IconKind.CaretDown, look.Caret);
        Assert.True(look.CaretOnAccent);
        // as wide as its halves need, not stretched over the place that holds it
        Assert.Equal(look.Parts + 2, look.Whole);
    }

    [Fact]
    public async Task AClickOnTheMainHalf_RunsTheCommandOnce_AndAClickOnTheCaret_OpensTheMenuInstead()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var menu = new Flyout { Content = "Other ways" };
            var split = new SplitButton { Content = "Play", Command = command, Flyout = menu };
            var window = new Window { Styles = { new BoreaTheme() }, Content = new StackPanel { Children = { split } }, Width = 400, Height = 200 };
            window.Show();
            try
            {
                window.UpdateLayout();
                var (main, caret) = Halves(split);
                Click(window, main);
                var afterMain = (command.Runs, menu.IsOpen);
                Click(window, caret);
                return (AfterMain: afterMain, AfterCaret: (command.Runs, menu.IsOpen));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((1, false), seen.AfterMain);
        Assert.Equal((1, true), seen.AfterCaret);
    }

    /// <summary>
    /// With the main half off, its action does not run, by the pointer or as a screen reader invokes it, and the menu
    /// still opens.
    /// </summary>
    [Fact]
    public async Task WithTheMainHalfOff_ItsActionDoesNotRun_AndTheMenuStillOpens()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var menu = new Flyout { Content = "Other ways" };
            var split = new SplitButton { Content = "Play", Command = command, Flyout = menu, IsPrimaryEnabled = false };
            var window = new Window { Styles = { new BoreaTheme() }, Content = new StackPanel { Children = { split } }, Width = 400, Height = 200 };
            window.Show();
            try
            {
                window.UpdateLayout();
                var (main, caret) = Halves(split);
                Click(window, main);
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(split)).Invoke();
                var enabled = (Main: main.IsEffectivelyEnabled, Caret: caret.IsEffectivelyEnabled, Whole: split.IsEffectivelyEnabled);
                Click(window, caret);
                return (Enabled: enabled, command.Runs, menu.IsOpen);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((false, true, true), seen.Enabled);
        Assert.Equal(0, seen.Runs);
        Assert.True(seen.IsOpen);
    }

    /// <summary>
    /// While the command cannot run, as while it is running, only the main half is off: Avalonia's own split button
    /// would turn off as a whole and take the menu away.
    /// </summary>
    [Fact]
    public async Task WhileTheCommandCannotRun_OnlyTheMainHalfIsOff()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var split = new SplitButton { Content = "Play", Command = command, Flyout = new Flyout { Content = "Other ways" } };
            return ThemedWindow.Read(new StackPanel { Children = { split } }, _ =>
            {
                var (main, caret) = Halves(split);
                var before = (main.IsEffectivelyEnabled, caret.IsEffectivelyEnabled);
                command.CanRun = false;
                var during = (main.IsEffectivelyEnabled, caret.IsEffectivelyEnabled, split.IsEffectivelyEnabled);
                command.CanRun = true;
                return (Before: before, During: during, After: (main.IsEffectivelyEnabled, caret.IsEffectivelyEnabled));
            });
        });

        Assert.Equal((true, true), seen.Before);
        Assert.Equal((false, true, true), seen.During);
        Assert.Equal((true, true), seen.After);
    }

    /// <summary>
    /// Each half takes the keyboard focus, and the whole does not. Enter and Space on the main half run the action
    /// once each, and Enter on the caret opens the menu without running it.
    /// </summary>
    [Fact]
    public async Task EachHalfTakesTheFocus_AndAnswersEnterItself()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var split = new SplitButton { Content = "Play", Command = command, Flyout = new Flyout { Content = "Other ways" } };
            var window = new Window { Styles = { new BoreaTheme() }, Content = new StackPanel { Children = { split } }, Width = 400, Height = 200 };
            window.Show();
            try
            {
                window.UpdateLayout();
                var (main, caret) = Halves(split);
                var focusable = (Whole: split.Focusable, Main: main.Focusable, Caret: caret.Focusable);
                main.Focus();
                var mainFocused = main.IsFocused;
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
                var afterMain = (command.Runs, StillPressed: split.Classes.Contains(":pressed"));
                caret.Focus();
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                return (Focusable: focusable, MainFocused: mainFocused, AfterMain: afterMain, AfterCaret: (command.Runs, split.Flyout!.IsOpen));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((false, true, true), seen.Focusable);
        Assert.True(seen.MainFocused);
        Assert.Equal((2, false), seen.AfterMain);
        Assert.Equal((2, true), seen.AfterCaret);
    }

    private static (Button Main, Button Caret) Halves(SplitButton split)
    {
        var halves = split.GetVisualDescendants().OfType<Button>().ToArray();
        return (halves.Single(half => half.Name == "PART_PrimaryButton"), halves.Single(half => half.Name == "PART_SecondaryButton"));
    }

    private static void Click(Window window, Control control)
    {
        var middle = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
    }

    private sealed class Counter : ICommand
    {
        private bool _canRun = true;

        public int Runs { get; private set; }

        public bool CanRun
        {
            get => _canRun;
            set
            {
                _canRun = value;
                CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => CanRun;

        public void Execute(object? parameter) => Runs++;
    }
}
