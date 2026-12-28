using Avalonia;
using Avalonia.Controls;

namespace Borea.UI;

/// <summary>
/// A column of a <see cref="Table"/>: its name in the strip and its width. The classes <c>hide-narrow</c> and
/// <c>hide-small</c> hide it with its cells, on a page that includes PageBodyStyles.axaml.
/// </summary>
public sealed partial class TableColumn : StyledElement
{
    /// <summary>The name in the strip: words, or a control, such as an icon with words. A table where no column has one keeps its own header.</summary>
    [GeneratedStyledProperty]
    public partial object? Header { get; set; }

    /// <summary>
    /// A number, <c>*</c> for the room that is left, or <c>Auto</c> for the widest cell of all rows. A column whose cells
    /// change while they show takes a number, because the others would move with it. The 16 before a cell are part of its column.
    /// </summary>
    [GeneratedStyledProperty]
    public partial GridLength Width { get; set; }

    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool IsVisible { get; set; }

    /// <summary>Whether this first column holds the picture of a row. What the row says below its cells then starts after the picture.</summary>
    public bool IsPicture { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (Parent is not Table table)
            return;
        if (change.Property == HeaderProperty)
            table.FillNames();
        else if (change.Property == WidthProperty)
            table.FillColumns();
        else if (change.Property == IsVisibleProperty)
            table.ShowColumns();
    }
}
