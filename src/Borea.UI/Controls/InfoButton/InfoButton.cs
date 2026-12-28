using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Borea.UI;

/// <summary>
/// A "?" button that explains the control next to it. The text shows as a tooltip under the pointer and in a flyout
/// on a click or a key press, where it wraps at 320. It is a button with the info look, which the control takes itself.
/// </summary>
public sealed partial class InfoButton : Button
{
    [GeneratedStyledProperty]
    public partial string? Text { get; set; }

    public InfoButton()
    {
        Classes.Add("info");

        var text = new TextBlock();
        text.Classes.Add("body-md");
        text.MaxWidth = 320;
        text.TextWrapping = TextWrapping.Wrap;
        text.Bind(TextBlock.TextProperty, this.GetObservable(TextProperty));

        // text has nothing to focus, so the focus stays on the button
        var flyout = new Flyout { Content = text, Placement = PlacementMode.BottomEdgeAlignedLeft, ShowMode = FlyoutShowMode.Transient };
        flyout.Opened += (_, _) => ToolTip.SetIsOpen(this, false);
        Flyout = flyout;

        Bind(ToolTip.TipProperty, this.GetObservable(TextProperty));
        Bind(AutomationProperties.HelpTextProperty, this.GetObservable(TextProperty));
    }

    protected override Type StyleKeyOverride => typeof(Button);
}
