using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class IconTextSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Button Classes="tertiary" Command="{Binding AddDependencyCommand}">
            <ui:IconText Icon="Plus" Text="{Binding Localization.ListingAddDependency}" />
        </Button>
        <Button Classes="primary large" Command="{Binding PlayCommand}">
            <ui:IconText Icon="Play" IconWeight="Fill" Text="{Binding Localization.InstancePlay}" />
        </Button>

        <ui:IconText Classes="meta" Icon="HardDrive" Text="{Binding SizeText}" ToolTip.Tip="{Binding Localization.ContentSizeOnDisk}" />
        """;

    public IconTextSection()
    {
        InitializeComponent();
    }
}
