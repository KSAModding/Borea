using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;

namespace Borea.UI;

/// <summary>
/// How far work has come, as a ring that closes clockwise around an arrow on a sunken disc, for a place where a bar has no
/// room. The class <c>muted</c> turns the ring and its arrow grey, for work that waits or is paused, and <c>large</c> makes it as big
/// as an add button.
/// </summary>
public sealed partial class ProgressRing : TemplatedControl
{
    /// <summary>How much of the circle a value closes, in degrees.</summary>
    public static FuncValueConverter<double, double> Sweep { get; } = new(value => Math.Clamp(value, 0, 100) * 3.6);

    /// <summary>How far the work has come, from 0 to 100.</summary>
    [GeneratedStyledProperty]
    public partial double Value { get; set; }

    /// <summary>True for work whose end is not known: a part of the ring turns instead of closing.</summary>
    [GeneratedStyledProperty]
    public partial bool IsIndeterminate { get; set; }
}
