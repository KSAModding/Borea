using Borea.Core.Instances;
using Borea.Core.Paths;
using Tomlyn;
using Tomlyn.Model;

namespace Borea.Storage.Instances;

/// <summary>
/// Reads each folder the way HudLayoutMetaData.FromDirectory does.
/// </summary>
public sealed class FileHudLayoutStore(IGamePathProvider paths) : IHudLayoutStore
{
    private const string DefaultKey = "default";

    public Task<IReadOnlyList<HudLayout>> ListAsync(Guid? sourceInstanceId, Guid targetInstanceId, CancellationToken cancellationToken = default)
        => Task.Run<IReadOnlyList<HudLayout>>(() =>
        {
            var source = sourceInstanceId is { } instanceId
                ? paths.GetInstanceHudLayoutsFolder(instanceId)
                : Path.Combine(paths.GetSharedProfileRoot(), "HUDLayouts");
            var taken = TakenNames(paths.GetInstanceHudLayoutsFolder(targetInstanceId));
            return Read(source)
                .Select(layout => new HudLayout(
                    layout.Folder.FullName,
                    NameOf(layout.Folder, layout.Metadata),
                    FileGameSaveStore.Updated(layout.Metadata) ?? new DateTimeOffset(layout.Folder.LastWriteTimeUtc),
                    taken.Contains(layout.Folder.Name) || taken.Contains(NameOf(layout.Folder, layout.Metadata))))
                .OrderByDescending(layout => layout.UpdatedAt)
                .ToList();
        }, cancellationToken);

    public Task CopyAsync(IEnumerable<HudLayout> layouts, Guid targetInstanceId, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            foreach (var layout in layouts)
                Copy(layout, targetInstanceId, cancellationToken);
        }, cancellationToken);

    private void Copy(HudLayout layout, Guid targetInstanceId, CancellationToken cancellationToken)
    {
        var source = new DirectoryInfo(layout.Path);
        var folder = paths.GetInstanceHudLayoutsFolder(targetInstanceId);
        var taken = TakenNames(folder);
        if (taken.Contains(source.Name) || taken.Contains(layout.Name))
            return;

        // the game reads every folder in HUDLayouts, so a copy that stops must not leave a half layout there
        var staging = Path.Combine(paths.GetInstanceRoot(targetInstanceId), ".borea-copy-" + Guid.NewGuid().ToString("N"));
        try
        {
            FileGameSaveStore.CopyFolder(source, staging, cancellationToken);
            if (Read(folder).Any(existing => IsDefault(existing.Metadata)))
                ClearDefault(Path.Combine(staging, FileGameSaveStore.MetadataFileName));

            Directory.CreateDirectory(folder);
            Directory.Move(staging, Path.Combine(folder, source.Name));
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
