using Avalonia;
using Avalonia.Controls.Primitives;

namespace Borea.UI;

/// <summary>
/// A small label that names a thing or says its state: a version, a tag, "Installed", "Untested". Words in the mono
/// font, with an icon before them when it has one. A chip is not clicked; the clickable one is a button with the chip
/// look.
/// </summary>
public sealed partial class Chip : TemplatedControl
{
    /// <summary>The icon before the words, by Phosphor's name; none unless set.</summary>
    [GeneratedStyledProperty]
    public partial IconKind? Icon { get; set; }

    /// <summary>The words.</summary>
    [GeneratedStyledProperty]
    public partial string? Text { get; set; }
}
