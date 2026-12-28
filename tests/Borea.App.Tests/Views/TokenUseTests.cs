using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Borea.App.Tests.Views;

/// <summary>
/// The markup of Borea.App and Borea.UI takes its colors, lines, corner radii, motion and state opacities from
/// the tokens of Borea.UI and types none of its own, so each is changed in one place and no copy drifts from the
/// others. The library's Themes/Colors.axaml holds the palette, so its hex colors are the only ones.
/// </summary>
public sealed partial class TokenUseTests
{
    [Fact]
    public void NoView_TypesAHexColor()
    {
        var palette = Path.Combine("Borea.UI", "Themes", "Colors.axaml");
        var typed = Elements()
            .Where(found => found.File != palette)
            .SelectMany(found => TypedColorsOf(found.Element).Select(color => $"{found.File} line {color}"))
            .ToList();

        Assert.Contains(Elements(), found => found.File == palette);
        Assert.True(typed.Count == 0,
            "A view typed a color. Use a Brush.* token from Borea.UI instead, such as Brush.Backdrop for the dimmed page behind a modal"
            + " (src/Borea.UI/README.md#colors-and-lines):\n"
            + string.Join("\n", typed));
    }

    /// <summary>
    /// A line between content is the divider, so every line on a page, a card or a dialog's body looks the same: a
    /// Separator, or a box with a line along its top or bottom only. Outlines of a box and the
    /// hairline down the edge of the rail and the tasks drawer are not dividers.
    /// </summary>
    [Fact]
    public void EveryLineBetweenContent_IsTheDivider()
    {
        var lines = Elements()
            .Where(found => found.Element.Name.LocalName == "Border")
            .Select(found => (found.Where, Brush: DividerBrushOf(found.Element)))
            .Where(found => found.Brush is not null)
            .ToList();

        var others = lines.Where(line => !IsToken(line.Brush, "Brush.Divider"))
            .Select(line => $"{line.Where}: {line.Brush}")
            .ToList();

        Assert.NotEmpty(lines);
        Assert.True(others.Count == 0, "A line between content is a Separator, or the edge of a box in Brush.Divider (src/Borea.UI/README.md#colors-and-lines):\n" + string.Join("\n", others));
    }

    /// <summary>A corner radius that one of the Radius tokens already holds takes that token; other shapes, such as a half pill, stay typed.</summary>
    [Fact]
    public void NoView_TypesARadiusThatATokenHolds()
    {
        var tokens = XDocument.Load(Path.Combine(SourceFiles.Folder, "Borea.UI", "Themes", "Radius.axaml")).Descendants()
            .Where(element => element.Name.LocalName == "CornerRadius")
            .GroupBy(element => double.Parse(element.Value, CultureInfo.InvariantCulture))
            .ToDictionary(group => group.Key, group => string.Join(" or ", group.Select(KeyOf)));

        var typed = Elements()
            .Select(found => (found.Where, Radius: RadiusOf(found.Element)))
            .Select(found => (found.Where, found.Radius, Value: found.Radius is null ? null : UniformValue(found.Radius)))
            .Where(found => found.Value is { } value && tokens.ContainsKey(value))
            .Select(found => $"{found.Where}: CornerRadius=\"{found.Radius}\", use {tokens[found.Value!.Value]}")
            .ToList();

        Assert.NotEmpty(tokens);
        Assert.True(typed.Count == 0, "A view typed a corner radius that a token holds. Use the Radius token from Borea.UI (src/Borea.UI/README.md#corner-radius-motion-and-state):\n" + string.Join("\n", typed));
    }

    [Fact]
    public void EveryTransition_TakesTheMotionTokens()
    {
        var transitions = Elements()
            .Where(found => found.Element.Name.LocalName.EndsWith("Transition", StringComparison.Ordinal) || found.Element.Name.LocalName == "BrushFade")
            .ToList();

        var typed = transitions
            .Where(found => !IsSpeedToken((string?)found.Element.Attribute("Duration")) || !IsToken((string?)found.Element.Attribute("Easing"), "Motion.Easing"))
            .Select(found => $"{found.Where}: Duration=\"{(string?)found.Element.Attribute("Duration")}\" Easing=\"{(string?)found.Element.Attribute("Easing")}\"")
            .ToList();

        Assert.NotEmpty(transitions);
        Assert.True(typed.Count == 0, "A transition typed its own speed or easing. Use a Motion speed from Borea.UI, such as Motion.Fast, and Motion.Easing"
            + " (src/Borea.UI/README.md#corner-radius-motion-and-state):\n" + string.Join("\n", typed));
    }

