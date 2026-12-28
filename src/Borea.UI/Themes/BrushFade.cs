using Avalonia.Animation;
using Avalonia.Media;

namespace Borea.UI;

/// <summary>
/// A brush transition that counts the transparency of each color in, so a fade from or to nothing does not pass
/// through a color of its own.
/// </summary>
public class BrushFade : InterpolatingTransitionBase<IBrush?>
{
    protected override IBrush? Interpolate(double progress, IBrush? fromValue, IBrush? toValue) =>
        BrushMix.Mix(fromValue, toValue, progress);
}
