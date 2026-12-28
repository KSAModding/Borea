using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Borea.UI;

/// <summary>
/// A box of rows with a strip at its top. <see cref="HeaderedContentControl.Header"/> is the strip: words, or what a
/// screen writes there, with a <see cref="Description"/> under it and <see cref="Actions"/> at its end. The content is
/// the rows, each a <see cref="TableRow"/>. Without a header the box has no strip. A table whose rows line up says its
/// <see cref="Columns"/>. The names of the columns, when they have some, are then the strip.
/// The class <c>fold-narrow</c> folds each row into two lines on a narrow page that includes PageBodyStyles.axaml: the
/// first column with <c>*</c>, and below it the columns after it.
/// </summary>
[PseudoClasses(NamedColumns)]
[TemplatePart("PART_ColumnNames", typeof(Panel))]
[TemplatePart("PART_Actions", typeof(Panel))]
public sealed partial class Table : HeaderedContentControl
{
    private const string NamedColumns = ":named-columns";

    private readonly HashSet<TableRow> _rows = [];
    private readonly TableCells _names = new() { AreNames = true };
    private readonly TableActions _actions = new();

    public Table()
    {
        Columns.CollectionChanged += (_, _) =>
        {
            // before the columns come and go, because a column that does so shows or hides
            FillColumns();
            LogicalChildren.RemoveAll(LogicalChildren.OfType<TableColumn>().Except(Columns).ToList());
            LogicalChildren.AddRange(Columns.Except(LogicalChildren.OfType<TableColumn>()).ToList());
        };
    }

    public AvaloniaList<TableColumn> Columns { get; } = [];

    /// <summary>A line under the header that says what the rows are.</summary>
    [GeneratedStyledProperty]
    public partial string? Description { get; set; }

    /// <summary>The links and buttons at the end of the strip, in reading order.</summary>
    public Avalonia.Controls.Controls Actions => _actions.Children;

    /// <summary>
    /// Tables with the same group keep their <c>Auto</c> columns equally wide. It is a word, and a parent of all of them sets
    /// <c>Grid.IsSharedSizeScope</c>. They hide the same columns, because a column hidden in one takes no room in the others.
    /// </summary>
    [GeneratedStyledProperty]
    public partial string? ColumnGroup { get; set; }

    /// <summary>Whether each row stands on two lines. The class <c>fold-narrow</c> sets it.</summary>
    [GeneratedStyledProperty]
    public partial bool IsFolded { get; set; }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        Place(_names, "PART_ColumnNames");
        Place(_actions, "PART_Actions");

        void Place(Control part, string name)
        {
            (part.Parent as Panel)?.Children.Remove(part);
            e.NameScope.Find<Panel>(name)?.Children.Add(part);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColumnGroupProperty)
            FillColumns();
        else if (change.Property == IsFoldedProperty)
            ShowColumns();
    }

    internal void Add(TableRow row)
    {
        _rows.Add(row);
        row.Cells.Fill(this, row.Children);
    }

    internal void Remove(TableRow row) => _rows.Remove(row);

    internal void FillColumns()
    {
        // the names and the rows keep an Auto column equally wide, in this table or in all of its group
        Grid.SetIsSharedSizeScope(this, Columns.Count > 0 && ColumnGroup is null);
        FillNames();
        foreach (var row in _rows)
            row.Cells.Fill(this, row.Children);
    }

    internal void FillNames()
    {
        PseudoClasses.Set(NamedColumns, Columns.Any(column => column.Header is not null));
        _names.Fill(this, Columns.Select(column => column.Header as Control ?? new TextBlock
        {
            Classes = { "body-md", "secondary" },
            Text = column.Header?.ToString(),
            TextTrimming = TextTrimming.CharacterEllipsis,
        }).ToList());
    }

    /// <summary>Shows, hides and folds columns without new cells, because a page does it while the window changes its size.</summary>
    internal void ShowColumns()
    {
        _names.Show(IsFolded);
        foreach (var row in _rows)
            row.Cells.Show(IsFolded);
    }
}
