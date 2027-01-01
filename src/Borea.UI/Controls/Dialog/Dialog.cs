using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;

namespace Borea.UI;

/// <summary>
/// A dialog over the window: the dimmed backdrop and, on it, a card with the title and the close button, a line, the
/// body, and the buttons in <see cref="Footer"/>. The body scrolls when the window is too low for it, and the title
/// and the buttons stay. A press on the backdrop closes the dialog as its close button does. The screen decides when
/// the dialog shows, with <c>IsVisible</c>.
/// </summary>
public sealed partial class Dialog : ContentControl
{
    /// <summary>The title, which wraps.</summary>
    [GeneratedStyledProperty]
    public partial string? Title { get; set; }

    /// <summary>What stands in the title's place when it is more than words, such as a title with a date under it.</summary>
    [GeneratedStyledProperty]
    public partial object? Header { get; set; }

    /// <summary>The buttons under the body, in a <see cref="ButtonGroup"/>, with what belongs to them, such as the reason one is off.</summary>
    [GeneratedStyledProperty]
    public partial object? Footer { get; set; }

    /// <summary>What the close button, a press on the backdrop and <see cref="TryClose"/> run. Null leaves no close button, for a question that only its own buttons answer.</summary>
    [GeneratedStyledProperty]
    public partial ICommand? CloseCommand { get; set; }

    /// <summary>The name of the close button, for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? CloseText { get; set; }

    /// <summary>Whether the dialog may close now. False turns the close button off, for a dialog that is at work.</summary>
    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool IsCloseEnabled { get; set; }

    /// <summary>Whether a press on the backdrop closes the dialog. False leaves only its buttons.</summary>
    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool IsLightDismissEnabled { get; set; }

    /// <summary>The room the card keeps from the edges of the window. An app with a rail adds the rail's width at that side.</summary>
    public static readonly StyledProperty<Thickness> InsetProperty =
        AvaloniaProperty.Register<Dialog, Thickness>(nameof(Inset), new Thickness(24));

    public static readonly DirectProperty<Dialog, ScrollViewer?> ScrollProperty =
        AvaloniaProperty.RegisterDirect<Dialog, ScrollViewer?>(nameof(Scroll), dialog => dialog.Scroll);

    private const double FooterLineRoom = 25;

    private ScrollViewer? _scroll;

    static Dialog()
    {
        // what a screen writes into the header and the footer belongs to the dialog as its body does, so it finds
        // the dialog's data, names and styles
        HeaderProperty.Changed.AddClassHandler<Dialog>((dialog, change) => dialog.Adopt(change));
        FooterProperty.Changed.AddClassHandler<Dialog>((dialog, change) => dialog.Adopt(change));
    }

    public Thickness Inset
    {
        get => GetValue(InsetProperty);
        set => SetValue(InsetProperty, value);
    }

    /// <summary>The part that scrolls the body, once the dialog has been shown, as a list box gives its own.</summary>
    public ScrollViewer? Scroll
    {
        get => _scroll;
        private set => SetAndRaise(ScrollProperty, ref _scroll, value);
    }

    /// <summary>
    /// Closes the dialog as a press on its backdrop does, for the screen's Escape key. False when it may not close
    /// now: it is at work, a press on its backdrop does not close it, or its command refuses.
    /// </summary>
    public bool TryClose()
    {
        if (!IsCloseEnabled || !IsLightDismissEnabled || !IsEffectivelyEnabled || CloseCommand is not { } command || !command.CanExecute(null))
            return false;

        command.Execute(null);
        return true;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (e.NameScope.Find<Panel>("PART_Backdrop") is { } backdrop)
            backdrop.PointerPressed += OnBackdropPressed;

        if (Scroll is { } old)
            old.PropertyChanged -= OnScrollChanged;
        Scroll = e.NameScope.Find<ScrollViewer>("PART_Scroll");
        if (Scroll is { } scroll)
            scroll.PropertyChanged += OnScrollChanged;
    }

    private void Adopt(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.OldValue is ILogical old)
            LogicalChildren.Remove(old);
        if (change.NewValue is ILogical added)
            LogicalChildren.Add(added);
    }

    private void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        // a press on the card reaches the backdrop too, with a source of its own
        if (e.Source == sender && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            e.Handled = TryClose();
    }

    // The line over the buttons takes 25 from the body, its 1 and the 24 above the buttons. So while the line shows,
    // the body is asked whether it would fit without it: the line comes and goes at the same height of the body, and
    // it cannot flicker.
    private void OnScrollChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is not ScrollViewer scroll || (e.Property != ScrollViewer.ExtentProperty && e.Property != ScrollViewer.ViewportProperty))
            return;

        var room = scroll.Viewport.Height + (Classes.Contains(":overflowing") ? FooterLineRoom : 0);
        PseudoClasses.Set(":overflowing", scroll.Extent.Height > room + 0.5);
    }
}
