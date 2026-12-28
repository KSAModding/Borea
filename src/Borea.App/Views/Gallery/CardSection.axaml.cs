using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class CardSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Border Classes="card">
            <TextBlock Classes="heading-md" Text="{Binding Localization.StewardStatisticsCurrentBuild}" />
        </Border>

        <Border Classes="card">
            <Border Classes="card inset">
                <TextBlock Classes="heading-sm" Text="{Binding ModName}" />
            </Border>
        </Border>

        <Button Classes="card row" Command="{Binding OpenCommand}" AutomationProperties.Name="{Binding Name}">
            <TextBlock Classes="heading-md" Text="{Binding Name}" />
        </Button>
        """;

    public CardSection()
    {
        InitializeComponent();
    }
}
