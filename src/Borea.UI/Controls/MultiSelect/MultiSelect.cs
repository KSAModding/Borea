namespace Borea.UI;

/// <summary>
/// A select for several values at once: the box of a select with its caret, which opens whatever the screen writes. It
/// is Avalonia's own drop-down button, so the words in the box are Content and what it opens is Flyout. The screen
/// keeps which values are chosen and says so in the words.
/// </summary>
public sealed class MultiSelect : Avalonia.Controls.DropDownButton;
