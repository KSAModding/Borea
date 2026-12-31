using Borea.Core.Settings;
using Borea.Storage.Instances;
using Borea.Storage.Settings;
using Borea.Storage.Tests.Paths;

namespace Borea.Storage.Tests.Settings;

public sealed class SharedProfileSettingsTests : IDisposable
{
    private const string GameSettings = "[Graphics]\nQuality = \"game\"\n";
    private const string InstanceSettings = "[Graphics]\nQuality = \"instance\"\n";

    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "BoreaTest_" + Guid.NewGuid());
    private readonly TestGamePathProvider _paths;
    private readonly Guid _instanceId = Guid.NewGuid();

    public SharedProfileSettingsTests()
    {
        _paths = new TestGamePathProvider(_tempRoot);
        Write(Path.Combine(_paths.GetSharedProfileRoot(), "settings.toml"), GameSettings);
        Write(Path.Combine(_paths.GetSharedProfileRoot(), "Saves", "Orbit.sav"), "save");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public async Task CopyFromInstance_ReplacesTheGameFileAfterABackup_AndAddsTheMissingHudLayouts()
    {
        WriteLayout(_paths.GetSharedProfileHudLayoutsFolder(), "Flight", "version = \"game\"");
        Write(_paths.GetInstanceSettingsPath(_instanceId), InstanceSettings);
        foreach (var name in new[] { "Docking", "Flight" })
            WriteLayout(_paths.GetInstanceHudLayoutsFolder(_instanceId), name, "default = true");
        var settings = new SharedProfileSettings(_paths, new FileHudLayoutStore(), () => false);
        var profileFiles = Files(_paths.GetSharedProfileRoot());

        var copy = await settings.CopyFromInstanceAsync(_instanceId);

        Assert.Equal(SharedProfileSettingsCopyOutcome.Copied, copy.Outcome);
        Assert.Equal(settings.BackupFolder, Path.GetDirectoryName(copy.BackupPath));
        Assert.Equal(GameSettings, await File.ReadAllTextAsync(copy.BackupPath!));
        Assert.Equal(InstanceSettings, await File.ReadAllTextAsync(Path.Combine(_paths.GetSharedProfileRoot(), "settings.toml")));
        Assert.Equal(
            profileFiles.Concat([Path.Combine("HUDLayouts", "Docking", "layout.xml"), Path.Combine("HUDLayouts", "Docking", "meta.toml")]).Order(StringComparer.Ordinal),
            Files(_paths.GetSharedProfileRoot()));
        Assert.Equal("version = \"game\"", await ReadLayoutAsync("Flight"));
        Assert.Equal("default = false", (await ReadLayoutAsync("Docking")).Trim());
        Assert.Equal("save", await File.ReadAllTextAsync(Path.Combine(_paths.GetSharedProfileRoot(), "Saves", "Orbit.sav")));
    }

    [Theory]
    [InlineData(true, true, SharedProfileSettingsCopyOutcome.GameRunning)]
    [InlineData(false, false, SharedProfileSettingsCopyOutcome.NoInstanceSettings)]
    public async Task CopyFromInstance_IsRefused_WhileTheGameRunsOrWithoutInstanceSettings(bool gameRunning, bool instanceHasSettings, SharedProfileSettingsCopyOutcome expected)
    {
        if (instanceHasSettings)
            Write(_paths.GetInstanceSettingsPath(_instanceId), InstanceSettings);
        var settings = new SharedProfileSettings(_paths, new FileHudLayoutStore(), () => gameRunning);

        var copy = await settings.CopyFromInstanceAsync(_instanceId);

        Assert.Equal(expected, copy.Outcome);
        Assert.Null(copy.BackupPath);
        Assert.Equal(GameSettings, await File.ReadAllTextAsync(Path.Combine(_paths.GetSharedProfileRoot(), "settings.toml")));
        Assert.False(Directory.Exists(settings.BackupFolder));
    }

    private static void WriteLayout(string folder, string name, string metadata)
    {
        Write(Path.Combine(folder, name, "meta.toml"), metadata);
        Write(Path.Combine(folder, name, "layout.xml"), "<Layout />");
    }

    private Task<string> ReadLayoutAsync(string name) => File.ReadAllTextAsync(Path.Combine(_paths.GetSharedProfileHudLayoutsFolder(), name, "meta.toml"));

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string[] Files(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path)).Order(StringComparer.Ordinal)];
}
