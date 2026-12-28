using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

public sealed class TileGridTests
{
    /// <summary>The tiles of a row end at the right edge at every width, so none loses its line there. They stay the space apart.</summary>
    [Theory]
    [InlineData(640, 3)]
    [InlineData(860, 4)]
    [InlineData(1072, 5)]
    [InlineData(1073, 5)]
    public async Task TheTilesOfARow_EndAtTheRightEdge(double width, int columns)
    {
        var row = await HeadlessApp.RunAsync(() =>
        {
            var grid = new TileGrid
            {
                Width = width,
                ItemsSource = Enumerable.Range(0, columns).Cast<object>().ToList(),
                ItemTemplate = new FuncDataTemplate<object>((_, _) => new Border { Classes = { "tile" }, Height = 50 }),
            };
            return ThemedWindow.Read(grid, _ => grid.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("tile"))
                .Select(tile => new Rect(tile.TranslatePoint(default, grid)!.Value, tile.Bounds.Size)).ToList());
        });

        Assert.Equal(columns, row.Count);
        Assert.Equal(0, row[0].Left);
        Assert.Equal(width, row[^1].Right);
        Assert.All(row.Zip(row.Skip(1)), pair => Assert.InRange(pair.Second.Left - pair.First.Right, 15, 17));
        Assert.All(row, tile => Assert.True(tile.Width >= 200, $"a tile is {tile.Width} wide"));
    }
}
