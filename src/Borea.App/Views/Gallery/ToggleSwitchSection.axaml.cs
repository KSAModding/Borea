using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ToggleSwitchSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ToggleSwitch Content="{Binding Localization.SettingsFetchAnnouncements}" IsChecked="{Binding FetchAnnouncements}" Width="340" />
        <ToggleSwitch Classes="heading-sm" Content="{Binding Localization.DiscoverHideInstalled}" IsChecked="{Binding HideInstalled}" HorizontalAlignment="Stretch" />
        """;

    public ToggleSwitchSection()
    {
        InitializeComponent();
    }
}
