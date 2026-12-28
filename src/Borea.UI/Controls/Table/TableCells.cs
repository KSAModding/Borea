using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace Borea.UI;

/// <summary>The names or one row of a <see cref="Table"/>: a grid that takes its columns from the table.</summary>
internal sealed class TableCells : Grid
{
    /// <summary>Where a cell stands in its row, which says how far it keeps from the cells around it.</summary>
    public static readonly AttachedProperty<CellPlace> PlaceProperty = AvaloniaProperty.RegisterAttached<TableCells, Control, CellPlace>("Place");

    private readonly Dictionary<Control, IDisposable> _hidden = [];
    private IReadOnlyList<TableColumn> _columns = [];
    private IReadOnlyList<Control> _cells = [];

    public TableCells()
    {
        // the cells, the second line of a folded row, and what the row says below them
        RowDefinitions = new RowDefinitions("*,Auto,Auto");
        ColumnDefinitions = new ColumnDefinitions("*");
    }

    public enum CellPlace
    {
        Next,
        First,
        Below,
        FirstBelow,
    }

    /// <summary>Whether these are the names of the columns. A folded table names only its main column.</summary>
    public bool AreNames { get; init; }

    /// <summary>What the row says below its cells.</summary>
    public TableDetails? Details { get; init; }

    private bool StartsWithPicture => _columns.Count > 1 && _columns[0].IsPicture;

    public static CellPlace GetPlace(Control cell) => cell.GetValue(PlaceProperty);

    /// <summary>Puts one cell into each column, in their order. A cell that is alone takes the whole width.</summary>
    public void Fill(Table table, IReadOnlyList<Control> cells)
    {
        foreach (var hidden in _hidden.Values)
            hidden.Dispose();
        _hidden.Clear();
        Children.Clear();
        _columns = cells.Count == 1 ? [] : table.Columns;
        _cells = [.. cells.Take(Math.Max(1, _columns.Count))];
        var definitions = new ColumnDefinitions();
        for (var index = 0; index < _columns.Count; index++)
            definitions.Add(new ColumnDefinition { SharedSizeGroup = _columns[index].Width.IsAuto ? $"{table.ColumnGroup}Column{index}" : null });
        // the room at the end of a folded row, or all of it for a cell that is alone
        definitions.Add(new ColumnDefinition());
        ColumnDefinitions = definitions;
        if (_columns.Count == 0)
            foreach (var cell in _cells)
                cell.SetValue(PlaceProperty, CellPlace.First);
        Children.AddRange(_cells);
        if (Details is { } details)
        {
            SetRow(details, 2);
            SetColumn(details, StartsWithPicture ? 1 : 0);
            SetColumnSpan(details, definitions.Count);
            Children.Add(details);
        }

        Show(table.IsFolded);
    }

    /// <summary>
    /// Gives each column its width, or none while it is hidden. A folded row has its main column, the first with
    /// <c>*</c>, on a line of its own, and the columns after it below, where the last one has the room that is left.
    /// </summary>
    public void Show(bool isFolded)
    {
        var main = isFolded ? _columns.TakeWhile(column => !column.Width.IsStar).Count() : _columns.Count;
        var last = _columns.Count - 1;
        while (last > main && !_columns[last].IsVisible)
            last--;
        var isFirst = true;
        for (var index = 0; index < _columns.Count; index++)
        {
            var column = _columns[index];
            var isBelow = index > main;
            // a hidden column that takes the room that is left still takes it, so the others stay where they are
            ColumnDefinitions[index].Width = index != main && (column.IsVisible || column.Width.IsStar) ? column.Width : new GridLength(0);
            if (index < _cells.Count)
            {
                var cell = _cells[index];
                SetRow(cell, isBelow ? 1 : 0);
                SetColumn(cell, index);
                SetColumnSpan(cell, index == main || (isBelow && index == last) ? ColumnDefinitions.Count - index : 1);
                cell.SetValue(PlaceProperty, (isFirst, isBelow) switch
                {
                    (true, false) => CellPlace.First,
                    (false, false) => CellPlace.Next,
                    (true, true) => CellPlace.FirstBelow,
                    (false, true) => CellPlace.Below,
                });
                Show(cell, column.IsVisible && !(isBelow && AreNames));
            }

            // the main column of a folded row does not count, so the second line starts under it
            if (index != main && column.IsVisible)
                isFirst = false;
        }

        Details?.SetValue(PlaceProperty, StartsWithPicture && _columns[0].IsVisible ? CellPlace.Next : CellPlace.First);
        ColumnDefinitions[^1].Width = main < _columns.Count || _columns.Count == 0 ? GridLength.Star : new GridLength(0);
    }

    /// <summary>Hides a cell whatever its own IsVisible says, and gives that value back when the column shows again.</summary>
    private void Show(Control cell, bool isShown)
    {
        if (isShown && _hidden.Remove(cell, out var hidden))
            hidden.Dispose();
        else if (!isShown && !_hidden.ContainsKey(cell))
            _hidden[cell] = cell.SetValue(IsVisibleProperty, false, BindingPriority.Animation)!;
    }
}

/// <summary>What a row says below its cells, one part under the other.</summary>
internal sealed class TableDetails : StackPanel;

/// <summary>The links and buttons at the end of the strip.</summary>
internal sealed class TableActions : StackPanel;