    [Fact]
    public void EveryOffOpacity_TakesItsToken()
    {
        var setters = Elements()
            .Where(found => found.Element.Name.LocalName == "Setter" && (string?)found.Element.Attribute("Property") == "Opacity")
            .Where(found => SelectorsAround(found.Element).Contains(":disabled", StringComparison.Ordinal))
            .Select(found => (found.Where, Value: (string?)found.Element.Attribute("Value")))
            .ToList();

        var typed = setters
            // a part that is off inside something that fades whole takes no fade of its own
            .Where(found => !IsToken(found.Value, "Opacity.Off") && found.Value != "1")
            .Select(found => $"{found.Where}: Value=\"{found.Value}\"")
            .ToList();

        Assert.NotEmpty(setters);
        Assert.True(typed.Count == 0, "An off state typed its own opacity. Use Opacity.Off from Borea.UI (src/Borea.UI/README.md#corner-radius-motion-and-state):\n" + string.Join("\n", typed));
    }

    /// <summary>
    /// The brush a Border draws a divider with along its top or its bottom only, or null when it draws none.
    /// A box one pixel high is a line written by hand, where a Separator belongs.
    /// </summary>
    private static string? DividerBrushOf(XElement border)
    {
        if ((string?)border.Attribute("Height") == "1")
            return "a Border with Height=\"1\"";
        if ((string?)border.Attribute("BorderThickness") is "0,1,0,0" or "0,0,0,1")
            return (string?)border.Attribute("BorderBrush") ?? "no BorderBrush";
        return null;
    }

    /// <summary>The colors an element types, as an attribute like Background="#99000000" or as its own text like a Color resource.</summary>
    private static IEnumerable<string> TypedColorsOf(XElement element)
    {
        var line = ((IXmlLineInfo)element).LineNumber;
        foreach (var attribute in element.Attributes().Where(attribute => HexColor().IsMatch(attribute.Value.Trim())))
            yield return $"{line}: {attribute.Name.LocalName}=\"{attribute.Value}\"";
        if (!element.HasElements && HexColor().IsMatch(element.Value.Trim()))
            yield return $"{line}: <{element.Name.LocalName}>{element.Value.Trim()}";
    }

    /// <summary>The corner radius an element types, as a CornerRadius attribute or a setter of CornerRadius, or null.</summary>
    private static string? RadiusOf(XElement element) =>
        element.Name.LocalName == "Setter"
            ? (string?)element.Attribute("Property") is { } property && (property == "CornerRadius" || property.EndsWith(".CornerRadius", StringComparison.Ordinal))
                ? (string?)element.Attribute("Value")
                : null
            : (string?)element.Attribute("CornerRadius");

    /// <summary>The one number a radius such as "8" or "8,8,8,8" gives every corner, or null for a markup extension or uneven corners.</summary>
    private static double? UniformValue(string radius)
    {
        var parts = radius.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
        var numbers = parts.Select(part => double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : (double?)null).ToList();
        return numbers.Count > 0 && numbers.All(number => number == numbers[0]) ? numbers[0] : null;
    }

    /// <summary>The selectors of every style a setter sits in, so a state named on an outer style counts for a setter in a nested one.</summary>
    private static string SelectorsAround(XElement setter) =>
        string.Join(' ', setter.Ancestors().Where(element => element.Name.LocalName == "Style").Select(style => (string?)style.Attribute("Selector")));

    private static bool IsToken(string? value, string key) =>
        value == $"{{StaticResource {key}}}" || value == $"{{DynamicResource {key}}}";

    private static bool IsSpeedToken(string? value) => value is not null && SpeedToken().IsMatch(value);

    /// <summary>The x:Key of a resource.</summary>
    private static string? KeyOf(XElement element) =>
        (string?)element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "Key");

    /// <summary>Every element of every axaml file of the app and the library, with its file and line.</summary>
    private static IEnumerable<(string File, string Where, XElement Element)> Elements() =>
        SourceFiles.Of(".axaml").SelectMany(file => XDocument.Load(Path.Combine(SourceFiles.Folder, file), LoadOptions.SetLineInfo).Descendants()
            .Select(element => (file, $"{file} line {((IXmlLineInfo)element).LineNumber}", element)));

    /// <summary>A value that is one hex color and nothing else: #RGB, #ARGB, #RRGGBB or #AARRGGBB.</summary>
    [GeneratedRegex("^#(?:[0-9A-Fa-f]{3,4}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColor();

    /// <summary>A value that is one Motion speed, such as Motion.Fast, and nothing else; Motion.Easing is the curve, not a speed.</summary>
    [GeneratedRegex(@"^\{(?:Static|Dynamic)Resource Motion\.(?!Easing\})[A-Za-z]+\}$")]
    private static partial Regex SpeedToken();
}
