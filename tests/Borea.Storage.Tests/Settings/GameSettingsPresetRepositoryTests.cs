using Borea.Core.Game;
using Borea.Storage.Instances;
using Borea.Storage.Settings;
using Borea.Storage.Tests.Paths;

namespace Borea.Storage.Tests.Settings;

public sealed class GameSettingsPresetRepositoryTests : IDisposable
{
    private const string Settings = "[Graphics]\nQuality = \"high\"\n";

    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "BoreaTest_" + Guid.NewGuid());
    private readonly TestGamePathProvider _paths;
    private readonly GameSettingsPresetRepository _repository;
    private readonly GameVersion _version = GameVersion.Parse("2026.9.7.5402");

    public GameSettingsPresetRepositoryTests()
    {
        _paths = new TestGamePathProvider(_tempRoot);
        _repository = new GameSettingsPresetRepository(_paths, new FileHudLayoutStore());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public async Task SaveAsync_CopiesTheSettingsAndKeepsTheNameAndTheVersion()
    {
        var preset = await _repository.SaveAsync("Full screen", _version, WriteSettings());

        Assert.Equal("Full screen", preset.Name);
        Assert.Equal(_version, preset.Version);
        var read = await _repository.GetAsync(preset.Id);
        Assert.Equal(preset.Id, read?.Id);
        Assert.Equal("Full screen", read?.Name);
        Assert.Equal(_version, read?.Version);
        Assert.Equal(Settings, await File.ReadAllTextAsync(Path.Combine(PresetFolder(preset.Id), "settings.toml")));
    }

    [Fact]
    public async Task SaveAsync_SettingsThatDoNotParse_SavesNothing()
    {
        var instanceId = WriteSettings("not = toml = at all\n");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _repository.SaveAsync("Broken", _version, instanceId));

        Assert.Empty(await _repository.ListAsync());
        Assert.False(Directory.Exists(_paths.GetGameSettingsPresetsRoot()) && Directory.EnumerateDirectories(_paths.GetGameSettingsPresetsRoot()).Any());
    }

    [Fact]
    public async Task SaveAsync_AHudLayoutThatCannotBeRead_LeavesNothingBehind()
    {
        var instanceId = WriteSettings();
        var layout = Directory.CreateDirectory(Path.Combine(_paths.GetInstanceHudLayoutsFolder(instanceId), "Flight")).FullName;
        await File.WriteAllTextAsync(Path.Combine(layout, "meta.toml"), "name = \"Flight\"\n");
        using var locked = new FileStream(Path.Combine(layout, "layout.xml"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        await Assert.ThrowsAsync<IOException>(() => _repository.SaveAsync("Full screen", _version, instanceId));

        Assert.Empty(Directory.EnumerateDirectories(_paths.GetGameSettingsPresetsRoot()));
    }

    [Fact]
    public async Task ListAsync_WithoutAnyPreset_IsEmpty()
    {
        Assert.Empty(await _repository.ListAsync());
    }

    [Fact]
    public async Task ListAsync_SkipsAFolderThatIsNotAPreset()
    {
        var kept = await _repository.SaveAsync("Kept", _version, WriteSettings());
        Directory.CreateDirectory(Path.Combine(_paths.GetGameSettingsPresetsRoot(), "not-a-preset"));
        await File.WriteAllTextAsync(Path.Combine(PresetFolder(Guid.NewGuid(), create: true), "preset.toml"), "Id = \"nonsense\"\n");

        var presets = await _repository.ListAsync();

        Assert.Equal(kept.Id, Assert.Single(presets).Id);
    }

    [Fact]
    public async Task ListAsync_SkipsAHalfWrittenSave()
    {
        var kept = await _repository.SaveAsync("Kept", _version, WriteSettings());
        var half = Path.Combine(_paths.GetGameSettingsPresetsRoot(), Guid.NewGuid() + ".tmp");
        Directory.CreateDirectory(half);
        File.Copy(Path.Combine(PresetFolder(kept.Id), "preset.toml"), Path.Combine(half, "preset.toml"));

        var presets = await _repository.ListAsync();

        Assert.Equal(kept.Id, Assert.Single(presets).Id);
    }

    [Fact]
    public async Task ListAsync_SkipsAPresetWithoutAName()
    {
        var kept = await _repository.SaveAsync("Kept", _version, WriteSettings());
        var blank = PresetFolder(Guid.NewGuid(), create: true);
        var toml = string.Join("\n", $"Id = \"{Guid.NewGuid()}\"", "Name = \"  \"", $"Version = \"{_version}\"");
        await File.WriteAllTextAsync(Path.Combine(blank, "preset.toml"), toml);

        var presets = await _repository.ListAsync();

        Assert.Equal(kept.Id, Assert.Single(presets).Id);
    }

    [Fact]
    public async Task ApplyAsync_WritesTheSettingsOfThePresetIntoTheInstance()
    {
        var preset = await _repository.SaveAsync("Full screen", _version, WriteSettings());
        var instanceId = Guid.NewGuid();
        var target = _paths.GetInstanceSettingsPath(instanceId);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, "[Graphics]\nQuality = \"low\"\n");

        await _repository.ApplyAsync(preset.Id, instanceId);

        Assert.Equal(Settings, await File.ReadAllTextAsync(target));
    }

    [Fact]
    public async Task ApplyAsync_PresetThatIsNotThere_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _repository.ApplyAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task DeleteAsync_RemovesThePresetAndLeavesTheOthers()
    {
        var removed = await _repository.SaveAsync("Removed", _version, WriteSettings());
        var kept = await _repository.SaveAsync("Kept", _version, WriteSettings());

        await _repository.DeleteAsync(removed.Id);

        Assert.Equal(kept.Id, Assert.Single(await _repository.ListAsync()).Id);
        Assert.Null(await _repository.GetAsync(removed.Id));
        Assert.False(Directory.Exists(PresetFolder(removed.Id)));
    }

    [Fact]
    public async Task DeleteAsync_PresetThatIsNotThere_DoesNothing()
    {
        await _repository.DeleteAsync(Guid.NewGuid());
    }

    private string PresetFolder(Guid id, bool create = false)
    {
        var folder = Path.Combine(_paths.GetGameSettingsPresetsRoot(), id.ToString());
        if (create)
            Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>A new instance folder with a settings.toml, to save a preset from.</summary>
    private Guid WriteSettings(string text = Settings)
    {
        var instanceId = Guid.NewGuid();
        var path = _paths.GetInstanceSettingsPath(instanceId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return instanceId;
    }
}
