using Borea.Storage.Instances;
using Borea.Storage.Tests.Paths;

namespace Borea.Storage.Tests.Instances;

public sealed class FileHudLayoutStoreTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "BoreaTest_" + Guid.NewGuid());
    private readonly Guid _target = Guid.NewGuid();
    private readonly TestGamePathProvider _paths;
    private readonly FileHudLayoutStore _store;

    public FileHudLayoutStoreTests()
    {
        _paths = new TestGamePathProvider(_tempRoot);
        _store = new FileHudLayoutStore(_paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public async Task Copy_LeavesALayoutAloneWhoseNameOrFolderTheInstanceHas()
    {
        WriteLayout(GameFolder, "Flight", Metadata("Flight"), "game");
        WriteLayout(GameFolder, "Renamed", Metadata("Docking"), "game");
        WriteLayout(GameFolder, "Landing", Metadata("Landing"), "game");
        Directory.CreateDirectory(Path.Combine(GameFolder, "NotALayout"));
        WriteLayout(TargetFolder, "flight", Metadata("Other"), "own");
        WriteLayout(TargetFolder, "Docking", Metadata("Docking"), "own");

        var layouts = await _store.ListAsync(null, _target);
        await _store.CopyAsync(layouts, _target);

        Assert.Equal(["Docking", "Flight", "Landing"], layouts.Select(layout => layout.Name).Order());
        Assert.Equal("Landing", Assert.Single(layouts, layout => !layout.ExistsInTarget).Name);
        Assert.Equal(["Docking", "Landing", "flight"], Directory.GetDirectories(TargetFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("own", File.ReadAllText(Path.Combine(TargetFolder, "flight", "layout.xml")));
        Assert.Equal("own", File.ReadAllText(Path.Combine(TargetFolder, "Docking", "layout.xml")));
        Assert.Equal("game", File.ReadAllText(Path.Combine(TargetFolder, "Landing", "layout.xml")));
        Assert.Equal([TargetFolder], Directory.GetDirectories(_paths.GetInstanceRoot(_target)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Copy_StaysTheDefaultOnlyWhenTheInstanceHasNone(bool instanceHasDefault)
    {
        var metadata = Metadata("Flight", isDefault: true);
        WriteLayout(GameFolder, "Flight", metadata, "game");
        WriteLayout(TargetFolder, "Own", Metadata("Own", instanceHasDefault), "own");

        await _store.CopyAsync(await _store.ListAsync(null, _target), _target);

        var copied = File.ReadAllText(Path.Combine(TargetFolder, "Flight", "meta.toml")).ReplaceLineEndings("\n");
        Assert.Equal(instanceHasDefault ? Metadata("Flight", isDefault: false) : metadata, copied);
        Assert.Equal(metadata, File.ReadAllText(Path.Combine(GameFolder, "Flight", "meta.toml")));
    }

    private string GameFolder => Path.Combine(_paths.GetSharedProfileRoot(), "HUDLayouts");

    private string TargetFolder => _paths.GetInstanceHudLayoutsFolder(_target);

    private static string Metadata(string name, bool isDefault = false) =>
        $"name = \"{name}\"\ncreated = 2026-12-01T14:34:32.4054896\nupdated = 2026-12-02T14:34:32.4054896\nversion = \"v2026.12.16.6121\"\ndefault = {(isDefault ? "true" : "false")}\nhudKey = \"Hud1\"\n";

    private static void WriteLayout(string folder, string folderName, string metadata, string layout)
    {
        var path = Directory.CreateDirectory(Path.Combine(folder, folderName)).FullName;
        File.WriteAllText(Path.Combine(path, "meta.toml"), metadata);
        File.WriteAllText(Path.Combine(path, "layout.xml"), layout);
    }
}
