using System;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;

namespace Borea.UI;

/// <summary>
/// A quiet button that shows a label, the chosen value and a caret in one line, and opens a menu of the values. It is
/// Avalonia's own drop-down button, so the value is Content and the menu Flyout. It takes the dropdown look of the
/// button itself, draws the caret, and marks the item of the chosen value.
/// </summary>
public sealed partial class DropDownButton : Avalonia.Controls.DropDownButton
{
    /// <summary>The label before the value, in grey and with a colon after it. It names the button for a screen reader too.</summary>
    [GeneratedStyledProperty]
    public partial string? Header { get; set; }

    public DropDownButton()
    {
        Classes.Add("dropdown");
        // as weak as a style, so a name that a screen gives wins
        Bind(AutomationProperties.NameProperty, this.GetObservable(HeaderProperty), BindingPriority.Style);
    }

    /// <summary>The items are one choice out of several, and the one with the same words as the button is chosen.</summary>
    protected override void OnFlyoutOpened()
    {
        base.OnFlyoutOpened();
        if (Flyout is MenuFlyout menu)
            foreach (var item in menu.Items.OfType<MenuItem>())
            {
                item.ToggleType = MenuItemToggleType.Radio;
                item.IsChecked = Equals(item.Header, Content);
            }
    }

    protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Button);
}
