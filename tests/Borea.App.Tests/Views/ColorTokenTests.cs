using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Borea.App.Tests.Views;

/// <summary>
/// A view takes its colours from the tokens in App.axaml and types no hex colour of its own, so a colour
/// is changed in one place and follows the theme. App.axaml itself is not read: it holds the palette, and
/// its styles are not covered here.
/// </summary>
public sealed partial class ColorTokenTests
{
    [Fact]
    public void NoView_TypesAHexColour()
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var views = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => Path.GetRelativePath(app, path) != "App.axaml")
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
}
