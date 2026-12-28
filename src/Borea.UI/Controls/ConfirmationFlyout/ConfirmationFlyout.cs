using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Threading;

namespace Borea.UI;

/// <summary>
/// A short question under the control it belongs to, then the buttons that answer it. As the
/// <see cref="Button.Flyout"/> of a button it opens on the click. As the <see cref="FlyoutBase.AttachedFlyoutProperty"/>
/// of any control it opens when the app asks, see <see cref="IsAskedProperty"/>. The screen writes the buttons, Cancel
/// first and the one that acts last, each with its own look and command. A click on any of them closes the flyout, as a
/// click outside and Escape do, and as leaving the page of the control does.
/// </summary>
public sealed partial class ConfirmationFlyout : PopupFlyoutBase
{
    /// <summary>
    /// Whether the app asks the question of the control's attached flyout: true opens it, once the control shows, and
    /// closing it sets false again. It is for a question that a menu item starts, or that comes up only sometimes.
    /// </summary>
    public static readonly AttachedProperty<bool> IsAskedProperty =
        AvaloniaProperty.RegisterAttached<ConfirmationFlyout, Control, bool>("IsAsked", defaultBindingMode: BindingMode.TwoWay);

    /// <summary>The question. It wraps at 320.</summary>
    [GeneratedStyledProperty]
    public partial string? Text { get; set; }

    /// <summary>What the question needs besides its words, such as the steps to undo by hand. Null for most questions.</summary>
    [GeneratedStyledProperty]
    public partial Control? Details { get; set; }

    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly StackPanel _words;
    private readonly StackPanel _parts;

    static ConfirmationFlyout()
    {
        PlacementProperty.OverrideDefaultValue<ConfirmationFlyout>(PlacementMode.BottomEdgeAlignedLeft);
        IsAskedProperty.Changed.AddClassHandler<Control>((control, _) => FollowLater(control));
    }

    public ConfirmationFlyout()
    {
        var question = new TextBlock { MaxWidth = 320, TextWrapping = TextWrapping.Wrap };
        question.Classes.Add("body-md");
        question.Bind(TextBlock.TextProperty, this.GetObservable(TextProperty));

        // the click arrives here before the button runs its command, and a closed flyout takes the data of its
        // buttons' bindings away, so the flyout closes once the click is over
        _actions.AddHandler(Button.ClickEvent, (_, _) => CloseLater());
        _words = new StackPanel { Spacing = 12, MaxWidth = 320, Children = { question } };
        _parts = new StackPanel { Spacing = 16, Children = { _words, _actions } };
    }

    public static bool GetIsAsked(Control control) => control.GetValue(IsAskedProperty);

    public static void SetIsAsked(Control control, bool value) => control.SetValue(IsAskedProperty, value);

    /// <summary>The buttons under the question, at the right and 8 apart: Cancel first, the one that acts last.</summary>
    [Content]
    public Controls Actions => _actions.Children;

    protected override void OnOpened()
    {
        base.OnOpened();
        if (Target is not { } target)
            return;

        target.LayoutUpdated += OnLayoutUpdated;
        Closed += OnFlyoutClosed;

        // a page that the app leaves is hidden and not removed, so its question closes with it
        void OnLayoutUpdated(object? sender, EventArgs e)
        {
            if (!target.IsEffectivelyVisible)
                Hide();
        }

        void OnFlyoutClosed(object? sender, EventArgs e)
        {
            target.LayoutUpdated -= OnLayoutUpdated;
            Closed -= OnFlyoutClosed;
            target.SetCurrentValue(IsAskedProperty, false);
        }
    }

    protected override Control CreatePresenter()
    {
        var presenter = new FlyoutPresenter { Content = _parts };
        // a press beside the buttons goes on to the control behind the flyout, and a row that is one button would open
        presenter.PointerPressed += (_, e) => e.Handled = true;
        return presenter;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != DetailsProperty)
            return;

        if (change.GetOldValue<Control?>() is { } old)
            _words.Children.Remove(old);
        if (change.GetNewValue<Control?>() is { } details)
            _words.Children.Add(details);
    }

    /// <summary>
    /// Closes the flyout after the click. An asked question sets its value back before the command of the button runs,
    /// so a command that asks again keeps the flyout open.
    /// </summary>
    private void CloseLater()
    {
        if (Target is { } target && GetIsAsked(target))
            target.SetCurrentValue(IsAskedProperty, false);
        else
            Dispatcher.UIThread.Post(Hide);
    }

    /// <summary>Waits for the end of the click, because the menu that asked is still open and the command may still run.</summary>
    private static void FollowLater(Control control) => Dispatcher.UIThread.Post(() => Follow(control));

    private static void Follow(Control control)
    {
        if (GetAttachedFlyout(control) is not ConfirmationFlyout flyout)
            return;

        control.LayoutUpdated -= OnHiddenLayoutUpdated;
        if (!GetIsAsked(control))
            flyout.Hide();
        else if (IsShown(control))
            flyout.ShowAt(control);
        else
            control.LayoutUpdated += OnHiddenLayoutUpdated;
    }

    private static void OnHiddenLayoutUpdated(object? sender, EventArgs e)
    {
        if (sender is Control control && (IsShown(control) || !GetIsAsked(control)))
            Follow(control);
    }

    private static bool IsShown(Control control) => control.IsEffectivelyVisible && TopLevel.GetTopLevel(control) is not null;
}
