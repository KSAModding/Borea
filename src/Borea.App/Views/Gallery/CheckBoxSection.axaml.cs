using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class CheckBoxSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <CheckBox Content="{Binding Localization.StewardAmendOnBehalf}" IsChecked="{Binding OnBehalfOfAuthor}" />
        """;

    public CheckBoxSection()
    {
        InitializeComponent();
    }
}
