using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Borea.App.Tests.Views;

/// <summary>
/// A view that names a resource no dictionary defines still builds and runs: a dynamic resource just stays
/// empty, and the color goes missing without an error. So every key that the markup and code of
/// Borea.App and Borea.UI name must resolve in the running app, in both themes, or be defined in the same file.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed partial class ResourceKeyTests
{
    [Fact]
    public async Task EveryResourceKey_TheViewsAndCodeName_IsDefinedInBothThemes()
    {
        var uses = SourceFiles.Of(".axaml", ".cs")
            .SelectMany(file =>
            {
                var text = File.ReadAllText(Path.Combine(SourceFiles.Folder, file));
                var local = DefinedKey().Matches(text).Select(match => match.Groups["key"].Value).ToHashSet(StringComparer.Ordinal);
                var named = Path.GetExtension(file) == ".axaml" ? MarkupUse().Matches(text) : CodeUse().Matches(text);
                return named
                    .Select(match => match.Groups["key"].Value)
                    .Where(key => !local.Contains(key))
                    .Select(key => (Key: key, File: file));
            })
            .ToList();

        var missing = await HeadlessApp.RunAsync(() => Task.FromResult(uses
            .Where(use => new[] { ThemeVariant.Dark, ThemeVariant.Light }
                .Any(theme => !Application.Current!.TryFindResource(use.Key, theme, out _)))
            .Select(use => $"{use.Key} in {use.File}")
            .Distinct()
            .ToList()));

        Assert.True(uses.Count > 100, $"Found only {uses.Count} resource keys; the search has stopped seeing the views.");
        Assert.True(missing.Count == 0, "These resource keys are not defined in both themes (src/Borea.UI/README.md#keys):\n" + string.Join("\n", missing));
    }

    /// <summary>
    /// A key the markup names: {StaticResource Brush.Text}, {DynamicResource Brush.Text} or &lt;StaticResource ResourceKey="Radius.Medium" /&gt;.
    /// A type as the key, as in a control theme based on Fluent's, {StaticResource {x:Type ProgressBar}}, is not a key of ours.
    /// </summary>
    [GeneratedRegex(@"\{(?:Static|Dynamic)Resource\s+(?:ResourceKey=)?(?<key>[^\s,{}]+)|<(?:Static|Dynamic)Resource\b[^>]*\sResourceKey=""(?<key>[^""]+)""")]
    private static partial Regex MarkupUse();

    /// <summary>A key the code names as a string, such as "Brush.BorderStrong".</summary>
    [GeneratedRegex("\"(?<key>(?:Brush|Color|Font|Radius|Motion|Opacity)\\.[A-Za-z0-9]+)\"")]
    private static partial Regex CodeUse();

    /// <summary>A key a file defines for itself, such as a template in the resources of one view.</summary>
    [GeneratedRegex("x:Key=\"(?<key>[^\"{]+)\"")]
    private static partial Regex DefinedKey();
}
