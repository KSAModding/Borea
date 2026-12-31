using Borea.Core.Instances;
using Borea.Core.Paths;
using Borea.Storage.Settings;

namespace Borea.Storage.Instances;

public sealed class FileInstanceSettingsStore(IGamePathProvider paths) : IInstanceSettingsStore
{
    public string BackupFolder => SettingsFile.BackupFolder(paths);

    public bool HasSettings(InstanceSettingsSource source) => SourcePath(source) is { } path && File.Exists(path);

    public async Task<string?> ReplaceAsync(Guid instanceId, InstanceSettingsSource source, CancellationToken cancellationToken = default)
    {
        var sourcePath = SourcePath(source) ?? throw new ArgumentException("The game defaults have no settings.toml.", nameof(source));
        var bytes = await SettingsFile.ReadValidAsync(sourcePath, cancellationToken).ConfigureAwait(false);
        return await SettingsFile.ReplaceAsync(paths.GetInstanceSettingsPath(instanceId), bytes, Path.Combine(BackupFolder, instanceId.ToString()), cancellationToken).ConfigureAwait(false);
    }

    private string? SourcePath(InstanceSettingsSource source) => source switch
    {
        InstanceSettingsSource.FromGame => SharedProfileSettings.SettingsPath(paths),
        InstanceSettingsSource.FromInstance from => paths.GetInstanceSettingsPath(from.InstanceId),
        InstanceSettingsSource.FromPreset from => GameSettingsPresetRepository.SettingsPath(paths, from.PresetId),
        _ => null,
    };
}
