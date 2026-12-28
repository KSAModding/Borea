using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TableSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Table Header="{Binding Localization.UpdateAllRecordedHeading}" IsVisible="{Binding !!UpdateAll.RecordedChanges.Count, FallbackValue={x:False}}">
            <ui:Table.Columns>
                <ui:TableColumn Width="*" />
                <ui:TableColumn />
                <ui:TableColumn />
                <ui:TableColumn />
            </ui:Table.Columns>
            <ItemsControl ItemsSource="{Binding UpdateAll.RecordedChanges}" ItemTemplate="{StaticResource UpdateChangeRow}" />
        </ui:Table>

        <ui:Table Header="{Binding Localization.BackupsTitle}">
            <ui:Table.Columns>
                <ui:TableColumn IsPicture="True" />
                <ui:TableColumn Width="*" />
                <ui:TableColumn />
                <ui:TableColumn />
            </ui:Table.Columns>
            <ItemsControl ItemsSource="{Binding BackupItems}" ItemTemplate="{StaticResource BackupRow}" />
        </ui:Table>

        <ui:TableRow IsVisible="{Binding ShowNoBackups}">
            <TextBlock Classes="body-md muted" Text="{Binding Localization.BackupsEmpty}" TextWrapping="Wrap" />
        </ui:TableRow>

        <ui:Table>
            <ListBox Classes="radio-rows" ItemsSource="{Binding Rows}" SelectedItem="{Binding SelectedRow}" ItemTemplate="{StaticResource ChooseRow}"
                     AutomationProperties.Name="{Binding HeadingText}">
                <ListBox.Styles>
                    <Style Selector="ListBoxItem" x:DataType="vm:ShareChooseRow">
                        <Setter Property="ui:RadioRow.Header" Value="{Binding InstanceName}" />
                    </Style>
                </ListBox.Styles>
            </ListBox>
        </ui:Table>
        """;

    public TableSection()
    {
        InitializeComponent();
    }
}
