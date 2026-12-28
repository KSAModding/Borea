using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class SegmentedInputSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:SegmentedInput>
            <Button Classes="segment" Classes.active="{Binding IsVehicle}" Content="{Binding Localization.ContentTypeVehicle}" Command="{Binding ShowVehiclesCommand}" />
            <Button Classes="segment" Classes.active="{Binding IsSave}" Content="{Binding Localization.ContentTypeSave}" Command="{Binding ShowSavesCommand}" />
        </ui:SegmentedInput>
        """;

    public SegmentedInputSection()
    {
        InitializeComponent();
    }
}
