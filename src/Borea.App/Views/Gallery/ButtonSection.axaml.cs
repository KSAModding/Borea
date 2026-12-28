using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ButtonSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Button Classes="primary large" Content="{Binding Localization.InstancePlay}" Command="{Binding PlayCommand}" />
        <Button Classes="secondary" Content="{Binding Localization.LibraryCancel}" Command="{Binding CancelCommand}" />
        <Button Classes="tertiary" Content="{Binding Localization.LibraryOpenFolder}" Command="{Binding OpenFolderCommand}" />
        <Button Classes="icon" Command="{Binding CloseCommand}" AutomationProperties.Name="{Binding Localization.ModalClose}">
            <ui:Icon Kind="X" />
        </Button>
        <Button Classes="tertiary" TextBlock.TextWrapping="Wrap" Content="{Binding Title}" Command="{Binding OpenCommand}" />
        """;

    public ButtonSection()
    {
        InitializeComponent();
    }
}
