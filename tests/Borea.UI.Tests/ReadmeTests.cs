using System.Text.RegularExpressions;

namespace Borea.UI.Tests;

/// <summary>
/// src/Borea.UI/README.md is a map of the library: it names keys, files and tests, and the guard tests point to its
/// sections. A rename that forgets the page would leave it pointing at nothing, so every name it gives must exist.
/// </summary>
public sealed partial class ReadmeTests
{
    private static readonly string Repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    private static readonly string Library = Path.Combine(Repository, "src", "Borea.UI");
    private static readonly string Readme = File.ReadAllText(Path.Combine(Library, "README.md"));

    [Fact]
    public void EveryKeyItNames_IsDefinedInTheLibrary()
    {
        var defined = Directory.EnumerateFiles(Library, "*.axaml", SearchOption.AllDirectories)
            .SelectMany(path => DefinedKey().Matches(File.ReadAllText(path)).Select(match => match.Groups["key"].Value))
            .ToHashSet(StringComparer.Ordinal);
        var named = NamedKey().Matches(Readme).Select(match => match.Groups["key"].Value).ToList();

        Assert.NotEmpty(named);
        var missing = named.Where(key => !defined.Contains(key)).ToList();
        Assert.True(missing.Count == 0, "README.md names keys that no file of Borea.UI defines: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryLink_LeadsToAFile()
    {
        var targets = Link().Matches(Readme)
            .Select(match => match.Groups["target"].Value)
            .Where(target => !target.StartsWith("http", StringComparison.Ordinal) && !target.StartsWith('#'))
            .ToList();

        Assert.NotEmpty(targets);
        var broken = targets.Where(target => !File.Exists(Path.Combine(Library, target.Split('#')[0]))).ToList();
        Assert.True(broken.Count == 0, "README.md links to files that do not exist: " + string.Join(", ", broken));
    }

    [Fact]
    public void EveryTestItNames_Exists()
    {
        var tests = TestFiles("*Tests.cs").Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
        var named = Link().Matches(Readme)
            .Select(match => (Name: match.Groups["text"].Value.Trim('`'), Target: match.Groups["target"].Value))
            .Where(link => link.Name.EndsWith("Tests", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(named);
        var missing = named
            .Where(link => !tests.Contains(link.Name) || Path.GetFileNameWithoutExtension(link.Target) != link.Name)
            .Select(link => link.Name)
            .ToList();
        Assert.True(missing.Count == 0, "README.md names tests that do not exist: " + string.Join(", ", missing));
    }

    /// <summary>A test's failure message points to a section of the page by its anchor, so the section must keep its title.</summary>
    [Fact]
    public void EverySectionATestPointsTo_Exists()
    {
        var sections = Heading().Matches(Readme).Select(match => Anchor(match.Groups["title"].Value)).ToHashSet(StringComparer.Ordinal);
        var pointed = TestFiles("*.cs")
            .Where(path => Path.GetFileName(path) != "ReadmeTests.cs")
            .SelectMany(path => SectionLink().Matches(File.ReadAllText(path)).Select(match => match.Groups["anchor"].Value))
            .ToList();

        Assert.NotEmpty(pointed);
        var missing = pointed.Where(anchor => !sections.Contains(anchor)).Distinct().ToList();
        Assert.True(missing.Count == 0, "Tests point to sections that README.md does not have: " + string.Join(", ", missing));
    }

    /// <summary>The source files of the test projects with this name pattern, leaving out build output.</summary>
    private static IEnumerable<string> TestFiles(string pattern) =>
        Directory.EnumerateFiles(Path.Combine(Repository, "tests"), pattern, SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Repository, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    /// <summary>The anchor GitHub gives a heading: lower case, spaces as hyphens, other punctuation but hyphens and underscores dropped.</summary>
    private static string Anchor(string title) =>
        new string(title.ToLowerInvariant().Where(character => char.IsLetterOrDigit(character) || character is ' ' or '-' or '_').ToArray()).Replace(' ', '-');

    /// <summary>A key written as code, such as `Brush.Divider`; a pattern such as `Brush.*` is not a key.</summary>
    [GeneratedRegex(@"`(?<key>(?:Color|Brush|Radius|Motion|Opacity|Font)\.[A-Za-z]+)`")]
    private static partial Regex NamedKey();

    [GeneratedRegex("x:Key=\"(?<key>[^\"{]+)\"")]
    private static partial Regex DefinedKey();

    /// <summary>A Markdown link: [text](target).</summary>
    [GeneratedRegex(@"\[(?<text>[^\]]+)\]\((?<target>[^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^##+ (?<title>.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    /// <summary>A pointer to a section of the page, such as src/Borea.UI/README.md#keys.</summary>
    [GeneratedRegex(@"src/Borea\.UI/README\.md#(?<anchor>[a-z0-9-]+)")]
    private static partial Regex SectionLink();
}
