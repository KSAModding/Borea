using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class MenuFlyoutSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Button Classes="icon" AutomationProperties.Name="{Binding Localization.LibraryMoreActions}">
            <Button.Flyout>
                <MenuFlyout Placement="BottomEdgeAlignedRight">
                    <MenuItem Header="{Binding Localization.LibraryOpenFolder}" Command="{Binding OpenFolderCommand}" />
                    <MenuItem Header="{Binding Localization.InstanceKeepGameBuild}" Command="{Binding BeginKeepGameBuildCommand}"
                              ToolTip.Tip="{Binding GameFolderKeepRefusalText}" />
                    <Separator />
                    <MenuItem Classes="danger" Header="{Binding Localization.LibraryDelete}" Command="{Binding BeginDeleteCommand}" />
                </MenuFlyout>
            </Button.Flyout>
            <ui:Icon Kind="DotsThreeVertical" Weight="Bold" />
        </Button>
        """;

    public MenuFlyoutSection()
    {
        InitializeComponent();
    }
}
