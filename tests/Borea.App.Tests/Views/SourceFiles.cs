namespace Borea.App.Tests.Views;

/// <summary>The source files of Borea.App and Borea.UI, for the tests that read the markup and code as text.</summary>
internal static class SourceFiles
{
    /// <summary>The repository's src folder.</summary>
    public static string Folder { get; } =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src"));

    /// <summary>The paths, relative to <see cref="Folder"/>, of the files with these extensions, leaving out build output.</summary>
    public static IEnumerable<string> Of(params string[] extensions) =>
        new[] { "Borea.App", "Borea.UI" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(Folder, project), "*.*", SearchOption.AllDirectories))
            .Where(path => extensions.Contains(Path.GetExtension(path)))
            .Select(path => Path.GetRelativePath(Folder, path))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));
}
