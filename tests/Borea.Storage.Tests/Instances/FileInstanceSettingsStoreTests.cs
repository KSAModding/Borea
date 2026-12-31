using Borea.Core.Instances;
using Borea.Storage.Instances;
using Borea.Storage.Tests.Paths;

namespace Borea.Storage.Tests.Instances;

public sealed class FileInstanceSettingsStoreTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "BoreaTest_" + Guid.NewGuid());
    private readonly TestGamePathProvider _paths;
    private readonly FileInstanceSettingsStore _store;
    private readonly Guid _target = Guid.NewGuid();

    public FileInstanceSettingsStoreTests()
    {
        _paths = new TestGamePathProvider(_tempRoot);
        _store = new FileInstanceSettingsStore(_paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Theory]
    [InlineData("game")]
    [InlineData("instance")]
    [InlineData("preset")]
    public async Task Replace_CopiesTheSettingsOfTheSource_AndKeepsTheOldFile(string from)
    {
        var id = Guid.NewGuid();
        var (source, sourcePath) = from switch
        {
            "game" => ((InstanceSettingsSource)InstanceSettingsSource.FromGame.Value, Path.Combine(_paths.GetSharedProfileRoot(), "settings.toml")),
            "instance" => (new InstanceSettingsSource.FromInstance(id), _paths.GetInstanceSettingsPath(id)),
            _ => (new InstanceSettingsSource.FromPreset(id), Path.Combine(_paths.GetGameSettingsPresetsRoot(), id.ToString(), "settings.toml")),
        };
        Assert.False(_store.HasSettings(source));
        Write(sourcePath, "new = true");
        Write(_paths.GetInstanceSettingsPath(_target), "old = true");

        Assert.True(_store.HasSettings(source));
        var backup = await _store.ReplaceAsync(_target, source);

        Assert.Equal("new = true", await File.ReadAllTextAsync(_paths.GetInstanceSettingsPath(_target)));
        Assert.Equal("old = true", await File.ReadAllTextAsync(backup!));
        Assert.Equal(Path.Combine(_store.BackupFolder, _target.ToString()), Path.GetDirectoryName(backup));
    }

    [Fact]
    public async Task Replace_WithADamagedSource_KeepsTheSettingsOfTheInstance()
    {
        Write(Path.Combine(_paths.GetSharedProfileRoot(), "settings.toml"), "not toml");
        Write(_paths.GetInstanceSettingsPath(_target), "old = true");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _store.ReplaceAsync(_target, InstanceSettingsSource.FromGame.Value));

        Assert.Equal("old = true", await File.ReadAllTextAsync(_paths.GetInstanceSettingsPath(_target)));
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
