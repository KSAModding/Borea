using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Borea.UI;

/// <summary>
/// The fill a button shows under the pointer or while pressed: a color, most often its words', laid over its own fill, at
/// the share of the state. Over no fill it is that color, see-through, so it shows on any surface.
/// </summary>
internal sealed class LayerConverter : IMultiValueConverter
{
    /// <summary>The share of the color under the pointer.</summary>
    public double Hover { get; set; }

    /// <summary>The share of the color while pressed.</summary>
    public double Pressed { get; set; }

    /// <summary>Takes the fill, the brush laid over it and whether the button is pressed, in that order.</summary>
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        BrushMix.Mix(values[0] as IBrush, values[1] as IBrush, values[2] is true ? Pressed : Hover);
}
