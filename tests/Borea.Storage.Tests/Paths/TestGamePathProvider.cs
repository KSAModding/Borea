using System.Globalization;
using Borea.Core.Game;
using Borea.Core.Mods;
using Borea.Core.Paths;

namespace Borea.Storage.Tests.Paths;

/// <summary>
/// Minimal IGamePathProvider rooted at an arbitrary folder, used to exercise
/// real disk I/O in tests without touching actual LocalAppData paths.
/// </summary>
internal sealed class TestGamePathProvider : IGamePathProvider
{
    private readonly string _root;
    private readonly bool _hasGameDirectory;

    public TestGamePathProvider(string root, bool hasGameDirectory = true)
    {
        _root = root;
        _hasGameDirectory = hasGameDirectory;
    }

    /// <summary>Runs each time the path of an instance record is asked for, so a test can pause a read of the record.</summary>
    public Action<Guid>? OnInstanceMetadataPath { get; set; }

    public string GetIndexPath() => Path.Combine(_root, "index.json");
    public string GetAnnouncementsPath() => Path.Combine(_root, "announcements.toml");
    public string GetListingSchemaPath() => Path.Combine(_root, "authored.schema.json");

    public string GetImageCacheFolder() => Path.Combine(_root, "ImageCache");
    public string GetGamePatchNotesFolder() => Path.Combine(_root, "GamePatchNotes");
    public string GetPreviewCacheFolder() => Path.Combine(_root, "PreviewCache", "v1");
    public string GetInstancesRoot() => Path.Combine(_root, "Instances");
    public string GetStaticModFilesRoot() => Path.Combine(_root, "Static Mod Files");
    public string GetGameBuildsRoot() => Path.Combine(_root, "Game Builds");
    public string GetGameBuildFolder(GameVersion version)
        => Path.Combine(GetGameBuildsRoot(), string.Create(CultureInfo.InvariantCulture, $"{version.Year}.{version.Month}.{version.BuildNumber}.{version.Revision}"));
    public string GetLoadersRoot() => Path.Combine(_root, "Loaders");
    public string GetLoaderVersionDirectoryPath(string loaderId, ModVersion version) => Path.Combine(GetLoadersRoot(), loaderId, version.ToString());
    public string GetPresetsRoot() => Path.Combine(_root, "Presets");
    public string GetGameSettingsPresetsRoot() => Path.Combine(GetPresetsRoot(), "GameSettings");
    public string GetInstanceRoot(Guid instanceId) => Path.Combine(GetInstancesRoot(), instanceId.ToString());
    public string GetInstanceModsFolder(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "mods");
    public string GetInstanceSavesFolder(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "saves");
    public string GetInstanceVehiclesFolder(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "Vehicles");
    public string GetInstanceSettingsPath(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "settings.toml");
    public string GetInstanceHudLayoutsFolder(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "HUDLayouts");
    public string GetInstanceCrashDumpsFolder(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "crashdumps");
    public string GetInstanceExportsFolder(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "exports");
    public string GetInstanceScreenshotsFolder(Guid instanceId) => Path.Combine(GetInstanceExportsFolder(instanceId), "screenshots");
    public string GetInstanceGameLogPath(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "logs", "KittenSpaceAgency.log");
    public string GetInstanceLaunchLogPath(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "logs", "borea-launch.log");
    public string GetInstancePlaytimePath(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "playtime.toml");
    public string GetInstanceInstalledContentPath(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "installed-content.toml");
    public string GetInstanceManifestPath(Guid instanceId) => Path.Combine(GetInstanceRoot(instanceId), "manifest.toml");
    public string GetInstanceMetadataPath(Guid instanceId)
    {
        OnInstanceMetadataPath?.Invoke(instanceId);
        return Path.Combine(GetInstanceRoot(instanceId), "instance.toml");
    }
    public string GetActiveInstancePointerPath() => Path.Combine(_root, "active-instance.toml");
    public string GetModFavoritesPath() => Path.Combine(_root, "mod-favorites.toml");
    public string GetModPackFavoritesPath() => Path.Combine(_root, "modpack-favorites.toml");
    public string GetSharedContentPath() => Path.Combine(_root, "shared-content.toml");
    public string GetBoreaSettingsPath() => Path.Combine(_root, "borea-settings.toml");
    public string GetAppPreferencesPath() => Path.Combine(_root, "app-preferences.json");
    public string GetTaskHistoryPath() => Path.Combine(_root, "task-history.json");
    public string GetAppLockPath() => Path.Combine(_root, "app.lock");
    public string GetRunningGamesPath() => Path.Combine(_root, "running-games.json");
    public string GetSecretsFolder() => Path.Combine(_root, "Secrets");
    public string GetBackupsRoot() => Path.Combine(_root, "Backups");
    public string GetLogsFolder() => Path.Combine(_root, "Logs");
    public string GetLanguagesFolder() => Path.Combine(_root, "Languages");
    public string GetSharedProfileRoot() => Path.Combine(_root, "GameProfile");
    public string GetSharedProfileScreenshotsFolder() => Path.Combine(GetSharedProfileRoot(), "exports", "screenshots");
    public string GetSharedProfileHudLayoutsFolder() => Path.Combine(GetSharedProfileRoot(), "HUDLayouts");
    public string? GetGameDirectoryPath() => _hasGameDirectory ? Path.Combine(_root, "Game") : null;
    public string? GetLoaderDirectoryPath(string loaderId)
    {
        ModIds.Validate(loaderId, nameof(loaderId));

        return ModIds.Equals(loaderId, "StarMap") ? Path.Combine(_root, "StarMap") : null;
    }
}
