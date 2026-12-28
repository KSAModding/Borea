using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class BreadcrumbSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Breadcrumb BackCommand="{Binding GoBackCommand}" BackText="{Binding Localization.NavigationBack}">
            <ui:Breadcrumb.Actions>
                <ContentControl Content="{Binding}" ContentTemplate="{StaticResource AddingTo}" />
            </ui:Breadcrumb.Actions>
            <ui:Crumb Icon="Compass" Text="{Binding Localization.PageDiscoverHeading}" Command="{Binding SetMainWindowDiscover}" />
            <ui:Crumb Text="{Binding SelectedPack.TypeText}" />
        </ui:Breadcrumb>
        """;

    public BreadcrumbSection()
    {
        InitializeComponent();
    }
}
