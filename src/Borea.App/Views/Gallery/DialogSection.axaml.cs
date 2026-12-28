using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class DialogSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Dialog Title="{Binding Localization.ModalDeleteInstanceTitle}"
                   CloseCommand="{Binding CancelDeleteModalCommand}" CloseText="{Binding Localization.ModalClose}">
            <TextBlock Classes="body-md" Text="{Binding DeleteModalText}" TextWrapping="Wrap" />
            <ui:Dialog.Footer>
                <ui:ButtonGroup>
                    <Button Classes="secondary large" Content="{Binding Localization.LibraryCancel}" Command="{Binding CancelDeleteModalCommand}" />
                    <Button Classes="danger large" Content="{Binding Localization.LibraryDelete}" Command="{Binding ConfirmDeleteModalCommand}" />
                </ui:ButtonGroup>
            </ui:Dialog.Footer>
        </ui:Dialog>
        """;

    public DialogSection()
    {
        InitializeComponent();
    }
}
