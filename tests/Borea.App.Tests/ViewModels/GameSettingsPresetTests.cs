using Borea.App.ViewModels;
using Borea.Core.Instances;
using Borea.Core.ModPacks;
using Borea.Core.Mods;
using Borea.Core.Settings;

namespace Borea.App.Tests.ViewModels;

/// <summary>Saving a preset from an instance, picking one for a new instance, and removing one (#412).</summary>
public sealed class GameSettingsPresetTests
{
    private const string GameBuild = "GameVersionFixture.dll";
    private const string Settings = "[Graphics]\nQuality = \"high\"\n";

    [Fact]
    public async Task SavePreset_FromAnInstance_KeepsTheSettingsAndTheInstalledVersion()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await WithSettingsAsync(harness, Settings);

        instance.SaveSettingsPresetCommand.Execute(null);
        viewModel.NewGameSettingsPresetName = " Full screen ";
        await viewModel.ConfirmGameSettingsPresetModalCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsCreatingGameSettingsPreset);
        Assert.Null(viewModel.GameSettingsPresetError);
        var preset = Assert.Single(await harness.Services.GameSettingsPresets.ListAsync());
        Assert.Equal("Full screen", preset.Name);
        Assert.Equal("2026.8.3.5117", preset.Version.ToString());
        var saved = Assert.Single(viewModel.SavedGameSettingsPresets);
        Assert.Equal("Full screen", saved.Name);
        Assert.Equal("2026.8.3.5117", saved.VersionText);
    }

    [Fact]
    public async Task SavePreset_WithoutAName_KeepsTheModalOpenAndSaysWhy()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await WithSettingsAsync(harness, Settings);

        instance.SaveSettingsPresetCommand.Execute(null);
        viewModel.NewGameSettingsPresetName = "   ";
        await viewModel.ConfirmGameSettingsPresetModalCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsCreatingGameSettingsPreset);
        Assert.Equal(harness.Localization.ModalNameRequired, viewModel.GameSettingsPresetError);
        Assert.Empty(await harness.Services.GameSettingsPresets.ListAsync());
    }

    [Fact]
    public async Task SavePreset_InstanceWithoutSettings_SaysToStartTheGameOnce()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await WithSettingsAsync(harness, settings: null);

        instance.SaveSettingsPresetCommand.Execute(null);
        viewModel.NewGameSettingsPresetName = "Full screen";
        await viewModel.ConfirmGameSettingsPresetModalCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsCreatingGameSettingsPreset);
        Assert.Equal(harness.Localization.PresetModalNoSettings, viewModel.GameSettingsPresetError);
        Assert.Empty(await harness.Services.GameSettingsPresets.ListAsync());
    }

    [Fact]
    public async Task SavePreset_WithoutAnInstalledGame_ShowsAToastAndOpensNoModal()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await WithSettingsAsync(harness, Settings);

        instance.SaveSettingsPresetCommand.Execute(null);

        Assert.False(viewModel.IsCreatingGameSettingsPreset);
        Assert.Contains(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.PresetModalTitle);
    }

    [Fact]
    public async Task NewInstance_WithAPreset_StartsFromItsSettings()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await WithSettingsAsync(harness, Settings);
        await harness.Services.GameSettingsPresets.SaveAsync("Full screen", InstalledVersion(harness), SourceInstance(harness.Services));

        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();
        viewModel.SelectedGameSettingsPreset = viewModel.GameSettingsPresets.Single(item => item.Id is not null);
        viewModel.ModalInstanceName = "From preset";
        await viewModel.ConfirmNameModalCommand.ExecuteAsync(null);

        var created = (await harness.Services.Instances.GetAllAsync()).Single(item => item.Name == "From preset");
        Assert.Equal(Settings, await File.ReadAllTextAsync(harness.Services.Paths.GetInstanceSettingsPath(created.InstanceId)));
    }

    [Fact]
    public async Task NewInstance_WithoutAPreset_WritesNoSettings()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await harness.Services.GameSettingsPresets.SaveAsync("Full screen", InstalledVersion(harness), SourceInstance(harness.Services));

        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();
        // the game has no settings.toml, so the picker starts at the game defaults
        Assert.Null(viewModel.SelectedGameSettingsPreset?.Id);
        viewModel.ModalInstanceName = "Plain";
        await viewModel.ConfirmNameModalCommand.ExecuteAsync(null);

        var created = (await harness.Services.Instances.GetAllAsync()).Single(item => item.Name == "Plain");
        Assert.False(File.Exists(harness.Services.Paths.GetInstanceSettingsPath(created.InstanceId)));
    }

    [Fact]
    public async Task NewInstance_OffersTheGameSettingsFirst_AndCopiesThem()
    {
        const string gameSettings = "[Graphics]\nQuality = \"game\"\n";
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var preset = Assert.Single(await harness.Services.GameSettingsPresets.ListAsync());
        Directory.CreateDirectory(harness.Services.Paths.GetSharedProfileRoot());
        await File.WriteAllTextAsync(Path.Combine(harness.Services.Paths.GetSharedProfileRoot(), "settings.toml"), gameSettings);

        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();

        Assert.Equal(
            new InstanceSettingsSource[] { InstanceSettingsSource.FromGame.Value, InstanceSettingsSource.GameDefaults.Value, new InstanceSettingsSource.FromPreset(preset.Id) },
            viewModel.GameSettingsPresets.Select(item => item.Source));
        Assert.Same(viewModel.GameSettingsPresets[0], viewModel.SelectedGameSettingsPreset);
        Assert.False(viewModel.IsGameSettingsFileMissing);
        viewModel.ModalInstanceName = "From the game";
        await viewModel.ConfirmNameModalCommand.ExecuteAsync(null);

        var created = (await harness.Services.Instances.GetAllAsync()).Single(item => item.Name == "From the game");
        Assert.Equal(gameSettings, await File.ReadAllTextAsync(harness.Services.Paths.GetInstanceSettingsPath(created.InstanceId)));
    }

    [Fact]
    public async Task NewInstance_WithoutGameSettings_PreselectsGameDefaultsAndSaysWhy()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var preset = Assert.Single(await harness.Services.GameSettingsPresets.ListAsync());

        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();

        Assert.True(viewModel.IsGameSettingsFileMissing);
        Assert.Equal(
            new InstanceSettingsSource[] { InstanceSettingsSource.GameDefaults.Value, new InstanceSettingsSource.FromPreset(preset.Id) },
            viewModel.GameSettingsPresets.Select(item => item.Source));
        Assert.Same(viewModel.GameSettingsPresets[0], viewModel.SelectedGameSettingsPreset);
    }

    [Fact]
    public async Task CopySettingsToGame_AsksFirst_ThenReplacesAndNamesTheBackup()
    {
        const string oldGameSettings = "[Graphics]\nQuality = \"low\"\n";
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var gameFile = Path.Combine(harness.Services.Paths.GetSharedProfileRoot(), "settings.toml");
        Directory.CreateDirectory(harness.Services.Paths.GetSharedProfileRoot());
        await File.WriteAllTextAsync(gameFile, oldGameSettings);
        var instance = await WithSettingsAsync(harness, Settings);

        instance.CopySettingsToGameCommand.Execute(null);

        Assert.True(viewModel.IsCopySettingsToGameModalOpen);
        Assert.Equal(oldGameSettings, await File.ReadAllTextAsync(gameFile));

        await viewModel.ConfirmCopySettingsToGameCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsCopySettingsToGameModalOpen);
        Assert.Equal(Settings, await File.ReadAllTextAsync(gameFile));
        var backup = Assert.Single(Directory.GetFiles(harness.Services.SharedProfileSettings.BackupFolder));
        Assert.Equal(oldGameSettings, await File.ReadAllTextAsync(backup));
        var toast = Assert.Single(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.FormatToastSettingsCopiedToGame("Main"));
        Assert.Equal(harness.Localization.FormatToastSettingsBackup(Path.GetFileName(backup)), toast.Detail);
        Assert.Equal(harness.Localization.LibraryOpenFolder, toast.ActionText);
    }

    [Fact]
    public async Task CopySettings_OffersTheSourcesWithSettings_AndReplacesThemOnceTheGameIsClosed()
    {
        const string oldSettings = "[Graphics]\nQuality = \"low\"\n";
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await harness.Services.GameSettingsPresets.SaveAsync("Full screen", InstalledVersion(harness), SourceInstance(harness.Services));
        await harness.Services.Instances.CreateAsync("Without settings", InstanceSource.Custom.Value);
        var instance = await WithSettingsAsync(harness, oldSettings);
        await instance.OpenCommand.ExecuteAsync(null);
        await viewModel.ShowInstanceGameDataCommand.ExecuteAsync(null);

        await viewModel.GameDataItems.Single(item => item.Kind == GameDataKind.Settings).CopyCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.FormatCopySettingsFromPreset("Full screen"), Assert.Single(viewModel.SettingsSources).Name);
        harness.IsGameProcessRunning = () => true;
        await viewModel.ConfirmCopySettingsCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.GameSaveCloseGame, viewModel.CopySettingsError);
        Assert.Equal(oldSettings, await File.ReadAllTextAsync(harness.Services.Paths.GetInstanceSettingsPath(instance.InstanceId)));

        harness.IsGameProcessRunning = () => false;
        await viewModel.ConfirmCopySettingsCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsCopySettingsModalOpen);
        Assert.Equal(Settings, await File.ReadAllTextAsync(harness.Services.Paths.GetInstanceSettingsPath(instance.InstanceId)));
        var toast = Assert.Single(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.FormatSettingsCopied("Main"));
        Assert.NotNull(toast.Detail);
    }

    [Fact]
    public async Task DeletePreset_RemovesIt()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await harness.Services.GameSettingsPresets.SaveAsync("Full screen", InstalledVersion(harness), SourceInstance(harness.Services));
        await viewModel.LoadGameSettingsPresetsAsync();
        var row = Assert.Single(viewModel.SavedGameSettingsPresets);

        await row.DeleteCommand.ExecuteAsync(null);

        Assert.Empty(await harness.Services.GameSettingsPresets.ListAsync());
        Assert.Empty(viewModel.SavedGameSettingsPresets);
        Assert.Single(viewModel.GameSettingsPresets);
    }

    [Fact]
    public async Task Presets_AreReadAtStart_SoTheGameSettingsListThemWithoutTheModal()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;

        var saved = Assert.Single(viewModel.SavedGameSettingsPresets);
        Assert.Equal("Full screen", saved.Name);
        Assert.False(viewModel.IsCreatingInstance);
    }

    [Fact]
    public async Task NewInstanceFromAPack_OffersNoPicker()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var pack = new PackItem(viewModel, Pack());

        pack.NewInstanceCommand.Execute(null);

        Assert.True(viewModel.IsCreatingInstance);
        Assert.False(viewModel.CanPickGameSettingsPreset);
    }

    [Fact]
    public async Task ImportOfASharedProfile_OffersNoPicker()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;

        viewModel.BeginImportSharedProfileCommand.Execute(null);

        Assert.True(viewModel.IsCreatingInstance);
        Assert.False(viewModel.CanPickGameSettingsPreset);
    }

    [Fact]
    public async Task NewInstance_WithAPresetBoreaCannotRead_IsCreatedAndSaysThePresetIsMissing()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var preset = Assert.Single(await harness.Services.GameSettingsPresets.ListAsync());
        File.Delete(Path.Combine(harness.Services.Paths.GetGameSettingsPresetsRoot(), preset.Id.ToString(), "settings.toml"));

        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();
        viewModel.SelectedGameSettingsPreset = viewModel.GameSettingsPresets.Single(item => item.Id is not null);
        viewModel.ModalInstanceName = "Without settings";
        await viewModel.ConfirmNameModalCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsCreatingInstance);
        var created = (await harness.Services.Instances.GetAllAsync()).Single(item => item.Name == "Without settings");
        Assert.False(File.Exists(harness.Services.Paths.GetInstanceSettingsPath(created.InstanceId)));
        Assert.Contains(viewModel.Toasts.Items, toast => toast.Message == harness.Localization.FormatToastPresetNotApplied("Without settings"));
    }

    [Fact]
    public async Task LoadsThatOverlap_WhereTheFirstReadEndsLast_ListEachPresetOnce()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var saved = await harness.Services.GameSettingsPresets.ListAsync();
        var held = HoldReads(harness);

        viewModel.BeginCreateInstanceCommand.Execute(null);
        viewModel.CancelNameModalCommand.Execute(null);
        viewModel.BeginCreateInstanceCommand.Execute(null);
        held.Reads[1].SetResult(saved);
        held.Reads[0].SetResult(saved);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();

        Assert.Equal(new Guid?[] { null, saved[0].Id }, viewModel.GameSettingsPresets.Select(item => item.Id));
        Assert.Equal(new Guid?[] { saved[0].Id }, viewModel.SavedGameSettingsPresets.Select(item => item.Id));
    }

    [Fact]
    public async Task LoadThatEndsAfterANewerOne_DoesNotReplaceTheNewerResult()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var saved = await harness.Services.GameSettingsPresets.ListAsync();
        var older = new GameSettingsPreset(Guid.NewGuid(), "Windowed", Borea.Core.Game.GameVersion.Parse("2026.8.3.5117"));
        var held = HoldReads(harness);

        viewModel.BeginCreateInstanceCommand.Execute(null);
        viewModel.CancelNameModalCommand.Execute(null);
        viewModel.BeginCreateInstanceCommand.Execute(null);
        held.Reads[1].SetResult(saved);
        held.Reads[0].SetResult([older]);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();

        Assert.Equal(new Guid?[] { null, saved[0].Id }, viewModel.GameSettingsPresets.Select(item => item.Id));
        Assert.Equal(new Guid?[] { saved[0].Id }, viewModel.SavedGameSettingsPresets.Select(item => item.Id));
    }

    [Fact]
    public async Task FirstRead_ThatHasNotEnded_ShowsNoPreset()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var saved = await harness.Services.GameSettingsPresets.ListAsync();
        viewModel.GameSettingsPresets.Clear();
        var held = HoldReads(harness);

        viewModel.BeginCreateInstanceCommand.Execute(null);

        var none = Assert.Single(viewModel.GameSettingsPresets);
        Assert.Null(none.Id);
        Assert.Same(none, viewModel.SelectedGameSettingsPreset);
        held.Reads[0].SetResult(saved);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();
        Assert.Equal(new Guid?[] { null, saved[0].Id }, viewModel.GameSettingsPresets.Select(item => item.Id));
    }

    [Fact]
    public async Task Reload_KeepsTheSelectedPreset_WhenItStillExists()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var picked = await PickThePresetAsync(viewModel);

        await viewModel.LoadGameSettingsPresetsAsync();

        var selected = Assert.IsType<GameSettingsPresetItem>(viewModel.SelectedGameSettingsPreset);
        Assert.Equal(picked.Id, selected.Id);
        Assert.Contains(selected, viewModel.GameSettingsPresets);
    }

    [Fact]
    public async Task Reload_SelectsNoPreset_WhenTheSelectedOneIsGone()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        var picked = await PickThePresetAsync(viewModel);
        await harness.Services.GameSettingsPresets.DeleteAsync(picked.Id!.Value);

        await viewModel.LoadGameSettingsPresetsAsync();

        Assert.Same(viewModel.GameSettingsPresets[0], viewModel.SelectedGameSettingsPreset);
        Assert.Null(viewModel.SelectedGameSettingsPreset?.Id);
    }

    [Fact]
    public async Task NewInstance_OpenedAgain_StartsAtNoPreset()
    {
        using var harness = await CreateAsync(SeedPresetAsync);
        var viewModel = harness.ViewModel;
        await PickThePresetAsync(viewModel);
        viewModel.CancelNameModalCommand.Execute(null);

        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();

        Assert.Same(viewModel.GameSettingsPresets[0], viewModel.SelectedGameSettingsPreset);
        Assert.Null(viewModel.SelectedGameSettingsPreset?.Id);
    }

    /// <summary>Opens the new instance modal and picks the one saved preset.</summary>
    private static async Task<GameSettingsPresetItem> PickThePresetAsync(MainViewModel viewModel)
    {
        viewModel.BeginCreateInstanceCommand.Execute(null);
        await viewModel.WhenGameSettingsPresetsLoadedAsync();
        var picked = viewModel.GameSettingsPresets.Single(item => item.Id is not null);
        viewModel.SelectedGameSettingsPreset = picked;
        return picked;
    }

    /// <summary>Makes every later load of the view model read from a <see cref="HeldPresetReads"/>.</summary>
    private static HeldPresetReads HoldReads(ViewModelHarness harness)
    {
        var held = new HeldPresetReads(harness.Services.GameSettingsPresets);
        harness.ViewModel.GameSettingsPresetLoadSource = _ => held;
        return held;
    }

    /// <summary>A preset store whose reads end only when the test sets their result, in the order it chooses.</summary>
    private sealed class HeldPresetReads(IGameSettingsPresetRepository inner) : IGameSettingsPresetRepository
    {
        /// <summary>One entry per read, in the order the reads started.</summary>
        public List<TaskCompletionSource<IReadOnlyList<GameSettingsPreset>>> Reads { get; } = [];

        public Task<IReadOnlyList<GameSettingsPreset>> ListAsync(CancellationToken cancellationToken = default)
        {
            var read = new TaskCompletionSource<IReadOnlyList<GameSettingsPreset>>();
            Reads.Add(read);
            return read.Task;
        }

        public Task<GameSettingsPreset?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            inner.GetAsync(id, cancellationToken);

        public Task ApplyAsync(Guid presetId, Guid instanceId, CancellationToken cancellationToken = default) =>
            inner.ApplyAsync(presetId, instanceId, cancellationToken);

        public Task<GameSettingsPreset> SaveAsync(string name, Borea.Core.Game.GameVersion gameVersion, Guid sourceInstanceId, CancellationToken cancellationToken = default) =>
            inner.SaveAsync(name, gameVersion, sourceInstanceId, cancellationToken);

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            inner.DeleteAsync(id, cancellationToken);
    }

    /// <summary>One pack of the index, for the flow that creates an instance from it.</summary>
    private static ModPackMetadata Pack() => new(
        specVersion: 1,
        modPackId: "NavigationStarterPack",
        source: "index",
        name: "Navigation Starter Pack",
        authors: ["Maxi"],
        abstractText: "Everything you need for maneuver planning.",
        license: "CC0-1.0",
        links: new Dictionary<string, string> { ["forums"] = "https://forums.example/pack" },
        gameMin: "2026.8.3.5117",
        version: ModVersion.Parse("1.0.0"),
        releasedAt: new DateTimeOffset(2026, 8, 5, 12, 0, 0, TimeSpan.Zero),
        mods: [new ModPackEntry("AdvancedFlightComputer", ModVersion.Parse("0.7.5"))]);

    /// <summary>
    /// A harness whose game folder holds the version fixture, so a preset can record a version.
    /// It returns only after the startup load of the presets. In a test the end of that load
    /// runs on a pool thread, so a test that opens the new instance modal earlier reads the
    /// picker while that load replaces it (#935).
    /// </summary>
    /// <param name="seed">Runs after the game folder is in place, for a test that wants presets on disk.</param>
    private static async Task<ViewModelHarness> CreateAsync(Func<Borea.Composition.BoreaServices, Task>? seed = null)
    {
        var harness = await ViewModelHarness.CreateAsync(async services =>
        {
            var game = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(services.Paths.GetBoreaSettingsPath())!, "Game")).FullName;
            File.Copy(Path.Combine(AppContext.BaseDirectory, GameBuild), Path.Combine(game, "KSA.dll"), overwrite: true);
            await services.SettingsRepository.SaveAsync(services.Settings.WithGameDirectory(game));
            if (seed is not null)
                await seed(services);
        });
        await harness.ViewModel.WhenGameSettingsPresetsLoadedAsync();
        return harness;
    }

    /// <summary>One saved preset, written before the view model reads anything.</summary>
    private static Task SeedPresetAsync(Borea.Composition.BoreaServices services) =>
        services.GameSettingsPresets.SaveAsync("Full screen", Borea.Core.Game.GameVersion.Parse("2026.8.3.5117"), SourceInstance(services));

    private static Borea.Core.Game.GameVersion InstalledVersion(ViewModelHarness harness) =>
        harness.Services.InstalledVersion.GetInstalledVersion()!.Version!.Value;

    /// <summary>The folder of an instance that Borea does not list, for seeding a preset directly.</summary>
    private static Guid SourceInstance(Borea.Composition.BoreaServices services)
    {
        var instanceId = Guid.NewGuid();
        var path = services.Paths.GetInstanceSettingsPath(instanceId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Settings);
        return instanceId;
    }

    /// <summary>An active instance, with or without a settings.toml of its own.</summary>
    private static async Task<InstanceItem> WithSettingsAsync(ViewModelHarness harness, string? settings)
    {
        var instance = await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value);
        if (settings is not null)
        {
            var path = harness.Services.Paths.GetInstanceSettingsPath(instance.Instance.InstanceId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, settings);
        }

        await harness.ViewModel.LoadAsync();
        return harness.ViewModel.Instances.Single(item => item.InstanceId == instance.Instance.InstanceId);
    }
}
