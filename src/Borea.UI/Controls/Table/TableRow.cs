using System.Linq;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Metadata;

namespace Borea.UI;

/// <summary>
/// A row of a <see cref="Table"/>. It holds one cell for each of the <see cref="Table.Columns"/>, in their order. A row
/// with a single cell gives it the whole width, such as a message, a form or a link to the whole list.
/// </summary>
public sealed class TableRow : Border
{
    private readonly TableDetails _details = new();
    private Table? _table;

    public TableRow()
    {
        Cells = new TableCells { Details = _details };
        Child = Cells;
    }

    [Content]
    public Avalonia.Controls.Controls Children { get; } = [];

    /// <summary>What shows below the cells, one part under the other, such as a message or a confirmation. It starts after a picture.</summary>
    public Avalonia.Controls.Controls Details => _details.Children;

    internal TableCells Cells { get; }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        _table = this.GetLogicalAncestors().OfType<Table>().FirstOrDefault();
        _table?.Add(this);
    }

    protected override void OnDetachedFromLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        _table?.Remove(this);
        _table = null;
        base.OnDetachedFromLogicalTree(e);
    }
}
