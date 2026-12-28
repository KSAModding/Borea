using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Borea.UI;

/// <summary>Mixes two brushes into one, for a fade between them and for a color laid over another.</summary>
internal static class BrushMix
{
    /// <summary>
    /// The brush a share of the way from one to the other, 0 the first and 1 the second. The transparency of each color
    /// counts in, so a mix with nothing (a null or transparent brush) does not pass through a color of its own: a null
    /// brush counts as the other color with alpha 0. Brushes that are not solid switch at the half-way point.
    /// </summary>
    public static IBrush? Mix(IBrush? from, IBrush? to, double share)
    {
        if (share >= 1)
            return to;
        if (ColorOf(from, to) is not { } first || ColorOf(to, from) is not { } second)
            return share < 0.5 ? from : to;

        var firstAlpha = first.A / 255.0;
        var secondAlpha = second.A / 255.0;
        var alpha = firstAlpha + (secondAlpha - firstAlpha) * share;
        if (alpha <= 0)
            return new ImmutableSolidColorBrush(Color.FromArgb(0, first.R, first.G, first.B));

        byte Channel(byte one, byte other) => ToByte((one * firstAlpha * (1 - share) + other * secondAlpha * share) / alpha);
        return new ImmutableSolidColorBrush(Color.FromArgb(ToByte(alpha * 255), Channel(first.R, second.R), Channel(first.G, second.G), Channel(first.B, second.B)));
    }

    private static Color? ColorOf(IBrush? brush, IBrush? other) => brush switch
    {
        ISolidColorBrush solid => solid.Color,
        null when other is ISolidColorBrush solid => Color.FromArgb(0, solid.Color.R, solid.Color.G, solid.Color.B),
        _ => null,
    };

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value, MidpointRounding.ToEven), 0, 255);
}
