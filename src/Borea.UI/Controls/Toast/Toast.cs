using System.Windows.Input;
using Avalonia;

namespace Borea.UI;

/// <summary>
/// One toast: what just happened, said once, in a card that floats over the window. An icon, a bold title, a message
/// under it, a close button, and under those the buttons the screen writes, each with its own look and command. The
/// status is a class, <c>positive</c>, <c>warning</c> or <c>danger</c>: it colors the icon and sets which one. Where
/// the toast stands, how long it stays and which one leaves first belong to the screen.
/// </summary>
public sealed partial class Toast : ActionsControl
{
    /// <summary>The bold line: what happened.</summary>
    [GeneratedStyledProperty]
    public partial string? Title { get; set; }

    /// <summary>The grey lines under the title. After three lines they end in "…", and the tooltip gives them whole.</summary>
    [GeneratedStyledProperty]
    public partial string? Message { get; set; }

    /// <summary>The icon before the words. The status sets it.</summary>
    [GeneratedStyledProperty]
    public partial IconKind? Icon { get; set; }

    /// <summary>What the close button runs.</summary>
    [GeneratedStyledProperty]
    public partial ICommand? CloseCommand { get; set; }

    /// <summary>The name of the close button, for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? CloseText { get; set; }
}
