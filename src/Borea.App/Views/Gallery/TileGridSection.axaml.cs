using System.Collections.Generic;
using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TileGridSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:TileGrid ItemsSource="{Binding ShownScreenshots}" ItemTemplate="{StaticResource ScreenshotTile}" MinTileWidth="200" Spacing="16" />
        """;

    /// <summary>What the tiles of the examples show.</summary>
    public static readonly IReadOnlyList<object> Tiles = ["Career", "Sandbox", "Test flights", "Moon base", "Race"];

    public TileGridSection()
    {
        InitializeComponent();
    }
}
