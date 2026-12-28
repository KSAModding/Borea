using Avalonia.Animation.Easings;
using Avalonia.Controls;

namespace Borea.UI;

/// <summary>The motion tokens, for motion that code runs instead of a transition in a style.</summary>
public static class Motion
{
    /// <summary>Motion.Fast, the speed of quick motion, as the resources around <paramref name="control"/> give it.</summary>
    public static TimeSpan Fast(Control control) => Token<TimeSpan>(control, "Motion.Fast");

    /// <summary>Motion.Slow, the speed of something that people waited for.</summary>
    public static TimeSpan Slow(Control control) => Token<TimeSpan>(control, "Motion.Slow");

    /// <summary>Motion.Pulse, the time of one round of a loading pulse.</summary>
    public static TimeSpan Pulse(Control control) => Token<TimeSpan>(control, "Motion.Pulse");

    /// <summary>Motion.Easing, the curve of a fade.</summary>
    public static Easing Easing(Control control) => Token<Easing>(control, "Motion.Easing");

    private static T Token<T>(Control control, string key) =>
        control.FindResource(key) is T token
            ? token
            : throw new InvalidOperationException($"No {key} in the resources around this control; BoreaTheme defines it.");
}
