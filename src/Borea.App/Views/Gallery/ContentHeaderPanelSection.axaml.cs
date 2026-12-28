using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ContentHeaderPanelSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:ContentHeaderPanel Margin="0,24,0,0">
            <Border Classes="thumbnail xlarge">
                <views:ListingImageView Image="{Binding SelectedPack.Icon}">
                    <ui:Icon Kind="Cube" />
                </views:ListingImageView>
            </Border>
            <StackPanel Spacing="4">
                <SelectableTextBlock Classes="heading-lg" Text="{Binding SelectedPack.Name}" TextWrapping="Wrap" />
                <SelectableTextBlock Classes="body-md secondary" Text="{Binding SelectedPack.Abstract}" TextWrapping="Wrap" />
            </StackPanel>
            <WrapPanel ItemSpacing="8" LineSpacing="8" VerticalAlignment="Top">
                <Button Classes="primary large" Command="{Binding SelectedPack.InstallCommand}">
                    <ui:IconText Icon="Plus" IconWeight="Bold" Text="{Binding Localization.ContentAdd}" />
                </Button>
            </WrapPanel>
            <SelectableTextBlock Classes="mono-md secondary" Text="{Binding SelectedPack.Version}" Margin="0,16,0,0" />
        </ui:ContentHeaderPanel>
        """;

    public ContentHeaderPanelSection()
    {
        InitializeComponent();
    }
}
