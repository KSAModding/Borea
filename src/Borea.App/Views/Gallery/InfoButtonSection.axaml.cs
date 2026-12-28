using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class InfoButtonSection : UserControl
{
    /// <summary>The line a screen writes, as the page shows it.</summary>
    public const string Markup = """
        <ui:InfoButton Text="{Binding Localization.InstanceLoaderInfo}"
                       AutomationProperties.Name="{Binding Localization.MoreInformation}" />
        """;

    public InfoButtonSection()
    {
        InitializeComponent();
    }
}
