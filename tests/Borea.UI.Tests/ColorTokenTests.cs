using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Borea.UI.Tests;

/// <summary>
/// The colors of each theme, read from Themes/Colors.axaml: both themes name the same colors, depth
/// follows a light source in both, and the status colors keep their recipe.
/// </summary>
public sealed partial class ColorTokenTests
{
    private static readonly string Colors = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.UI", "Themes", "Colors.axaml"));

    /// <summary>A color that only one theme defines goes missing in the other, and nothing fails until someone looks.</summary>
    [Fact]
    public void BothThemes_NameTheSameColors()
    {
        var dark = Palette("Dark").Elements().Select(KeyOf).Order(StringComparer.Ordinal).ToList();
        var light = Palette("Light").Elements().Select(KeyOf).Order(StringComparer.Ordinal).ToList();

        Assert.NotEmpty(dark);
        Assert.Equal(dark, light);
    }

    /// <summary>
    /// The four steps of depth go from far to near, and a nearer step is lighter in both themes: a well
    /// behind the page, the page, a card on it, and what is raised from the card. A card under the pointer is
    /// between the last two.
    /// </summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void DepthSteps_GetLighterTowardsTheViewer(string theme)
    {
        var palette = Palette(theme);
        string[] steps = ["Color.Sunken", "Color.Background", "Color.Surface", "Color.SurfaceHover", "Color.Raised"];

        var light = steps.Select(step => Lightness(step, ValueOf(palette, step))).ToArray();

        var order = string.Join(", ", steps.Zip(light, (step, value) => $"{step} {value:0.000}"));
        Assert.True(light.Zip(light.Skip(1), (far, near) => near > far).All(lighter => lighter),
            $"In the {theme} theme a nearer step must be lighter than the one behind it: {order}");
    }

    /// <summary>
    /// Each status is one main color, and its fill and line are mixed from it: the fill is 10% of the main and the
    /// line 50%, over black in the dark theme and over white in the light one, each channel rounded half to even.
    /// </summary>
    [Theory]
    [InlineData("Dark", 0)]
    [InlineData("Light", 255)]
    public void StatusFillsAndLines_AreMixedFromTheirMain(string theme, int under)
    {
        var palette = Palette(theme);

        string[] statuses = ["Positive", "Warning", "Danger", "Info", "AltInfo"];
        foreach (var status in statuses)
        {
            var main = ValueOf(palette, $"Color.{status}");
            Assert.True(OpaqueHex().IsMatch(main), $"Color.{status} must be an opaque color written as #RRGGBB, and it is {main}");

            Assert.Equal(Mix(main, 0.1, under), ValueOf(palette, $"Color.{status}Fill"), ignoreCase: true);
            Assert.Equal(Mix(main, 0.5, under), ValueOf(palette, $"Color.{status}Line"), ignoreCase: true);
        }
    }

    /// <summary>The #RRGGBB color that a share of <paramref name="hex"/> makes over a grey of <paramref name="under"/> in every channel.</summary>
    private static string Mix(string hex, double share, int under)
    {
        string Channel(int at) => ((int)Math.Round(
            share * Convert.ToInt32(hex.Substring(at, 2), 16) + (1 - share) * under,
            MidpointRounding.ToEven)).ToString("X2");
        return $"#{Channel(1)}{Channel(3)}{Channel(5)}";
    }

    /// <summary>The theme dictionary of one theme.</summary>
    private static XElement Palette(string theme) =>
        XDocument.Load(Colors).Descendants()
            .Single(element => element.Name.LocalName == "ResourceDictionary.ThemeDictionaries")
            .Elements()
            .Single(element => KeyOf(element)?.EndsWith($"ThemeVariant.{theme}}}", StringComparison.Ordinal) == true);

    /// <summary>The value of one color in a theme dictionary, following a color that names another (Info is the accent).</summary>
    private static string ValueOf(XElement palette, string key)
    {
        var color = palette.Elements().Single(element => KeyOf(element) == key);
        return color.Name.LocalName == "StaticResource"
            ? ValueOf(palette, (string)color.Attribute("ResourceKey")!)
            : color.Value.Trim();
    }

    /// <summary>The x:Key of a resource, or null when it has none.</summary>
    private static string? KeyOf(XElement element) =>
        (string?)element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "Key");

    /// <summary>How light the opaque #RRGGBB color of a token is, from 0 for black to 1 for white, as the eye weighs red, green and blue.</summary>
    private static double Lightness(string token, string hex)
    {
        double Channel(int at) => Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0;
        Assert.True(OpaqueHex().IsMatch(hex), $"{token} must be an opaque color written as #RRGGBB, and it is {hex}");
        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }

    /// <summary>A value that is one opaque hex color with every digit written: #RRGGBB.</summary>
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex OpaqueHex();
}
