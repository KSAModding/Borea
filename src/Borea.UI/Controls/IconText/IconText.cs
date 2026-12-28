using Avalonia;
using Avalonia.Controls.Primitives;

namespace Borea.UI;

/// <summary>
/// An icon before words. As the content of a button: the icon at 16, 6 before the words, level with their capital letters.
/// The icon sits 2 past the control's left edge, so its shape, not the empty space of its box, starts where words would.
/// The words take the size, weight and color of the place that holds them, and the icon takes their color.
/// With the class <c>meta</c> it is a fact about the thing beside it, such as its size or age: small grey mono words,
/// 4 after an icon that is not moved.
/// </summary>
public sealed partial class IconText : TemplatedControl
{
    /// <summary>The icon, by Phosphor's name.</summary>
    [GeneratedStyledProperty]
    public partial IconKind? Icon { get; set; }

    /// <summary>The weight of the icon's lines; Regular unless the icon says otherwise.</summary>
    [GeneratedStyledProperty]
    public partial IconWeight IconWeight { get; set; }

    /// <summary>The words after the icon.</summary>
    [GeneratedStyledProperty]
    public partial string? Text { get; set; }
}
