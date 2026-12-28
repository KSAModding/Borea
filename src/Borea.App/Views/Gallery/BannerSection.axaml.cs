using System.Windows.Input;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.Views.Gallery;

public partial class BannerSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Banner Message="{Binding ReleaseBannerText}"
                   CloseCommand="{Binding DismissReleaseBannerCommand}" CloseText="{Binding Localization.UpdateDismiss}">
            <Button Classes="tertiary" Content="{Binding Localization.UpdateSeeMore}" Command="{Binding OpenReleaseNotesCommand}" />
        </ui:Banner>

        <ui:Banner Classes="warning" Title="{Binding Localization.GameShapeUntestedTitle}" Message="{Binding GameShapeUntestedText}">
            <Button Classes="tertiary neutral" Content="{Binding Localization.GameShapeReport}" Command="{Binding ReportGameShapeCommand}" />
        </ui:Banner>
        """;

    /// <summary>A command that does nothing, for the examples that need one to show a button.</summary>
    public static ICommand Nothing { get; } = new RelayCommand(() => { });

    public BannerSection()
    {
        InitializeComponent();
    }
}
