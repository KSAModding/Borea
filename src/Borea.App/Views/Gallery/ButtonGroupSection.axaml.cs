using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ButtonGroupSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:ButtonGroup>
            <Button Classes="secondary large" Content="{Binding Localization.LibraryCancel}" Command="{Binding CancelCommand}" />
            <Button Classes="primary large" Content="{Binding Localization.LibrarySave}" Command="{Binding SaveCommand}" />
        </ui:ButtonGroup>
        """;

    public ButtonGroupSection()
    {
        InitializeComponent();
    }
}
