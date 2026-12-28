using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class MultiSelectSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:MultiSelect Classes="small" Classes.empty="{Binding !SelectedLicenses.Count}" Content="{Binding LicenseFilterText}"
                        AutomationProperties.Name="{Binding Localization.DiscoverLicenseExact}">
            <ui:MultiSelect.Flyout>
                <Flyout Placement="BottomEdgeAlignedLeft">…</Flyout>
            </ui:MultiSelect.Flyout>
        </ui:MultiSelect>
        """;

    public MultiSelectSection()
    {
        InitializeComponent();
    }
}
