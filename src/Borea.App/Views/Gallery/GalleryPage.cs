using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace Borea.App.Views.Gallery;

/// <summary>
/// One page of the gallery: a component's name and the element a screen writes for it, what it is for, the component
/// in examples, which are the page's content, the markup a screen writes, and its classes and properties in tables.
/// </summary>
public sealed class GalleryPage : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<GalleryPage, string?>(nameof(Title));

    public static readonly StyledProperty<string?> ElementProperty =
        AvaloniaProperty.Register<GalleryPage, string?>(nameof(Element));

    public static readonly StyledProperty<string?> AboutProperty =
        AvaloniaProperty.Register<GalleryPage, string?>(nameof(About));

    public static readonly StyledProperty<GalleryRows?> ClassRowsProperty =
        AvaloniaProperty.Register<GalleryPage, GalleryRows?>(nameof(ClassRows));

    public static readonly StyledProperty<GalleryRows?> PropertyRowsProperty =
        AvaloniaProperty.Register<GalleryPage, GalleryRows?>(nameof(PropertyRows));

    public static readonly StyledProperty<string?> MarkupProperty =
        AvaloniaProperty.Register<GalleryPage, string?>(nameof(Markup));

    /// <summary>Says in words whether an element is Borea.UI's control, Avalonia's, a class on one of Avalonia's, or a resource.</summary>
    public static readonly IValueConverter WhatItIs = new FuncValueConverter<string?, string?>(element =>
        element is null ? null
        : element.StartsWith('{') ? "A resource of Borea.UI"
        : element.StartsWith("<ui:", StringComparison.Ordinal) ? "A control of Borea.UI"
        : element.Contains(" Classes=", StringComparison.Ordinal) ? $"A class on Avalonia's {element[1..element.IndexOf(' ')]}"
        : "A control of Avalonia, in Borea's look");

    /// <summary>The component's name, as the navigation shows it.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The element or the resource as a screen writes it, with ui: for Borea.UI's own controls.</summary>
    public string? Element
    {
        get => GetValue(ElementProperty);
        set => SetValue(ElementProperty, value);
    }

    /// <summary>What the component is for, in a sentence or two.</summary>
    public string? About
    {
        get => GetValue(AboutProperty);
        set => SetValue(AboutProperty, value);
    }

    /// <summary>The classes that give the component a look, or none when it has one look.</summary>
    public GalleryRows? ClassRows
    {
        get => GetValue(ClassRowsProperty);
        set => SetValue(ClassRowsProperty, value);
    }

    /// <summary>The properties a screen sets.</summary>
    public GalleryRows? PropertyRows
    {
        get => GetValue(PropertyRowsProperty);
        set => SetValue(PropertyRowsProperty, value);
    }

    /// <summary>The lines a screen writes to use the component.</summary>
    public string? Markup
    {
        get => GetValue(MarkupProperty);
        set => SetValue(MarkupProperty, value);
    }
}

/// <summary>
/// One group of a page's examples, under a line that says what the group shows.
/// </summary>
public sealed class GalleryExample : ContentControl
{
    public static readonly StyledProperty<string?> AboutProperty =
        AvaloniaProperty.Register<GalleryExample, string?>(nameof(About));

    /// <summary>What the group shows, in a sentence.</summary>
    public string? About
    {
        get => GetValue(AboutProperty);
        set => SetValue(AboutProperty, value);
    }
}

/// <summary>
/// One row of a page's table: a class or a property, what it does, and for a property its type and default.
/// </summary>
public sealed class GalleryRow
{
    /// <summary>The class or the property, as a screen writes it.</summary>
    public string Name { get; set; } = "";

    /// <summary>The property's type; a class has none.</summary>
    public string? Type { get; set; }

    /// <summary>The value when a screen leaves the property out; null when there is none.</summary>
    public string? Default { get; set; }

    /// <summary>What the class or the property does.</summary>
    public string About { get; set; } = "";
}

/// <summary>The rows of one table, as a page writes them in markup.</summary>
public sealed class GalleryRows : List<GalleryRow>;
