using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class SplitButtonSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:SplitButton Command="{Binding PlayHomeCommand}" IsPrimaryEnabled="{Binding EnableHomeLaunch}">
            <ui:IconText Icon="Play" IconWeight="Fill" Text="{Binding HomeLaunchText}" />
            <ui:SplitButton.Flyout>
                <MenuFlyout Placement="BottomEdgeAlignedRight">
                    <MenuItem Header="{Binding Localization.LaunchActiveInstance}" Command="{Binding PlayActiveInstanceCommand}" />
                    <MenuItem Header="{Binding Localization.LaunchWithoutModLoader}" Command="{Binding PlayWithoutModLoaderCommand}" />
                </MenuFlyout>
            </ui:SplitButton.Flyout>
        </ui:SplitButton>
        """;

    public SplitButtonSection()
    {
        InitializeComponent();
    }
}
