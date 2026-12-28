using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class SeparatorSection : UserControl
{
    /// <summary>The line a screen writes, as the page shows it.</summary>
    public const string Markup = """
        <Separator />
        """;

    public SeparatorSection()
    {
        InitializeComponent();
    }
}
