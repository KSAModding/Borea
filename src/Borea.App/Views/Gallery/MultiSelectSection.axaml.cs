using System.Windows.Input;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.Views.Gallery;

public partial class MultiSelectSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:MultiSelect Classes="small" Classes.empty="{Binding !SelectedLicenses.Count}" Content="{Binding LicenseFilterText}"
                        ClearCommand="{Binding ClearLicensesCommand}" ClearText="{Binding Localization.DiscoverLicenseClear}"
                        AutomationProperties.Name="{Binding Localization.DiscoverLicenseExact}">
            <ui:MultiSelect.Flyout>
                <Flyout Placement="BottomEdgeAlignedLeft">…</Flyout>
            </ui:MultiSelect.Flyout>
        </ui:MultiSelect>
        """;

    /// <summary>The command of the example with an x, which has nothing to clear.</summary>
    public static ICommand Clear { get; } = new RelayCommand(() => { });

    public MultiSelectSection()
    {
        InitializeComponent();
    }
}
