using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The confirmation flyout: a short question under the button it belongs to, then the buttons the screen writes.
/// A click on any of them closes the flyout, and the one that acts runs its command.
/// </summary>
public sealed class ConfirmationFlyoutTests
{
    [Fact]
    public async Task ItAsksTheQuestion_ThenItsButtonsAtTheRight_8Apart()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var cancel = new Button { Classes = { "secondary" }, Content = "Cancel" };
            var delete = new Button { Classes = { "danger" }, Content = "Delete" };
            var flyout = new ConfirmationFlyout { Text = "Delete this backup for good?", Actions = { cancel, delete } };
            return Opened(flyout, null, (panel, _) =>
            {
                var question = panel.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == flyout.Text);
                var row = (StackPanel)cancel.GetVisualParent()!;
                return (Placement: flyout.Placement, question.MaxWidth, Under: cancel.TranslatePoint(default, panel)!.Value.Y > question.TranslatePoint(default, panel)!.Value.Y,
                    Order: (row.Children.IndexOf(cancel), row.Children.IndexOf(delete)), row.HorizontalAlignment, Gap: delete.Bounds.Left - cancel.Bounds.Right,
                    Looks: (cancel.Classes.Contains("secondary"), delete.Classes.Contains("danger")));
            });
        });

        Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, look.Placement);
        Assert.Equal(320, look.MaxWidth);
        Assert.True(look.Under);
        Assert.Equal((0, 1), look.Order);
        Assert.Equal(HorizontalAlignment.Right, look.HorizontalAlignment);
        Assert.Equal(8, look.Gap);
        // the flyout places the buttons and leaves their look as the screen wrote it
        Assert.Equal((true, true), look.Looks);
    }

    /// <summary>The command is bound as a screen binds it, to the data of the page around the button that asks.</summary>
    [Fact]
    public async Task AClickOnAButton_ClosesTheFlyout_AndTheOneThatActsRunsItsBoundCommandOnce()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var cancel = new Button { Classes = { "secondary" }, Content = "Cancel" };
            var delete = new Button { Classes = { "danger" }, Content = "Delete", [!Button.CommandProperty] = new Binding() };
            var flyout = new ConfirmationFlyout { Text = "Delete this backup for good?", Actions = { cancel, delete } };
            return Opened(flyout, command, (_, button) =>
            {
                var open = flyout.IsOpen;
                Click(cancel);
                var cancelled = (flyout.IsOpen, command.Runs);
                flyout.ShowAt(button);
                var again = flyout.IsOpen;
                Click(delete);
                return (Open: open, Cancelled: cancelled, Again: again, Confirmed: (flyout.IsOpen, command.Runs));
            });
        });

        Assert.True(seen.Open);
        Assert.Equal((false, 0), seen.Cancelled);
        Assert.True(seen.Again);
        Assert.Equal((false, 1), seen.Confirmed);
    }

    /// <summary>A page that the app leaves is hidden and not removed, so its question must not stay over the next page.</summary>
    [Fact]
    public async Task ItCloses_WhenThePageOfItsButtonIsHidden()
    {
        var (open, hidden) = await HeadlessApp.RunAsync(() =>
        {
            var flyout = new ConfirmationFlyout { Text = "Delete this backup for good?", Actions = { new Button { Content = "Cancel" }, new Button { Content = "Delete" } } };
            return Opened(flyout, null, (_, button) =>
            {
                var before = flyout.IsOpen;
                var page = (Control)button.GetVisualParent()!;
                page.IsVisible = false;
                TopLevel.GetTopLevel(page)!.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                return (before, flyout.IsOpen);
            });
        });

        Assert.True(open);
        Assert.False(hidden);
    }

    /// <summary>A question that the app asks follows its value, both ways, and a hidden control asks once it shows.</summary>
    [Fact]
    public async Task AnAskedQuestion_OpensAndClosesWithItsValue()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var again = new Again();
            var cancel = new Button { Content = "Cancel" };
            var delete = new Button { Content = "Delete", Command = again };
            var flyout = new ConfirmationFlyout { Text = "Delete it anyway?", Actions = { cancel, delete } };
            var toggle = new ToggleSwitch();
            FlyoutBase.SetAttachedFlyout(toggle, flyout);
            again.Asks = () => ConfirmationFlyout.SetIsAsked(toggle, true);
            return ThemedWindow.Read(new StackPanel { Children = { toggle } }, panel =>
            {
                (bool Open, bool Asked) Now()
                {
                    TopLevel.GetTopLevel(panel)!.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    return (flyout.IsOpen, ConfirmationFlyout.GetIsAsked(toggle));
                }

                var states = new List<(bool, bool)>();
                ConfirmationFlyout.SetIsAsked(toggle, true);
                states.Add(Now());
                Click(cancel);
                states.Add(Now());
                ConfirmationFlyout.SetIsAsked(toggle, true);
                Now();
                flyout.Hide();
                states.Add(Now());
                ConfirmationFlyout.SetIsAsked(toggle, true);
                Now();
                ConfirmationFlyout.SetIsAsked(toggle, false);
                states.Add(Now());
                ConfirmationFlyout.SetIsAsked(toggle, true);
                Now();
                Click(delete);
                states.Add(Now());
                ConfirmationFlyout.SetIsAsked(toggle, false);
                Now();
                panel.IsVisible = false;
                ConfirmationFlyout.SetIsAsked(toggle, true);
                states.Add(Now());
                panel.IsVisible = true;
                states.Add(Now());
                flyout.Hide();
                return states;
            });
        });

        // asked, cancelled, closed from outside, taken back, asked again by its own command, asked while hidden, shown
        Assert.Equal([(true, true), (false, false), (false, false), (false, false), (true, true), (false, true), (true, true)], seen);
    }

    [Fact]
    public async Task Details_StandUnderTheQuestion_AndTakeNoRoomWhileHidden()
    {
        var (order, shown, hidden) = await HeadlessApp.RunAsync(() =>
        {
            var details = new Border { Height = 40, Width = 100 };
            var cancel = new Button { Content = "Cancel" };
            var flyout = new ConfirmationFlyout { Text = "Remove it?", Details = details, Actions = { cancel } };
            return Opened(flyout, null, (panel, _) =>
            {
                var question = panel.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == flyout.Text);
                double Top(Visual visual) => visual.TranslatePoint(default, panel)!.Value.Y;
                var order = Top(question) < Top(details) && Top(details) + 40 < Top(cancel);
                var shown = panel.Bounds.Height;
                details.IsVisible = false;
                TopLevel.GetTopLevel(panel)!.UpdateLayout();
                return (order, shown, panel.Bounds.Height);
            });
        });

        Assert.True(order);
        Assert.Equal(52, shown - hidden);
    }

    /// <summary>Opens the flyout under a button in a themed window, whose panel holds the page's data, and reads what it shows.</summary>
    private static T Opened<T>(ConfirmationFlyout flyout, object? data, Func<Control, Button, T> read)
    {
        var button = new Button { Classes = { "secondary" }, Content = "Delete", Flyout = flyout };
        return ThemedWindow.Read(new StackPanel { DataContext = data, Children = { button } }, panel =>
        {
            flyout.ShowAt(button);
            var window = TopLevel.GetTopLevel(panel)!;
            window.UpdateLayout();
            var presenter = flyout.Actions[0].GetVisualAncestors().OfType<FlyoutPresenter>().Single();
            return read(presenter, button);
        });
    }

    // the flyout closes after the click, so the jobs it left run before the next read
    private static void Click(Button button)
    {
        ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)).Invoke();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>A command that finds something new and asks once more.</summary>
    private sealed class Again : ICommand
    {
        public Action? Asks { get; set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Asks?.Invoke();
    }

    private sealed class Counter : ICommand
    {
        public int Runs { get; private set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Runs++;
    }
}
