using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ToastSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Toast Classes.positive="{Binding IsFinished}" Classes.danger="{Binding IsFailed}"
                  Title="{Binding Message}" Message="{Binding Detail}"
                  CloseCommand="{Binding CloseCommand}" CloseText="{Binding Localization.ModalClose}">
            <Button Classes="secondary" Content="{Binding Localization.LaunchShowDetails}"
                    Command="{Binding ShowDetailsCommand}" IsVisible="{Binding CanShowDetails}" />
        </ui:Toast>
        """;

    public ToastSection()
    {
        InitializeComponent();
    }
}
