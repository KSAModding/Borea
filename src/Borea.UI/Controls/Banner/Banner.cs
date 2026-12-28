using System.Windows.Input;
using Avalonia;

namespace Borea.UI;

/// <summary>
/// A message that stays on a page while its cause lasts: an icon, a title, a message, the actions that answer it and
/// a close button. With no class it is neutral; <c>warning</c> and <c>danger</c> give it that status's colors and
/// the warning triangle. <c>compact</c> is the small one, without an icon, for a dialog, a card or a row. The screen
/// writes the actions as buttons, each with its own look and command; they stand beside the words, or under them when
/// they would take more than a third of the room inside the banner. The screen also decides when the banner shows, with
/// <c>IsVisible</c>. Its AutomationProperties.LiveSetting reaches the message, so a screen reader can say it when it
/// changes.
/// </summary>
public sealed partial class Banner : ActionsControl
{
    /// <summary>The bold line above the message.</summary>
    [GeneratedStyledProperty]
    public partial string? Title { get; set; }

    /// <summary>The words of the banner, which wrap and can be selected and copied.</summary>
    [GeneratedStyledProperty]
    public partial string? Message { get; set; }

    /// <summary>The icon before the words. The status sets it, and <c>compact</c> has none.</summary>
    [GeneratedStyledProperty]
    public partial IconKind? Icon { get; set; }

    /// <summary>What the close button runs. Without it the banner has no close button.</summary>
    [GeneratedStyledProperty]
    public partial ICommand? CloseCommand { get; set; }

    /// <summary>The name of the close button, for its tooltip and for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? CloseText { get; set; }
}
