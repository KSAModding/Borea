using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TileRowPanelSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ItemsControl ItemsSource="{Binding Items}">
            <ItemsControl.ItemsPanel>
                <ItemsPanelTemplate>
                    <ui:TileRowPanel MinTileSize="171" Spacing="8" MaxRows="2" />
                </ItemsPanelTemplate>
            </ItemsControl.ItemsPanel>
        </ItemsControl>
        """;

    public TileRowPanelSection()
    {
        InitializeComponent();
    }
}
