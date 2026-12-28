using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Borea.UI;

/// <summary>
/// Lays out tiles in rows of as many as fit at <see cref="MinTileWidth"/>, and shows the rows in a virtualizing list, because Avalonia has
/// no virtualizing wrap panel and the screenshots of a library can be thousands. Only the rows near the window exist, and a row that the
/// list recycles keeps the tiles that <see cref="ItemTemplate"/> built, so only their data moves, as in <see cref="RowList"/>.
/// </summary>
public sealed partial class TileGrid : Decorator
{
    private readonly RowList _rows = new()
    {
        ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel { CacheLength = 2 }),
    };

    private double _width;
    private int _columns;

    public TileGrid()
    {
        Child = _rows;
    }

    [GeneratedStyledProperty]
    public partial IReadOnlyList<object>? ItemsSource { get; set; }

    [GeneratedStyledProperty]
    public partial IDataTemplate? ItemTemplate { get; set; }

    [GeneratedStyledProperty(DefaultValue = 200.0)]
    public partial double MinTileWidth { get; set; }

    /// <summary>The space between two tiles, across and down.</summary>
    [GeneratedStyledProperty(DefaultValue = 16.0)]
    public partial double Spacing { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsSourceProperty)
            ShowRows();
        else if (change.Property == ItemTemplateProperty || change.Property == MinTileWidthProperty || change.Property == SpacingProperty)
            Arrange(_width, force: true);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange(e.NewSize.Width, force: false);
    }

    /// <summary>Builds the rows again when the number of columns changes, which a new width or new settings can cause.</summary>
    private void Arrange(double width, bool force)
    {
        _width = width;
        var columns = width > 0 ? TileRowPanel.Fit(width, MinTileWidth, Spacing).Columns : 0;
        if (columns == _columns && !force)
            return;

        _columns = columns;
        var spacing = Spacing;
        _rows.ItemTemplate = ItemTemplate is { } template && columns > 0
            ? new FuncDataTemplate<TileGridRow>((_, _) => new Row(columns, spacing, template))
            : null;
        ShowRows();
    }

    private void ShowRows()
    {
        _rows.ItemsSource = ItemsSource is { Count: > 0 } items && _columns > 0 && _rows.ItemTemplate is not null
            ? items.Chunk(_columns).Select(tiles => new TileGridRow(tiles)).ToList()
            : null;
    }

    /// <summary>One row of the list, which is a class and not a record, so two rows of the same tiles stay two items.</summary>
    internal sealed class TileGridRow(IReadOnlyList<object> tiles)
    {
        internal IReadOnlyList<object> Tiles => tiles;
    }

    /// <summary>The tiles of one row, each as wide as the others. Their edges sit on device pixels, so a full row ends at the right edge.</summary>
    private sealed class Row : Panel
    {
        private readonly int _columns;
        private readonly double _spacing;
        private readonly IDataTemplate _template;

        internal Row(int columns, double spacing, IDataTemplate template)
        {
            _columns = columns;
            _spacing = spacing;
            _template = template;

            // a virtualizing panel has no spacing, so each row keeps the gap below itself
            Margin = new Thickness(0, 0, 0, spacing);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var tile in Children)
                tile.Measure(new Size(TileWidth(availableSize.Width), availableSize.Height));

            var widest = Children.Select(tile => tile.DesiredSize.Width).DefaultIfEmpty(0).Max();
            return new Size(widest * _columns + _spacing * (_columns - 1), Children.Select(tile => tile.DesiredSize.Height).DefaultIfEmpty(0).Max());
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var width = TileWidth(finalSize.Width);
            for (var index = 0; index < Children.Count; index++)
            {
                var left = index * (width + _spacing);
                var x = TileRowPanel.SnapToPixels(this, left);
                Children[index].Arrange(new Rect(x, 0, TileRowPanel.SnapToPixels(this, left + width) - x, finalSize.Height));
            }

            return finalSize;
        }

        private double TileWidth(double width) => Math.Max(0, (width - _spacing * (_columns - 1)) / _columns);

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            var tiles = (DataContext as TileGridRow)?.Tiles ?? [];
            for (var index = 0; index < _columns; index++)
            {
                var tile = index < tiles.Count ? tiles[index] : null;
                if (index == Children.Count)
                {
                    // the tiles of a row come first, so a row with an empty place has no more tiles after it
                    if (tile is null)
                        return;

                    var built = _template.Build(tile)!;
                    built.DataContext = tile;
                    Children.Add(built);
                    continue;
                }

                Children[index].DataContext = tile;
                Children[index].IsVisible = tile is not null;
            }
        }
    }
}
