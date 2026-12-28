using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ThumbnailSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Border Classes="thumbnail small">
            <views:ListingImageView Image="{Binding Icon}">
                <ui:Icon Kind="PuzzlePiece" />
            </views:ListingImageView>
        </Border>
        """;

    public ThumbnailSection()
    {
        InitializeComponent();
    }
}
