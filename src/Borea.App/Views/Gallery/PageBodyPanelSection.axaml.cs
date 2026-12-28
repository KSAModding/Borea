using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class PageBodyPanelSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Grid>
            <ScrollViewer>
                <ui:PageBodyPanel HasSidePanel="True">
                    <TextBlock Classes="heading-lg" Text="{Binding Localization.NavigationDiscover}" />
                    <ui:RowList ItemsSource="{Binding DiscoverItems}" ItemTemplate="{StaticResource DiscoverRow}" />
                </ui:PageBodyPanel>
            </ScrollViewer>
            <Border Classes="side-panel">
                <ScrollViewer>
                    <StackPanel Spacing="16" Margin="24">
                        <ui:ActionList Header="{Binding Localization.DiscoverOperatingSystem}" ItemsSource="{Binding OsOptions}" />
                    </StackPanel>
                </ScrollViewer>
            </Border>
        </Grid>
        """;

    public PageBodyPanelSection()
    {
        InitializeComponent();
    }
}
