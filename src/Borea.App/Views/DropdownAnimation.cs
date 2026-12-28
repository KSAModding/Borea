using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.App.Views;

/// <summary>
/// Fades and slides the list of a <see cref="ComboBox"/> in when it opens, on the screens that still use the old styles.
/// Borea.UI does the same for its own selects and for every flyout.
/// </summary>
public static class DropdownAnimation
{
    internal static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(120);
    internal const double Travel = 6;
    internal const double Shrink = 0.96;

    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("IsEnabled", typeof(DropdownAnimation));
    private static readonly AttachedProperty<int> MoveProperty =
        AvaloniaProperty.RegisterAttached<Control, int>("Move", typeof(DropdownAnimation));

    private static bool _registered;

    public static void Register()
    {
        if (_registered)
            return;

        _registered = true;
        IsEnabledProperty.Changed.AddClassHandler<ComboBox>((box, args) => OnIsEnabledChanged(box, args.GetNewValue<bool>()));
    }

    public static bool GetIsEnabled(ComboBox box) => box.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(ComboBox box, bool value) => box.SetValue(IsEnabledProperty, value);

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

            var progress = Math.Clamp((now - started) / Duration, 0, 1);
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
