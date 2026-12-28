using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Borea.App.Tests.Views;

/// <summary>
/// A view takes its colours from the tokens in App.axaml and types no hex colour of its own, so a colour
/// is changed in one place and follows the theme. App.axaml holds the palette, so its hex colours are
/// the allowed ones. It and the old styles that came out of it are not covered here. Its palettes are read for the rule of depth.
/// </summary>
public sealed partial class ColorTokenTests
{
    [Fact]
    public void NoView_TypesAHexColour()
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var views = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => Path.GetFileName(path) is not ("App.axaml" or "LegacyStyles.axaml"))
            .ToList();

        var typed = views
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .SelectMany(TypedColoursOf)
                .Select(found => $"{Path.GetFileName(path)} line {found}"))
            .ToList();

        Assert.NotEmpty(views);
        Assert.True(typed.Count == 0,
            "A view typed a colour. Use a Brush.* token from App.axaml instead, such as Brush.Backdrop for the dimmed page behind a modal:\n"
            + string.Join("\n", typed));
    }

    /// <summary>
    /// The four steps of depth go from far to near, and a nearer step is lighter in both themes: the strip of
    /// a header, the page, a card on it, and what is raised from the card.
    /// </summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void DepthSteps_GetLighterTowardsTheViewer(string theme)
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App", "App.axaml"));
        var palette = XDocument.Load(app).Descendants()
            .Single(element => element.Name.LocalName == "ResourceDictionary.ThemeDictionaries")
            .Elements()
            .Single(element => KeyOf(element)?.EndsWith($"ThemeVariant.{theme}}}", StringComparison.Ordinal) == true);
        string[] steps = ["Color.SurfaceHeader", "Color.Window", "Color.Surface", "Color.SurfaceRaised"];

        var light = steps.Select(step => Lightness(step, palette.Elements().Single(colour => KeyOf(colour) == step).Value.Trim())).ToArray();

        var order = string.Join(", ", steps.Zip(light, (step, value) => $"{step} {value:0.000}"));
        Assert.True(light.Zip(light.Skip(1), (far, near) => near > far).All(lighter => lighter),
            $"In the {theme} theme a nearer step must be lighter than the one behind it: {order}");
    }

    /// <summary>The x:Key of a resource, or null when it has none.</summary>
    private static string? KeyOf(XElement element) =>
        (string?)element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "Key");

    /// <summary>How light the opaque #RRGGBB colour of a token is, from 0 for black to 1 for white, as the eye weighs red, green and blue.</summary>
    private static double Lightness(string token, string hex)
    {
        double Channel(int at) => Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0;
        Assert.True(OpaqueHex().IsMatch(hex), $"{token} must be an opaque colour written as #RRGGBB, and it is {hex}");
        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }

    /// <summary>The colours an element types, as an attribute like Background="#99000000" or as its own text like a Color resource.</summary>
    private static IEnumerable<string> TypedColoursOf(XElement element)
    {
        var line = ((IXmlLineInfo)element).LineNumber;
        foreach (var attribute in element.Attributes().Where(attribute => HexColour().IsMatch(attribute.Value.Trim())))
            yield return $"{line}: {attribute.Name.LocalName}=\"{attribute.Value}\"";
        if (!element.HasElements && HexColour().IsMatch(element.Value.Trim()))
            yield return $"{line}: <{element.Name.LocalName}>{element.Value.Trim()}";
    }

    /// <summary>A value that is one hex colour and nothing else: #RGB, #ARGB, #RRGGBB or #AARRGGBB.</summary>
    [GeneratedRegex("^#(?:[0-9A-Fa-f]{3,4}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColour();

    /// <summary>A value that is one opaque hex colour with every digit written: #RRGGBB.</summary>
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex OpaqueHex();
}
