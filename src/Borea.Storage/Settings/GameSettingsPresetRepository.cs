using Borea.Core.Game;
using Borea.Core.Instances;
using Borea.Core.Paths;
using Borea.Core.Settings;
using Borea.Storage.Files;
using Borea.Storage.Instances;
using Borea.Storage.Toml;
using Tomlyn;
using Tomlyn.Parsing;

namespace Borea.Storage.Settings;

public sealed class GameSettingsPresetRepository : IGameSettingsPresetRepository
{
    private const string MetadataFileName = "preset.toml";
    private const string TempSuffix = ".tmp";
    private const string SettingsFileName = "settings.toml";
    private const string HudLayoutsFolderName = "HUDLayouts";

    private readonly IGamePathProvider _pathProvider;
    private readonly IHudLayoutStore _hudLayouts;

    public GameSettingsPresetRepository(IGamePathProvider pathProvider, IHudLayoutStore hudLayouts)
    {
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
        _hudLayouts = hudLayouts ?? throw new ArgumentNullException(nameof(hudLayouts));
    }

    public async Task<IReadOnlyList<GameSettingsPreset>> ListAsync(CancellationToken cancellationToken = default)
    {
        var root = _pathProvider.GetGameSettingsPresetsRoot();
        if (!Directory.Exists(root))
            return [];

        var presets = new List<GameSettingsPreset>();

        foreach (var presetDir in Directory.EnumerateDirectories(root))
        {
            cancellationToken.ThrowIfCancellationRequested();

            // a half written save, from a Borea that stopped between the copy and the move
            if (presetDir.EndsWith(TempSuffix, StringComparison.OrdinalIgnoreCase))
                continue;

            var metadataPath = Path.Combine(presetDir, MetadataFileName);

            GameSettingsPresetDto? dto;
            try
            {
                dto = await TomlFileStore.ReadAsync<GameSettingsPresetDto>(metadataPath, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                // one folder Borea cannot read leaves the other presets alone
                continue;
            }

            if (dto is null)
                continue;

            var preset = GameSettingsPresetMapper.FromDto(dto);
            if (preset is not null)
                presets.Add(preset);
        }

        return presets;
    }

    public async Task<GameSettingsPreset?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var metadataPath = Path.Combine(_pathProvider.GetGameSettingsPresetsRoot(), id.ToString(), MetadataFileName);
        var dto = await TomlFileStore.ReadAsync<GameSettingsPresetDto>(metadataPath, cancellationToken).ConfigureAwait(false);
        return dto is null ? null : GameSettingsPresetMapper.FromDto(dto);
    }

    internal static string SettingsPath(IGamePathProvider paths, Guid presetId) => Path.Combine(paths.GetGameSettingsPresetsRoot(), presetId.ToString(), SettingsFileName);

    public async Task ApplyAsync(Guid presetId, Guid instanceId, CancellationToken cancellationToken = default)
    {
        var sourcePath = SettingsPath(_pathProvider, presetId);
        if (!File.Exists(sourcePath))
            throw new InvalidOperationException($"Settings preset '{presetId}' has no settings.toml.");

        var text = await File.ReadAllTextAsync(sourcePath, cancellationToken).ConfigureAwait(false);
        await AtomicFile.WriteAllTextAsync(_pathProvider.GetInstanceSettingsPath(instanceId), text, cancellationToken).ConfigureAwait(false);
        await _hudLayouts.CopyMissingAsync(Path.Combine(Path.GetDirectoryName(sourcePath)!, HudLayoutsFolderName), _pathProvider.GetInstanceHudLayoutsFolder(instanceId), keepDefault: true, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GameSettingsPreset> SaveAsync(
        string name, GameVersion gameVersion, Guid sourceInstanceId, CancellationToken cancellationToken = default)
    {
        var sourcePath = _pathProvider.GetInstanceSettingsPath(sourceInstanceId);
        var sourceText = await File.ReadAllTextAsync(sourcePath, cancellationToken).ConfigureAwait(false);

        try
        {
            SyntaxParser.ParseStrict(sourceText);
        }
        catch (TomlException exception)
        {
            throw new InvalidOperationException($"'{sourcePath}' is not valid TOML. {exception.Message}", exception);
        }

        var preset = new GameSettingsPreset(Guid.NewGuid(), name, gameVersion);
        var presetDir = Path.Combine(_pathProvider.GetGameSettingsPresetsRoot(), preset.Id.ToString());
        var tempDir = presetDir + TempSuffix;

        try
        {
            Directory.CreateDirectory(tempDir);
            await File.WriteAllTextAsync(Path.Combine(tempDir, SettingsFileName), sourceText, cancellationToken).ConfigureAwait(false);
            await _hudLayouts.CopyMissingAsync(_pathProvider.GetInstanceHudLayoutsFolder(sourceInstanceId), Path.Combine(tempDir, HudLayoutsFolderName), keepDefault: true, cancellationToken).ConfigureAwait(false);
            await TomlFileStore.WriteAsync(Path.Combine(tempDir, MetadataFileName), GameSettingsPresetMapper.ToDto(preset), cancellationToken).ConfigureAwait(false);

            Directory.Move(tempDir, presetDir);
            return preset;
        }
        finally
        {
            if (Directory.Exists(tempDir))
                FileGameSaveStore.TryDelete(() => Directory.Delete(tempDir, recursive: true));
        }
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var presetDir = Path.Combine(_pathProvider.GetGameSettingsPresetsRoot(), id.ToString());
        if (Directory.Exists(presetDir))
            Directory.Delete(presetDir, recursive: true);

        return Task.CompletedTask;
    }
}
