using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Borea.App.Views;

/// <summary>
/// A short list of rows under a heading, where each row does one thing or holds
/// a choice. The heading and the description show only when they are set. The
/// rows are <see cref="ActionRow"/>s, given one by one, through an item
/// template, or in an <see cref="ItemsControl"/> placed among them.
/// </summary>
public sealed class ActionList : ItemsControl
{
    public static readonly StyledProperty<string?> HeaderProperty =
        AvaloniaProperty.Register<ActionList, string?>(nameof(Header));

    /// <summary>A line under the heading that says what the rows are for.</summary>
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<ActionList, string?>(nameof(Description));

    public string? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>
    /// Keeps the arrow keys from moving the focus. An items control moves it
    /// only between rows given one by one, and passes over the rows of an item
    /// template or of an items control placed among them. Tab reaches every row.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
    }
}

/// <summary>
/// A row of an <see cref="ActionList"/>: an icon, the words, and a short text
/// at the far end, each shown only when it is set. A row lights up under the
/// pointer, and a row that holds a choice turns to the accent colour while it
/// is selected.
/// </summary>
public sealed class ActionRow : Button
{
    public static readonly StyledProperty<Geometry?> IconProperty =
        AvaloniaProperty.Register<ActionRow, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<ActionRow, string?>(nameof(Text));

    /// <summary>A short text at the far end of the row, such as a count. It keeps its colour in every state.</summary>
    public static readonly StyledProperty<string?> TrailingTextProperty =
        AvaloniaProperty.Register<ActionRow, string?>(nameof(TrailingText));

    /// <summary>
    /// Whether the row shows as selected. Whoever made the row sets it: a click
    /// runs the command of the row and changes nothing here.
    /// </summary>
    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<ActionRow, bool>(nameof(IsSelected));

    public static readonly StyledProperty<IBrush?> IconForegroundProperty =
        AvaloniaProperty.Register<ActionRow, IBrush?>(nameof(IconForeground));

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string? TrailingText
    {
        get => GetValue(TrailingTextProperty);
        set => SetValue(TrailingTextProperty, value);
    }

    public bool IsSelected
    {
        get => GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public IBrush? IconForeground
    {
        get => GetValue(IconForegroundProperty);
        set => SetValue(IconForegroundProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSelectedProperty)
            PseudoClasses.Set(":selected", change.GetNewValue<bool>());
    }
}
