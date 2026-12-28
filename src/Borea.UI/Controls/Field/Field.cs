using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;

namespace Borea.UI;

/// <summary>
/// A field with what stands around it: its label above, a hint under the label, and under the field one line with the
/// error that says what is wrong with its value and a count. The field itself is the content: a text field, a select
/// or any other control. The error also goes to the field as an error of Avalonia's own validation, so a text field
/// and a select draw their red line and a screen reader reads the words with the field.
/// </summary>
public sealed partial class Field : ContentControl
{
    /// <summary>The label, above the field. It names the field for a screen reader too.</summary>
    [GeneratedStyledProperty]
    public partial string? Header { get; set; }

    /// <summary>The hint, under the label: what to type, or what the value is for.</summary>
    [GeneratedStyledProperty]
    public partial string? Description { get; set; }

    /// <summary>What is wrong with the value, or null or empty when nothing is.</summary>
    [GeneratedStyledProperty]
    public partial string? Error { get; set; }

    /// <summary>
    /// How much of a limit the value takes, such as "74 of 280", under the field at the right. The screen counts,
    /// as it also decides when the value is too long and sets the error.
    /// </summary>
    [GeneratedStyledProperty]
    public partial string? Count { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ErrorProperty)
            ShowError();
        // as weak as a style, so a name that a screen gives wins
        else if (change.Property == ContentProperty && Content is Control field)
            field.Bind(AutomationProperties.NameProperty, this.GetObservable(HeaderProperty), BindingPriority.Style);
    }

    /// <summary>
    /// A field whose value is bound clears its error when it gets its first value, also one that was there before, so
    /// the error goes to the field again. An error that was set before the field was there goes to it here too.
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (!string.IsNullOrEmpty(Error))
            ShowError();
    }

    private void ShowError()
    {
        if (Content is not Control field)
            return;
        if (string.IsNullOrEmpty(Error))
            DataValidationErrors.ClearErrors(field);
        else
            DataValidationErrors.SetErrors(field, [Error]);
    }
}
