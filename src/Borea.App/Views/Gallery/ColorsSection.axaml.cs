using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Borea.App.Views.Gallery;

public partial class ColorsSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <Border Background="{StaticResource Brush.Surface}" BorderBrush="{StaticResource Brush.Divider}" BorderThickness="1" />
        <ui:Icon Kind="Trash" Foreground="{StaticResource Brush.Danger}" />
        """;

    /// <summary>A color in words: its hex value, and how much of it covers what is behind when it is see-through.</summary>
    public static readonly IMultiValueConverter Value = new FuncMultiValueConverter<object?, string?>(values =>
        values.ToArray() is [Color color, double opacity]
            ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" + (color.A / 255.0 * opacity is < 1 and var share ? string.Create(CultureInfo.InvariantCulture, $" at {share:0%}") : "")
            : "Two colors");

    public ColorsSection()
    {
        InitializeComponent();
    }
}

/// <summary>One color of the page: its key, what it is for, and the brush the library holds under that key.</summary>
public sealed class GalleryColor
{
    /// <summary>The key, as a screen writes it.</summary>
    public string Name { get; set; } = "";

    /// <summary>What the color is for.</summary>
    public string? About { get; set; }

    /// <summary>The brush, which follows the theme by itself.</summary>
    public IBrush Brush => (IBrush)Application.Current!.FindResource(Name)!;

    /// <summary>The brush when it is one color, or null for a gradient.</summary>
    public SolidColorBrush? Solid => Brush as SolidColorBrush;
}

/// <summary>The colors of one group, as the page writes them in markup.</summary>
public sealed class GalleryColors : List<GalleryColor>;
