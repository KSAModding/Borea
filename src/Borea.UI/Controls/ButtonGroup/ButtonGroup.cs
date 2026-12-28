using Avalonia.Controls;

namespace Borea.UI;

/// <summary>
/// The buttons that end a dialog or a form, at the right and 8 apart, in reading order: Cancel first, the main button
/// last. A row that does not fit wraps, and every line keeps the right edge, so the main button stays at the right
/// end of the last line. A hidden button takes no place and no gap. The group only places its buttons: each button
/// writes its own look and size.
/// </summary>
public sealed class ButtonGroup : WrapPanel
{
    static ButtonGroup()
    {
        ItemSpacingProperty.OverrideDefaultValue<ButtonGroup>(8);
        LineSpacingProperty.OverrideDefaultValue<ButtonGroup>(8);
        ItemsAlignmentProperty.OverrideDefaultValue<ButtonGroup>(WrapPanelItemsAlignment.End);
    }
}
