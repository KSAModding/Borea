using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class CodeBlockSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:CodeBlock Content="{Binding ListingEditor.DocumentText}" />

        <ui:CodeBlock IsVisible="{Binding IsChanged}">
            <ItemsControl ItemsSource="{Binding Lines}" ItemTemplate="…" />
        </ui:CodeBlock>
        """;

    /// <summary>A listing file, as the listing page writes it.</summary>
    public const string File = """
        {
          "id": "MeasureTools",
          "name": "Measure Tools",
          "abstract": "Click-to-measure rulers and protractors for the vehicle editor, which place freely or attach to the surface of a part.",
          "license": "MIT"
        }
        """;

    public CodeBlockSection()
    {
        InitializeComponent();
    }
}
