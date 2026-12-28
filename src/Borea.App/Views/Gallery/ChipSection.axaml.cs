using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ChipSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Chip Text="{Binding Version}" />
        <ui:Chip Classes="positive" Text="{Binding Localization.DiscoverInstalled}" ToolTip.Tip="{Binding InstalledInText}" />
        <ui:Chip Classes.positive="{Binding IsInstalled}" Classes.danger="{Binding IsConflicting}" Text="{Binding StateText}" />
        <ui:Chip Icon="PushPin" Text="{Binding Localization.PackMemberPinned}" ToolTip.Tip="{Binding PinnedInInstanceText}" />
        """;

    public ChipSection()
    {
        InitializeComponent();
    }
}
