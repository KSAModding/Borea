using System.Windows.Input;
using Avalonia;

namespace Borea.UI;

/// <summary>
/// A select for several values at once: the box of a select with its caret, which opens whatever the screen writes. It
/// is Avalonia's own drop-down button, so the words in the box are Content and what it opens is Flyout. The screen
/// keeps which values are chosen and says so in the words. With a <see cref="ClearCommand"/> the box shows a circled x
/// before its caret, but not while it is empty.
/// </summary>
public sealed partial class MultiSelect : Avalonia.Controls.DropDownButton
{
    /// <summary>What a click on the x runs. Without one the box has no x.</summary>
    [GeneratedStyledProperty]
    public partial ICommand? ClearCommand { get; set; }

    /// <summary>What the x is called, as its tooltip and for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? ClearText { get; set; }
}
