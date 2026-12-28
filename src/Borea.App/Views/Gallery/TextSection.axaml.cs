using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TextSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <TextBlock Classes="heading-md" Text="{Binding Name}" />
        <TextBlock Classes="body-sm secondary" Text="{Binding Localization.ModalInstanceExplanation}" TextWrapping="Wrap" />
        <SelectableTextBlock Classes="mono-md secondary" Text="{Binding Version}" />
        <TextBlock Classes="body-md prose" TextWrapping="Wrap"><Run Classes="inline-code" Text="mod.toml" /><Run Classes="inline-link" Text="{Binding Link}" /></TextBlock>
        <Border Classes="quote">
            <TextBlock Classes="body-md prose" Text="{Binding Quote}" TextWrapping="Wrap" />
        </Border>
        """;

    public TextSection()
    {
        InitializeComponent();
    }
}
