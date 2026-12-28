using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class FieldSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Field Header="{Binding Localization.ListingAuthors}" Description="{Binding Localization.ListingAuthorsHint}">
            <TextBox Text="{Binding Authors}" />
        </ui:Field>
        <ui:Field Header="{Binding Localization.ShareOneSentence}" Description="{Binding Localization.ShareOneSentenceHint}" Error="{Binding SentenceError}" Count="{Binding SentenceCount}">
            <TextBox Text="{Binding Abstract}" />
        </ui:Field>
        <ui:Field Description="{Binding Localization.StewardAmendReasonHint}" Error="{Binding InvalidReasonText}">
            <TextBox Text="{Binding Reason}" AutomationProperties.Name="{Binding Localization.StewardReason}" />
        </ui:Field>
        """;

    public FieldSection()
    {
        InitializeComponent();
    }
}
