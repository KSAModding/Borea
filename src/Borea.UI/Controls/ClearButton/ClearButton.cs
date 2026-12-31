using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;

namespace Borea.UI;

/// <summary>
/// The circled x inside a field that empties it. A search box and a multi-select bring their own, and a
/// <see cref="ComboBox"/> shows one while a value is chosen when it has a <see cref="TextProperty"/>.
/// </summary>
public sealed class ClearButton : Button
{
    /// <summary>What the x is called, as its tooltip and for a screen reader.</summary>
    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<ClearButton, Control, string?>("Text");

    public ClearButton()
    {
        Name = "PART_ClearButton";
        Content = new Icon { Kind = IconKind.XCircle, Weight = IconWeight.Fill, Size = 16 };
        Width = 24;
        Height = 24;

        // the x never takes the focus, so the press on it goes to the field
        Focusable = false;
        Classes.Add("icon");
        Bind(ToolTip.TipProperty, this.GetObservable(TextProperty));
        Bind(AutomationProperties.NameProperty, this.GetObservable(TextProperty));
    }

    public static string? GetText(Control control) => control.GetValue(TextProperty);

    public static void SetText(Control control, string? value) => control.SetValue(TextProperty, value);

    protected override Type StyleKeyOverride => typeof(Button);
}
