using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Borea.App.Tests.Views;

/// <summary>
/// A class that no style names still builds and runs: the control just keeps its plain look, without an error.
/// So every class that the markup of Borea.App and Borea.UI writes must be named by the selector of some style.
/// </summary>
public sealed partial class ClassNameTests
{
    [Fact]
    public void EveryClass_TheMarkupWrites_IsNamedByAStyle()
    {
        var elements = SourceFiles.Of(".axaml")
            .SelectMany(file => XDocument.Load(Path.Combine(SourceFiles.Folder, file), LoadOptions.SetLineInfo).Descendants()
                .Select(element => (Where: $"{file} line {((IXmlLineInfo)element).LineNumber}", Element: element)))
            .ToList();
        var styled = elements
            .SelectMany(found => ClassesNamedBy((string?)found.Element.Attribute("Selector") ?? ""))
            .ToHashSet(StringComparer.Ordinal);
        var written = elements
            .SelectMany(found => ClassesOn(found.Element).Select(name => (found.Where, Name: name)))
            .ToList();

        var unknown = written.Where(use => !styled.Contains(use.Name)).Select(use => $"{use.Where}: {use.Name}").ToList();

        Assert.True(written.Count > 100, $"Found only {written.Count} classes; the search has stopped seeing the views.");
        Assert.True(unknown.Count == 0, "No style names these classes, so they do nothing. Check the spelling, or add the style (src/Borea.UI/README.md#classes-and-properties):\n" + string.Join("\n", unknown));
    }

    [Theory]
    [InlineData("Button.primary.large:pointerover /template/ ContentPresenter", "primary", "large")]
    [InlineData("^.small, ui|Icon.muted", "small", "muted")]
    [InlineData("Button:not(.plain)", "plain")]
    [InlineData("Border[(Grid.Column)=1] > TextBlock")]
    public void ASelector_NamesItsClasses(string selector, params string[] classes) =>
        Assert.Equal(classes, ClassesNamedBy(selector));

    /// <summary>The classes an element writes, as Classes="primary large" or bound as Classes.active="{Binding IsActive}".</summary>
    private static IEnumerable<string> ClassesOn(XElement element) =>
        element.Attributes().SelectMany(attribute => attribute.Name.LocalName switch
        {
            "Classes" => attribute.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries),
            var name when name.StartsWith("Classes.", StringComparison.Ordinal) => [name["Classes.".Length..]],
            _ => [],
        });

    internal static IEnumerable<string> ClassesNamedBy(string selector) =>
        SelectorClass().Matches(PropertyMatch().Replace(selector, "")).Select(match => match.Groups["name"].Value);

    /// <summary>A class in a selector, such as .primary.</summary>
    [GeneratedRegex(@"\.(?<name>[A-Za-z][\w-]*)")]
    private static partial Regex SelectorClass();

    /// <summary>A match on a property's value, such as [(Grid.Column)=1], whose dot is not a class.</summary>
    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex PropertyMatch();
}
