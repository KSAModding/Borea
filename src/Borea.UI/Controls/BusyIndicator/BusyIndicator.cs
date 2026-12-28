using Avalonia;
using Avalonia.Controls.Primitives;

namespace Borea.UI;

/// <summary>
/// Work under way, in a line: the moving bar and the words that say what is happening, wrapping beside it.
/// It shows while the place that holds it shows it. Its AutomationProperties.LiveSetting reaches the words,
/// so a screen reader can say them when they change.
/// </summary>
public sealed partial class BusyIndicator : TemplatedControl
{
    /// <summary>The words beside the bar.</summary>
    [GeneratedStyledProperty]
    public partial string? Text { get; set; }
}
