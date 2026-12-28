using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Borea.UI;

/// <summary>
/// A short list of rows under a heading, where each row does one thing or holds
/// a choice. The heading and the description show only when they are set. The
/// rows are <see cref="ActionRow"/>s, given one by one, through an item
/// template, or in an <see cref="ItemsControl"/> placed among them. They stand
/// under each other, or side by side when the list <see cref="Wraps"/>.
/// </summary>
public sealed partial class ActionList : ItemsControl
{
    [GeneratedStyledProperty]
    public partial string? Header { get; set; }

    /// <summary>A line under the heading that says what the rows are for.</summary>
    [GeneratedStyledProperty]
    public partial string? Description { get; set; }

    /// <summary>
    /// Lays the rows side by side, each as wide as its words, and goes on to the
    /// next line when the list is full. For short rows that are many, such as
    /// tags or names.
    /// </summary>
    [GeneratedStyledProperty]
    public partial bool Wraps { get; set; }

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
/// pointer and while pressed as a button does, and a row that holds a choice
/// turns to the accent colour while it is selected.
/// </summary>
public sealed partial class ActionRow : Button
{
    [GeneratedStyledProperty]
    public partial IconKind? Icon { get; set; }

    [GeneratedStyledProperty]
    public partial string? Text { get; set; }

    /// <summary>A short text at the far end of the row, such as a count. It keeps its colour in every state.</summary>
    [GeneratedStyledProperty]
    public partial string? TrailingText { get; set; }

    /// <summary>
    /// Whether the row shows as selected. Whoever made the row sets it: a click
    /// runs the command of the row and changes nothing here.
    /// </summary>
    [GeneratedStyledProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>
    /// Whether the row opens a web page. Such a row is a link to a screen
    /// reader. It looks like any other row.
    /// </summary>
    [GeneratedStyledProperty]
    public partial bool IsLink { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSelectedProperty)
            PseudoClasses.Set(":selected", change.GetNewValue<bool>());
    }
}
