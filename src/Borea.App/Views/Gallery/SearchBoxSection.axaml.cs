using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class SearchBoxSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:SearchBox Classes="small" Text="{Binding Query}" PlaceholderText="{Binding Localization.DiscoverSearchPlaceholder}" ClearText="{Binding Localization.SearchClear}" />
        <ui:SearchBox Classes="round" Text="{Binding SearchText}" PlaceholderText="{Binding Localization.DiscoverSearchPlaceholder}" ClearText="{Binding Localization.SearchClear}" />
        """;

    public SearchBoxSection()
    {
        InitializeComponent();
    }
}
