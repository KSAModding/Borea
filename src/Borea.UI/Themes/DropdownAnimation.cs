using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI;

/// <summary>
/// Fades and slides a dropdown in when it opens: a <see cref="ComboBox"/>, whose theme sets
/// <see cref="IsEnabledProperty"/>, and every popup flyout set as <c>Button.Flyout</c>, as <c>SplitButton.Flyout</c> or as an
/// attached flyout. A flyout is not a control, so no style reaches it and <see cref="Register"/> follows it instead.
/// Only the opening is animated, so a menu always closes at once. A context menu is left out on
/// purpose: it opens at once, as people expect of a right-click.
/// </summary>
internal static class DropdownAnimation
{
    private const double Travel = 6;
    private const double Shrink = 0.96;

    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("IsEnabled", typeof(DropdownAnimation));
    private static readonly AttachedProperty<int> MoveProperty =
        AvaloniaProperty.RegisterAttached<Control, int>("Move", typeof(DropdownAnimation));

    internal static void Register()
    {
        IsEnabledProperty.Changed.AddClassHandler<ComboBox>((box, args) => OnIsEnabledChanged(box, args.GetNewValue<bool>()));

        Button.FlyoutProperty.Changed.AddClassHandler<Button>((_, args) =>
            Follow(args.GetOldValue<FlyoutBase?>(), args.GetNewValue<FlyoutBase?>()));
        SplitButton.FlyoutProperty.Changed.AddClassHandler<SplitButton>((_, args) =>
            Follow(args.GetOldValue<FlyoutBase?>(), args.GetNewValue<FlyoutBase?>()));
        FlyoutBase.AttachedFlyoutProperty.Changed.AddClassHandler<Control>((_, args) =>
            Follow(args.GetOldValue<FlyoutBase?>(), args.GetNewValue<FlyoutBase?>()));
    }

    public static bool GetIsEnabled(ComboBox box) => box.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(ComboBox box, bool value) => box.SetValue(IsEnabledProperty, value);

    private static void Follow(FlyoutBase? old, FlyoutBase? current)
    {
        if (old is PopupFlyoutBase gone)
            gone.Opened -= OnFlyoutOpened;

        if (current is PopupFlyoutBase flyout)
        {
            flyout.Opened -= OnFlyoutOpened;
            flyout.Opened += OnFlyoutOpened;
        }
    }

    private static void OnFlyoutOpened(object? sender, EventArgs e)
    {
        if (sender is PopupFlyoutBase flyout)
            FadeIn(flyout.Popup);
    }

    private static void OnIsEnabledChanged(ComboBox box, bool enabled)
    {
        box.DropDownOpened -= OnDropDownOpened;
        if (enabled)
            box.DropDownOpened += OnDropDownOpened;
    }

    private static void OnDropDownOpened(object? sender, EventArgs e)
    {
        if (sender is ComboBox box)
            FadeIn(FindPopup(box));
    }

    private static Popup? FindPopup(Visual visual)
    {
        if (visual is Popup popup)
            return popup;

        foreach (var child in visual.GetVisualChildren())
        {
            if (FindPopup(child) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>Every dropdown is placed under what opens it, so it comes up into its place and grows from its top edge.</summary>
    private static void FadeIn(Popup? popup)
    {
        if (popup?.Child is not { } panel || TopLevel.GetTopLevel(panel) is not { } topLevel)
            return;

        var shifts = new TranslateTransform { Y = Travel };
        var grows = new ScaleTransform { ScaleX = Shrink, ScaleY = Shrink };
        var transforms = new TransformGroup();
        transforms.Children.Add(grows);
        transforms.Children.Add(shifts);
        panel.RenderTransformOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative);
        panel.RenderTransform = transforms;
        panel.Opacity = 0;

        var duration = Motion.Fast(panel);
        var mine = panel.GetValue(MoveProperty) + 1;
        panel.SetValue(MoveProperty, mine);
        var started = TimeSpan.Zero;
        var first = true;

        void OnFrame(TimeSpan now)
        {
            if (panel.GetValue(MoveProperty) != mine)
                return;

            if (first)
            {
                first = false;
                started = now;
            }

            var progress = Math.Clamp((now - started) / duration, 0, 1);
            var eased = Eased(progress);
            panel.Opacity = eased;
            shifts.Y = Travel * (1 - eased);
            grows.ScaleX = grows.ScaleY = Shrink + (1 - Shrink) * eased;

            if (progress < 1)
            {
                topLevel.RequestAnimationFrame(OnFrame);
                return;
            }

            panel.Opacity = 1;
            panel.RenderTransform = null;
            panel.RenderTransformOrigin = default;
        }

        topLevel.RequestAnimationFrame(OnFrame);
    }

    private static double Eased(double progress) => progress * progress * (3 - 2 * progress);
}
