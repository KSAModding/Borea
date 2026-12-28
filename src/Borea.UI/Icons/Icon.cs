using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Borea.UI;

/// <summary>
/// One Phosphor icon: its shape on Phosphor's 256 grid, drawn at <see cref="Size"/> in
/// <see cref="Weight"/> and colored by <see cref="Foreground"/>. The shape keeps its place in the
/// grid, so icons of one size look one size.
/// </summary>
public sealed partial class Icon : Control
{
    // Phosphor draws every icon on a 256 grid, and an icon is 24 unless its size says otherwise
    private const double Grid = 256;
    private const double DefaultSize = 24;

    /// <summary>The icon, by Phosphor's name. Without one the control draws nothing.</summary>
    [GeneratedStyledProperty]
    public partial IconKind? Kind { get; set; }

    /// <summary>The weight of the icon's lines; Regular unless the icon says otherwise.</summary>
    [GeneratedStyledProperty]
    public partial IconWeight Weight { get; set; }

    /// <summary>The width and height of the icon's box.</summary>
    [GeneratedStyledProperty(DefaultValue = DefaultSize)]
    public partial double Size { get; set; }

    /// <summary>The color of the icon.</summary>
    [GeneratedStyledProperty(AddOwnerFrom = typeof(TextElement))]
    public partial IBrush? Foreground { get; set; }

    private static readonly ConcurrentDictionary<(IconKind, IconWeight), Geometry> Shapes = new();

    static Icon()
    {
        AffectsMeasure<Icon>(SizeProperty);
        AffectsRender<Icon>(KindProperty, WeightProperty, SizeProperty, ForegroundProperty);
    }

    /// <summary>The shape of an icon in a weight on Phosphor's 256 grid, parsed once and shared.</summary>
    public static Geometry ShapeOf(IconKind kind, IconWeight weight) =>
        Shapes.GetOrAdd((kind, weight), key => Geometry.Parse(IconData.PathOf(key.Item1, key.Item2)));

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    // the box stays its size when the slot is larger, centered as a fixed width and height would be
    protected override Size ArrangeOverride(Size finalSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        if (Kind is not { } kind || Foreground is not { } brush)
            return;
        // in a slot smaller than the icon the box shrinks; the icon still draws whole, over its middle
        var scale = Size / Grid;
        var offset = new Vector((Bounds.Width - Size) / 2, (Bounds.Height - Size) / 2);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset)))
            context.DrawGeometry(brush, null, ShapeOf(kind, Weight));
    }
}
