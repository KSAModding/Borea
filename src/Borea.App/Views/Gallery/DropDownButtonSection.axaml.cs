using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class DropDownButtonSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:DropDownButton Header="{Binding Localization.DiscoverSortBy}" Content="{Binding LibrarySortText}">
            <ui:DropDownButton.Flyout>
                <MenuFlyout Placement="BottomEdgeAlignedLeft">
                    <MenuItem Classes="small" Header="{Binding Localization.LibrarySortName}" Command="{Binding SelectLibrarySortCommand}" />
                    …
                </MenuFlyout>
            </ui:DropDownButton.Flyout>
        </ui:DropDownButton>
        """;

    public DropDownButtonSection()
    {
        InitializeComponent();
    }
}
