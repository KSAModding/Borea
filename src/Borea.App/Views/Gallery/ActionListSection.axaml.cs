using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ActionListSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:ActionList Header="{Binding Localization.HelpAsk}">
            <ui:ActionRow Text="{Binding Localization.AboutDiscord}" IsLink="True"
                          Command="{Binding OpenAboutLinkCommand}" CommandParameter="{x:Static vm:MainViewModel.DiscordUrl}" />
            <ui:ActionRow Text="{Binding Localization.HelpForums}" IsLink="True"
                          Command="{Binding OpenAboutLinkCommand}" CommandParameter="{x:Static vm:MainViewModel.ForumsUrl}" />
        </ui:ActionList>

        <ui:ActionList Header="{Binding Localization.DiscoverOperatingSystem}" ItemsSource="{Binding OsOptions}">
            <ui:ActionList.ItemTemplate>
                <DataTemplate x:DataType="vm:DiscoverChoice">
                    <ui:ActionRow Text="{Binding Value}" IsSelected="{Binding IsSelected}"
                                  Command="{Binding $parent[Window].((vm:MainViewModel)DataContext).SelectOsCommand}" CommandParameter="{Binding Value}" />
                </DataTemplate>
            </ui:ActionList.ItemTemplate>
        </ui:ActionList>
        """;

    public ActionListSection()
    {
        InitializeComponent();
    }
}
