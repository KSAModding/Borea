using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class BusyIndicatorSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:BusyIndicator Text="{Binding Localization.StewardChecking}" IsVisible="{Binding IsChecking}" />
        """;

    public BusyIndicatorSection()
    {
        InitializeComponent();
    }
}
