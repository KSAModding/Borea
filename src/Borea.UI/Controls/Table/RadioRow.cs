using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Borea.UI;

/// <summary>
/// The strip above a row of a list with the class <c>radio-rows</c>. It names the group that starts with the row, so
/// a screen sets it on the first row of each group.
/// </summary>
public static class RadioRow
{
    /// <summary>What the strip holds: words, or data that <see cref="HeaderTemplateProperty"/> shows. Without it the row has no strip.</summary>
    public static readonly AttachedProperty<object?> HeaderProperty =
        AvaloniaProperty.RegisterAttached<ListBoxItem, object?>("Header", typeof(RadioRow));

    public static readonly AttachedProperty<IDataTemplate?> HeaderTemplateProperty =
        AvaloniaProperty.RegisterAttached<ListBoxItem, IDataTemplate?>("HeaderTemplate", typeof(RadioRow));

    public static object? GetHeader(ListBoxItem row) => row.GetValue(HeaderProperty);

    public static void SetHeader(ListBoxItem row, object? value) => row.SetValue(HeaderProperty, value);

    public static IDataTemplate? GetHeaderTemplate(ListBoxItem row) => row.GetValue(HeaderTemplateProperty);

    public static void SetHeaderTemplate(ListBoxItem row, IDataTemplate? value) => row.SetValue(HeaderTemplateProperty, value);
}
