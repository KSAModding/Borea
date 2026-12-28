using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class RadioButtonSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <RadioButton Content="{Binding Name}" GroupName="Loader" IsChecked="{Binding IsChosen}" />
        """;

    public RadioButtonSection()
    {
        InitializeComponent();
    }
}
