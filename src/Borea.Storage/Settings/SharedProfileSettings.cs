using Borea.Core.Instances;
using Borea.Core.Paths;
using Borea.Core.Settings;

namespace Borea.Storage.Settings;

/// <param name="isGameProcessRunning">Whether a KSA or mod loader process runs, which can write the game's settings.toml when it closes.</param>
public sealed class SharedProfileSettings(IGamePathProvider paths, IHudLayoutStore hudLayouts, Func<bool> isGameProcessRunning) : ISharedProfileSettings
{
    public bool Exists() => File.Exists(SettingsPath(paths));

    public string BackupFolder => SettingsFile.BackupFolder(paths);

    public async Task<SharedProfileSettingsCopy> CopyFromInstanceAsync(Guid instanceId, CancellationToken cancellationToken = default)
    {
        if (isGameProcessRunning())
            return new SharedProfileSettingsCopy(SharedProfileSettingsCopyOutcome.GameRunning);

        var sourcePath = paths.GetInstanceSettingsPath(instanceId);
        if (!File.Exists(sourcePath))
            return new SharedProfileSettingsCopy(SharedProfileSettingsCopyOutcome.NoInstanceSettings);

        var bytes = await SettingsFile.ReadValidAsync(sourcePath, cancellationToken).ConfigureAwait(false);

        // the layouts go first, because they only add to the profile, so when their copy fails the settings of the game are still the old ones
        await hudLayouts.CopyMissingAsync(paths.GetInstanceHudLayoutsFolder(instanceId), paths.GetSharedProfileHudLayoutsFolder(), keepDefault: false, cancellationToken).ConfigureAwait(false);

        var backupPath = await SettingsFile.ReplaceAsync(SettingsPath(paths), bytes, BackupFolder, cancellationToken).ConfigureAwait(false);
        return new SharedProfileSettingsCopy(SharedProfileSettingsCopyOutcome.Copied, backupPath);
    }

    internal static string SettingsPath(IGamePathProvider paths) => Path.Combine(paths.GetSharedProfileRoot(), "settings.toml");
}
