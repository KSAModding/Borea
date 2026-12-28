using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ExpanderSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Expander Header="{Binding Localization.ShareTechnicalDetails}" IsExpanded="{Binding ListingEditor.IsShareDetailsOpen}" IsVisible="{Binding ListingEditor.SharePullRequest, Converter={x:Static ObjectConverters.IsNotNull}}">
            <Button Classes="tertiary plain" Content="{Binding Localization.ShareShowRequest}" HorizontalAlignment="Left" Command="{Binding ListingEditor.OpenSharePullRequestCommand}" ToolTip.Tip="{Binding ListingEditor.SharePullRequest}" />
        </Expander>
        """;

    public ExpanderSection()
    {
        InitializeComponent();
    }
}
