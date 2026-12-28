using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ConfirmationFlyoutSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Button Classes="tertiary" Content="{Binding Localization.LibraryDelete}">
            <Button.Flyout>
                <ui:ConfirmationFlyout Text="{Binding Localization.BackupDeleteConfirm}">
                    <Button Classes="secondary" Content="{Binding Localization.LibraryCancel}" />
                    <Button Classes="danger" Content="{Binding Localization.LibraryDelete}" Command="{Binding DeleteCommand}" />
                </ui:ConfirmationFlyout>
            </Button.Flyout>
        </Button>

        <ToggleSwitch IsChecked="{Binding IsEnabled}" Command="{Binding ToggleEnabledCommand}" AutomationProperties.Name="{Binding Name}"
                      ui:ConfirmationFlyout.IsAsked="{Binding IsConfirmingDisable}">
            <FlyoutBase.AttachedFlyout>
                <ui:ConfirmationFlyout Text="{Binding DisableConfirmText}">
                    <Button Classes="secondary" Content="{Binding Localization.LibraryCancel}" />
                    <Button Classes="danger" Content="{Binding Localization.ContentDisable}" Command="{Binding ConfirmDisableCommand}" />
                </ui:ConfirmationFlyout>
            </FlyoutBase.AttachedFlyout>
        </ToggleSwitch>
        """;

    public ConfirmationFlyoutSection()
    {
        InitializeComponent();
    }
}
