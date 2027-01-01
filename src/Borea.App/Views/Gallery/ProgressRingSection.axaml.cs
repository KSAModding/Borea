using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ProgressRingSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:ProgressRing Value="{Binding Progress}" IsIndeterminate="{Binding IsPreparing}" />
        <ui:ProgressRing Classes="large" Value="{Binding Progress}" />
        <ui:ProgressRing Classes="muted" />
        <ui:ProgressRing Classes="muted" Value="{Binding Progress}" />
        """;

    public ProgressRingSection()
    {
        InitializeComponent();
    }
}
