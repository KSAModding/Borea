using Borea.Core.Instances;
using Tomlyn;
using Tomlyn.Model;

namespace Borea.Storage.Instances;

/// <summary>
/// Reads each folder the way HudLayoutMetaData.FromDirectory does.
/// </summary>
public sealed class FileHudLayoutStore : IHudLayoutStore
{
    private const string DefaultKey = "default";

    public Task<IReadOnlyList<HudLayout>> ListAsync(string sourceFolder, string targetFolder, CancellationToken cancellationToken = default)
        => Task.Run<IReadOnlyList<HudLayout>>(() =>
        {
            var taken = TakenNames(targetFolder);
            return Read(sourceFolder)
                .Select(layout => new HudLayout(
                    layout.Folder.FullName,
                    NameOf(layout.Folder, layout.Metadata),
                    FileGameSaveStore.Updated(layout.Metadata) ?? new DateTimeOffset(layout.Folder.LastWriteTimeUtc),
                    taken.Contains(layout.Folder.Name) || taken.Contains(NameOf(layout.Folder, layout.Metadata))))
                .OrderByDescending(layout => layout.UpdatedAt)
                .ToList();
        }, cancellationToken);

    public Task CopyAsync(IEnumerable<HudLayout> layouts, string targetFolder, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            foreach (var layout in layouts)
                Copy(layout, targetFolder, cancellationToken);
        }, cancellationToken);

    public async Task CopyMissingAsync(string sourceFolder, string targetFolder, CancellationToken cancellationToken = default)
        => await CopyAsync(await ListAsync(sourceFolder, targetFolder, cancellationToken).ConfigureAwait(false), targetFolder, cancellationToken).ConfigureAwait(false);

    private static void Copy(HudLayout layout, string targetFolder, CancellationToken cancellationToken)
    {
        var source = new DirectoryInfo(layout.Path);
        var taken = TakenNames(targetFolder);
        if (taken.Contains(source.Name) || taken.Contains(layout.Name))
            return;

        // the game reads every folder in HUDLayouts, so a copy that stops must not leave a half layout there
        var staging = Path.Combine(Path.GetDirectoryName(targetFolder)!, ".borea-copy-" + Guid.NewGuid().ToString("N"));
        try
        {
            FileGameSaveStore.CopyFolder(source, staging, cancellationToken);
            if (Read(targetFolder).Any(existing => IsDefault(existing.Metadata)))
                ClearDefault(Path.Combine(staging, FileGameSaveStore.MetadataFileName));

            Directory.CreateDirectory(targetFolder);
            Directory.Move(staging, Path.Combine(targetFolder, source.Name));
        }
        finally
        {
            if (Directory.Exists(staging))
                FileGameSaveStore.TryDelete(() => Directory.Delete(staging, recursive: true));
        }
    }

    private static List<(DirectoryInfo Folder, TomlTable Metadata)> Read(string folder)
    {
        var layouts = new List<(DirectoryInfo, TomlTable)>();
        foreach (var item in Subfolders(folder))
        {
            var path = Path.Combine(item.FullName, FileGameSaveStore.MetadataFileName);
            if (File.Exists(path) && FileGameSaveStore.ParseTable(File.ReadAllText(path)) is { } metadata)
                layouts.Add((item, metadata));
        }

        return layouts;
    }

    /// <summary>The names of the layouts and of every folder, because a folder that the game does not list is in the way of a copy too.</summary>
    private static HashSet<string> TakenNames(string folder)
        => Read(folder).Select(layout => NameOf(layout.Folder, layout.Metadata))
            .Concat(Subfolders(folder).Select(item => item.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static DirectoryInfo[] Subfolders(string folder)
        => Directory.Exists(folder) ? new DirectoryInfo(folder).GetDirectories() : [];

    private static string NameOf(DirectoryInfo folder, TomlTable metadata)
        => FileGameSaveStore.Text(metadata, "name") is { } name && !string.IsNullOrWhiteSpace(name) ? name : folder.Name;

    private static bool IsDefault(TomlTable metadata) => metadata.TryGetValue(DefaultKey, out var value) && value is true;

    private static void ClearDefault(string path)
    {
        if (FileGameSaveStore.ParseTable(File.ReadAllText(path)) is not { } metadata || !IsDefault(metadata))
            return;

        metadata[DefaultKey] = false;
        File.WriteAllText(path, TomlSerializer.Serialize(metadata));
    }
}
