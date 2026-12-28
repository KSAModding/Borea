using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ProgressBarSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ProgressBar Width="96" Value="{Binding Progress}" Maximum="100" />
        <ProgressBar Width="38" IsIndeterminate="True" />
        <ProgressBar Classes="small" Width="32" Value="{Binding Progress}" />
        """;

    public ProgressBarSection()
    {
        InitializeComponent();
    }
}
