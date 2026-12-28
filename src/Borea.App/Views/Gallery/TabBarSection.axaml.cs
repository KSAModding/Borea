using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TabBarSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:TabBar Margin="0,32,0,0">
            <Button Classes="tab" Classes.active="{Binding IsDescriptionTab}" Content="{Binding Localization.ContentTabDescription}"
                    Command="{Binding ShowContentDescriptionCommand}" />
            <Button Classes="tab" Classes.active="{Binding IsDependenciesTab}" Content="{Binding ContentDependenciesTabText}"
                    Command="{Binding ShowContentDependenciesCommand}" IsVisible="{Binding HasContentDependenciesTab}" />
            <Button Classes="tab" Classes.active="{Binding IsVersionsTab}" Content="{Binding Localization.ContentTabVersions}"
                    Command="{Binding ShowContentVersionsCommand}" />
        </ui:TabBar>
        """;

    public TabBarSection()
    {
        InitializeComponent();
    }
}
