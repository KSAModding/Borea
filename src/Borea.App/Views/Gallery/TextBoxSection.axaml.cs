using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TextBoxSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <TextBox Text="{Binding Name}" PlaceholderText="{Binding Localization.LibraryNewInstancePlaceholder}" />
        <TextBox Classes="small" Text="{Binding SourceText}" />
        <TextBox Text="{Binding Id}" IsReadOnly="{Binding HasFixedId}" />
        """;

    public TextBoxSection()
    {
        InitializeComponent();
    }
}
