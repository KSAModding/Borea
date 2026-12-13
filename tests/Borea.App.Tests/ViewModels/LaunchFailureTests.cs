using System.Text.Json.Nodes;
using Borea.App.ViewModels;
using Borea.Composition;
using Borea.Core.Game;
using Borea.Core.Instances;
using Borea.Core.Launch;
using Borea.Core.ModLoaders;
using Borea.Core.Mods;
using Borea.Storage.Game;
using Borea.Storage.Launch;

namespace Borea.App.Tests.ViewModels;

public sealed class LaunchFailureTests
{
    private const int UnhandledException = -532462766;

    private static readonly string[] KsArmoryCrash =
    [
        "Unhandled exception. System.Reflection.ReflectionTypeLoadException: Unable to load one or more of the requested types.",
        "Method 'DrawAxes' in type 'KSArmory.RoundFollowable' from assembly 'KSArmory, Version=0.8.44.0, Culture=neutral, PublicKeyToken=null' does not have an implementation.",
    ];

    private static readonly string[] StarMapGameAssemblyCrash =
    [
        "Unhandled exception. System.Reflection.ReflectionTypeLoadException: Unable to load one or more of the requested types.",
        "Could not load file or assembly 'Brutal.Core.Numerics, Version=2026.9.0.0, Culture=neutral, PublicKeyToken=null'. The system cannot find the file specified.",
        "   at StarMap.GameSurveyer.TryLoadCoreAndGame()",
    ];

    /// <summary>A harness with StarMap recorded and a loader process that has already crashed with <see cref="KsArmoryCrash"/>.</summary>
    internal static Task<ViewModelHarness> CreateAsync(int exitCode = UnhandledException) => CreateAsync(new CrashingStarter(exitCode, KsArmoryCrash));

    /// <summary>A harness with StarMap recorded and a loader that stopped because it found no KSA.dll.</summary>
    internal static Task<ViewModelHarness> CreateGameNotFoundAsync() =>
        CreateAsync(new CrashingStarter(0, ["StarMap - Could not find KSA.dll. Make sure the folder or file path is correct:", "/home/player/Documents/ahwoo/KSA.dll"]));

    /// <summary>A harness with StarMap recorded that starts its processes through <paramref name="starter"/>.</summary>
    internal static Task<ViewModelHarness> CreateAsync(IProcessStarter starter) =>
        ViewModelHarness.CreateAsync(
            services => services.SettingsRepository.SaveAsync(services.Settings.WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"))),
            processStarter: starter);

    /// <summary>A loader directory with the launch target of the listing.</summary>
    private static LoaderInstallation CreateLoader(BoreaServices services, string loaderId)
    {
        var loader = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(services.Paths.GetBoreaSettingsPath())!, "Loaders", loaderId)).FullName;
        File.WriteAllBytes(Path.Combine(loader, "StarMap.exe"), []);
        return new LoaderInstallation(loader, ModVersion.Parse("0.4.6"), rawVersion: null, isAdopted: false);
    }

    [Fact]
    public async Task Play_LoaderCrashesOnAMod_OpensTheModalThatNamesItAndOffersToDisableIt()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);

        await viewModel.PlayCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchStoppedTitle("StarMap"), viewModel.LaunchFailureTitle);
        Assert.Equal(harness.Localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
        Assert.True(viewModel.HasLaunchOutput);
        Assert.Contains("DrawAxes", viewModel.LaunchOutputText);
        Assert.True(viewModel.CanDisableBlamedMod);
        Assert.Equal(harness.Localization.FormatLaunchDisableMod("KSArmory"), viewModel.DisableBlamedModText);
        Assert.False(viewModel.IsLaunching);

        viewModel.ToggleLaunchOutputCommand.Execute(null);
        Assert.True(viewModel.IsLaunchOutputShown);

        await viewModel.DisableBlamedModCommand.ExecuteAsync(null);

        Assert.False(await harness.Services.ModState.IsActiveAsync(instance.InstanceId, "KSArmory"));
        Assert.False(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchModDisabled("KSArmory"), viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchOutput);
        Assert.False(viewModel.CanDisableBlamedMod);
        Assert.False(viewModel.ContentGroups.SelectMany(group => group.Items).Single().IsEnabled);
    }

    [Fact]
    public async Task LaunchModal_Closed_KeepsTheStatusLineThatOpensItAgain()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        await viewModel.PlayCommand.ExecuteAsync(null);

        viewModel.CloseLaunchFailureCommand.Execute(null);

        Assert.False(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
        Assert.True(viewModel.CanDisableBlamedMod);

        viewModel.ShowLaunchFailureCommand.Execute(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
    }

    [Fact]
    public async Task LaunchModal_OpenLaunchLogFails_ShowsTheErrorInTheModal()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        await viewModel.PlayCommand.ExecuteAsync(null);
        viewModel.OpenWithSystem = _ => throw new InvalidOperationException("No application is associated with the file.");

        viewModel.OpenLaunchLogCommand.Execute(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal("No application is associated with the file.", viewModel.LaunchFailureError);
        Assert.Empty(viewModel.Toasts.Items);
    }

    [Fact]
    public async Task Play_LoaderStopsWithoutNamingAMod_ShowsTheDetailsWithoutADisableButton()
    {
        using var harness = await CreateAsync(exitCode: 3);
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);

        await viewModel.PlayCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.FormatLaunchExitedEarly("StarMap", 3), viewModel.LaunchMessage);
        Assert.True(viewModel.HasLaunchOutput);
        Assert.False(viewModel.CanDisableBlamedMod);
    }

    [Fact]
    public async Task Play_LoaderFindsNoKsaDll_SaysSoInPlainWordsAndKeepsTheRawLine()
    {
        using var harness = await CreateGameNotFoundAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);

        await viewModel.PlayCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchGameNotFound("StarMap"), viewModel.LaunchMessage);
        Assert.Contains("/home/player/Documents/ahwoo/KSA.dll", viewModel.LaunchOutputText);
        Assert.False(viewModel.CanDisableBlamedMod);
    }

    [Fact]
    public async Task Play_LoaderFindsNoKsaDll_SetUpGameClosesTheModalAndOpensTheGameTab()
    {
        using var harness = await CreateGameNotFoundAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        await viewModel.PlayCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchNotGameFolder);
        Assert.False(viewModel.ShowsLaunchFailureClose);

        await viewModel.SetUpGameForLaunchCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsLaunchFailureOpen);
        Assert.True(viewModel.IsSettingsOpen);
        Assert.True(viewModel.IsGameTab);
    }

    [Fact]
    public async Task PlayActiveInstance_GameFolderWithoutKsaDll_StartsNothingAndLeadsToTheGameTab()
    {
        var starter = new RunningStarter();
        string game = null!;
        using var harness = await ViewModelHarness.CreateAsync(
            services =>
            {
                game = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(services.Paths.GetBoreaSettingsPath())!, "ahwoo")).FullName;
                return services.SettingsRepository.SaveAsync(services.Settings.WithGameDirectory(game).WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap")));
            },
            processStarter: starter);
        var viewModel = harness.ViewModel;

        await PlayActiveInstanceAsync(harness);

        Assert.Equal(harness.Localization.FormatLaunchNotGameFolder(MainViewModel.WithoutUserProfile(game)), viewModel.LaunchMessage);
        Assert.True(viewModel.HasLaunchFailed);
        Assert.True(viewModel.IsLaunchNotGameFolder);
        Assert.Empty(starter.Plans);

        await viewModel.OpenGameSetupCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsGameTab);
        Assert.Equal(harness.Localization.SetupNotGameFolder, viewModel.GameFolderProblemText);
    }

    [Fact]
    public async Task Play_LoaderCannotLoadAGameAssembly_SaysTheLoaderNeedsAnUpdate()
    {
        using var harness = await CreateWithGameAssemblyCrashAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchLoaderTooOld("StarMap", "2026.8.3.5117"), viewModel.LaunchMessage);
        Assert.Equal("https://github.com/StarMapLoader/StarMap/releases", viewModel.LaunchLoaderReleases?.Url);
        Assert.False(viewModel.CanDisableBlamedMod);
    }

    [Fact]
    public async Task Play_LoaderCannotLoadAKeptBuild_NamesTheKeptBuildWithoutAKsaUpdate()
    {
        using var harness = await CreateWithGameAssemblyCrashAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        // the file version of this fixture reads as the game build 0.4.6.0
        var keptBuild = GameVersion.Parse("0.4.6.0");
        var folder = Directory.CreateDirectory(harness.Services.Paths.GetGameBuildFolder(keptBuild)).FullName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, "LoaderVersionFixture.dll"), Path.Combine(folder, "KSA.dll"));
        await harness.Services.Instances.UpdateAsync(instance.InstanceId, record =>
        {
            record.SetGameBuild(keptBuild);
            return true;
        });
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        // the index also rates StarMap 0.4.6 against the kept build and names it
        Assert.Equal(harness.Localization.FormatLaunchLoaderIncompatible("StarMap", "0.4.6", "0.4.6.0"), viewModel.LoaderPromptText);
        await viewModel.PlayAnywayCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchLoaderTooOldForKeptBuild("StarMap", "0.4.6.0"), viewModel.LaunchMessage);
        Assert.Equal("https://github.com/StarMapLoader/StarMap/releases", viewModel.LaunchLoaderReleases?.Url);
    }

    [Fact]
    public async Task Play_LoaderCannotLoadAKeptBuildWithAnOffer_NamesBothVersionsAndInstallsTheOffer()
    {
        // only StarMap 0.4.6 fits the kept build of this fixture, and the recorded 0.4.7 stops on it
        using var harness = await LoaderUpdateTests.CreateAsync(installed: "0.4.7", starter: new CrashingStarter(UnhandledException, StarMapGameAssemblyCrash), keptBuild: true);
        await LoaderUpdateTests.KeepBuildActiveAsync(harness);
        var viewModel = harness.ViewModel;
        await viewModel.LoadAsync();
        await viewModel.WhenLoaderUpdatesCheckedAsync();
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        await viewModel.PlayAnywayCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchLoaderTooOldForKeptBuildOffer("StarMap", "0.4.7", "0.4.6.0", "0.4.6"), viewModel.LaunchMessage);
        Assert.Null(viewModel.LaunchLoaderReleases);
        Assert.Equal(harness.Localization.FormatLoaderInstallAction("StarMap", "0.4.6"), viewModel.LaunchLoaderInstallText);
        Assert.False(viewModel.ShowsLaunchFailureClose);

        await viewModel.InstallLaunchLoaderOfferCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsLaunchFailureOpen);
        Assert.Null(viewModel.SetupError);
        Assert.Null(viewModel.LaunchLoaderInstallText);
        var versions = (await harness.Services.LoaderVersions.ListAsync()).Select(version => version.Version?.ToString()).Order(StringComparer.Ordinal);
        Assert.Equal(["0.4.6", "0.4.7"], versions);
    }

    /// <summary>A harness whose game is build 5117 and whose StarMap stops because it cannot load an assembly of the game.</summary>
    private static Task<ViewModelHarness> CreateWithGameAssemblyCrashAsync() =>
        ViewModelHarness.CreateAsync(
            services =>
            {
                var game = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(services.Paths.GetBoreaSettingsPath())!, "Game")).FullName;
                File.Copy(Path.Combine(AppContext.BaseDirectory, "GameVersionFixture.dll"), Path.Combine(game, "KSA.dll"));
                return services.SettingsRepository.SaveAsync(services.Settings.WithGameDirectory(game).WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap")));
            },
            processStarter: new CrashingStarter(UnhandledException, StarMapGameAssemblyCrash));

    [Fact]
    public async Task PlayActiveInstance_OtherModsNeedMissingGameParts_NamesThemAndDisablesThemWithTheBlamedMod()
    {
        var started = LaunchResult.Success(WrapperPlan, 4244, "Started.");
        var stopped = LaunchResult.ExitedEarly(WrapperPlan, UnhandledException, ["File name: 'Brutal.Core.Numerics, Version=2026.9.0.0'"], "KSArmory", "English text.", LoaderCrashCause.ModAssembly, otherBlamedModIds: ["MeasureTools"]);
        using var harness = await CreateWithLauncherAsync(new FixedLauncher(started, stopped));
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea, into: instance);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        var localization = harness.Localization;
        Assert.Equal(localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap") + " " + localization.FormatLaunchOtherModsNeedMissing("MeasureTools"), viewModel.LaunchMessage);
        Assert.Equal(localization.FormatLaunchDisableMods(2), viewModel.DisableBlamedModText);

        await viewModel.DisableBlamedModCommand.ExecuteAsync(null);

        Assert.False(await harness.Services.ModState.IsActiveAsync(instance.InstanceId, "KSArmory"));
        Assert.False(await harness.Services.ModState.IsActiveAsync(instance.InstanceId, "MeasureTools"));
        Assert.Equal(localization.FormatLaunchModsDisabled(2), viewModel.LaunchMessage);
        Assert.Null(viewModel.DisableBlamedModText);
    }

    private const int AccessViolation = -1073741819;

    private static readonly string[] ModLoadingCrash =
    [
        "StarMap - Using Instance Path: Main",
        "Fatal error.",
        "Internal CLR error. (0x80131506)",
        "   at System.Reflection.RuntimeModule.GetTypes()",
        "   at StarMap.Core.ModRepository.RuntimeMod.InitializeMod(StarMap.Core.ModRepository.ModRegistry)",
        "   at StarMap.Core.ModRepository.ModLoader.PrepareMods()",
    ];

    [Fact]
    public async Task Play_LoaderStopsWhileLoadingAMod_NamesItAsTheLikelyCauseAndOffersToDisableIt()
    {
        using var harness = await CreateAsync(new CrashingStarter(AccessViolation, ModLoadingCrash));
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "KSArmory", activate: true, ownership: ModInstallOwnership.Borea);
        File.WriteAllBytes(Path.Combine(harness.Services.Paths.GetInstanceModsFolder(instance.InstanceId), "KSArmory", "KSArmory.dll"), []);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchModLikelyBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
        Assert.True(viewModel.CanDisableBlamedMod);
        Assert.Equal(harness.Localization.FormatLaunchDisableMod("KSArmory"), viewModel.DisableBlamedModText);
        Assert.StartsWith(harness.Localization.FormatLaunchExitCode(LoaderExitCode.Describe(AccessViolation, OperatingSystem.IsWindows())), viewModel.LaunchOutputText);
        Assert.Contains("RuntimeMod.InitializeMod", viewModel.LaunchOutputText);
    }

    [Fact]
    public async Task Play_LoaderStopsWhileLoadingModsWithoutAModFound_SaysItStoppedWhileLoadingMods()
    {
        using var harness = await CreateAsync(new CrashingStarter(AccessViolation, ModLoadingCrash));
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchStoppedLoadingMods("StarMap", AccessViolation), viewModel.LaunchMessage);
        Assert.False(viewModel.CanDisableBlamedMod);
    }

    [Fact]
    public async Task Play_TwoLoadersRecorded_StartsTheOneTheModsNeed()
    {
        using var harness = await ViewModelHarness.CreateAsync(
            services => services.SettingsRepository.SaveAsync(services.Settings
                .WithLoaderInstallation("AlphaLoader", CreateLoader(services, "AlphaLoader"))
                .WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"))),
            editSnapshot: json =>
            {
                var root = JsonNode.Parse(json)!;
                var listings = root["listings"]!.AsArray();
                var copy = listings.Single(node => (string?)node!["id"] == "StarMap")!.DeepClone();
                copy["id"] = "AlphaLoader";
                copy["authored"]!["id"] = "AlphaLoader";
                copy["authored"]!["name"] = "Alpha Loader";
                foreach (var release in copy["releases"]!.AsArray())
                {
                    release!["id"] = "AlphaLoader";
                    release["listing"]!["name"] = "Alpha Loader";
                }

                listings.Add(copy);
                return root.ToJsonString();
            },
            processStarter: new CrashingStarter(UnhandledException, KsArmoryCrash));
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);

        await viewModel.PlayCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
    }

    [Fact]
    public async Task PlayActiveInstance_InstanceRunsAlready_SaysSoAndStartsNothing()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(instance.InstanceId);
        await viewModel.LoadAsync();
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.Single(starter.Plans);
        Assert.Equal(harness.Localization.LaunchAlreadyRunning, viewModel.LaunchMessage);
        Assert.True(viewModel.HasLaunchFailed);
    }

    [Fact]
    public async Task EndRunningGame_AfterTheRefusal_EndsTheGameSoTheInstanceStartsAgain()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        await CreateActiveInstanceAsync(harness, starter);
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        Assert.True(viewModel.ShowsEndGame);

        viewModel.BeginEndGameCommand.Execute(null);
        Assert.True(viewModel.IsConfirmingEndGame);
        await viewModel.EndRunningGameCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.LaunchGameEnded, viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchFailed);
        Assert.False(viewModel.ShowsEndGame);

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.Equal(2, starter.Plans.Count);
        Assert.False(viewModel.HasLaunchFailed);
    }

    [Fact]
    public async Task PlayActiveInstance_LoaderRunsAfterTheGameCrashed_SaysThatTheGameCrashed()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var instance = await CreateActiveInstanceAsync(harness, starter);
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        var logs = Path.GetDirectoryName(harness.Services.Paths.GetInstanceGameLogPath(instance.InstanceId))!;
        File.WriteAllText(Path.Combine(logs, $"KittenSpaceAgency.260926-122536.{RunningStarter.ProcessId}.20260926_122557.abnormal-exit.log"), "Unhandled exception");

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.LaunchAlreadyRunningAfterCrash, viewModel.LaunchMessage);
        Assert.True(viewModel.ShowsEndGame);
    }

    [Fact]
    public async Task PlayActiveInstance_WithoutAnOpenedPage_StartsTheActiveInstance()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(instance.InstanceId);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(harness.Services.Launcher.IsRunning(instance.InstanceId));
        Assert.True(File.Exists(harness.Services.Paths.GetInstanceLaunchLogPath(instance.InstanceId)));
        Assert.NotNull(viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchOutput);
        Assert.False(viewModel.IsLaunching);
        Assert.Null(viewModel.SelectedInstance);
        Assert.True(viewModel.CurrentWindowHome);
    }

    [Fact]
    public async Task PlayActiveInstance_PassesTheSavedLaunchArgumentsAfterTheHandover()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await harness.Services.Instances.UpdateAsync(instance.InstanceId, saved =>
        {
            saved.SetLaunchArguments(["-windowed", "a b"]);
            return true;
        });
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(instance.InstanceId);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        var root = Path.GetFullPath(harness.Services.Paths.GetInstanceRoot(instance.InstanceId));
        Assert.Equal(["-InstancePath", root, "-windowed", "a b"], Assert.Single(starter.Plans).Arguments.TakeLast(4));
    }

    /// <summary>An active instance without mods, whose start <paramref name="starter"/> answers like a game that started.</summary>
    private static async Task<Instance> CreateActiveInstanceAsync(ViewModelHarness harness, RunningStarter starter)
    {
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(instance.InstanceId);
        await harness.ViewModel.LoadAsync();
        await harness.WhenIdleAsync();
        return instance;
    }

    [Fact]
    public async Task PlayActiveInstance_NoCachedIndexAndSpaceDockNeverAnswers_StartsFromTheFetchedIndex()
    {
        var starter = new RunningStarter();
        using var harness = await ViewModelHarness.CreateAsync(
            services => services.SettingsRepository.SaveAsync(services.Settings.WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"))),
            indexOffline: true,
            processStarter: starter);
        var instance = await CreateActiveInstanceAsync(harness, starter);
        harness.IndexOffline = false;
        harness.SpaceDock.Browse = () => new TaskCompletionSource().Task;

        await harness.ViewModel.PlayActiveInstanceCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.True(harness.Services.Launcher.IsRunning(instance.InstanceId));
        Assert.Equal(0, harness.SpaceDock.Browses);
    }

    [Fact]
    public async Task PlayActiveInstance_CachedIndexListsTheLoader_StartsWithoutARequest()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var instance = await CreateActiveInstanceAsync(harness, starter);
        var requests = harness.Requests.Count;

        await harness.ViewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(harness.Services.Launcher.IsRunning(instance.InstanceId));
        Assert.Equal(0, harness.SpaceDock.Browses);
        Assert.Equal(requests, harness.Requests.Count);
    }

    [Fact]
    public async Task PlayActiveInstance_SourceNeverAnswers_StartsFromTheCachedIndex()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var instance = await CreateActiveInstanceAsync(harness, starter);
        harness.SpaceDock.Browse = () => new TaskCompletionSource().Task;

        await harness.ViewModel.PlayActiveInstanceCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.True(harness.Services.Launcher.IsRunning(instance.InstanceId));
        Assert.False(harness.ViewModel.IsLaunching);
    }

    [Fact]
    public async Task PlayActiveInstance_IndexTimesOutWithoutACachedIndex_SaysTheListingsDidNotLoad()
    {
        var starter = new RunningStarter();
        using var harness = await ViewModelHarness.CreateAsync(
            services => services.SettingsRepository.SaveAsync(services.Settings.WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"))),
            indexOffline: true,
            processStarter: starter);
        await CreateActiveInstanceAsync(harness, starter);
        var timeout = new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.", new TimeoutException());
        harness.IndexRequest = () => Task.FromException(timeout);

        await harness.ViewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.FormatLaunchListingsFailed(timeout.Message), harness.ViewModel.LaunchMessage);
        Assert.Null(harness.ViewModel.UnexpectedError);
        Assert.False(harness.ViewModel.IsLaunching);
        Assert.True(harness.ViewModel.EnableHomeLaunch);
        Assert.Empty(starter.Plans);
    }

    /// <summary>A harness whose StarMap listing has <paramref name="entry"/> for every platform.</summary>
    private static Task<ViewModelHarness> CreateWithPlatformEntryAsync(IProcessStarter starter, JsonObject entry) =>
        ViewModelHarness.CreateAsync(
            services => services.SettingsRepository.SaveAsync(services.Settings.WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"))),
            editSnapshot: json =>
            {
                var root = JsonNode.Parse(json)!;
                var platforms = new JsonObject();
                foreach (var platform in new[] { "windows", "linux", "macos" })
                    platforms[platform] = entry.DeepClone();
                root["listings"]!.AsArray().Single(node => (string?)node!["id"] == "StarMap")!["authored"]!["provides"]!["platform"] = platforms;
                return root.ToJsonString();
            },
            processStarter: starter);

    internal static async Task PlayActiveInstanceAsync(ViewModelHarness harness)
    {
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await harness.ViewModel.LoadAsync();

        await harness.ViewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task PlayActiveInstance_UnknownRuntimeForThisSystem_StartsNothingAndSaysWhy()
    {
        var starter = new RunningStarter();
        using var harness = await CreateWithPlatformEntryAsync(starter, new JsonObject { ["launch"] = "StarMap.exe", ["runtime"] = "mono" });

        await PlayActiveInstanceAsync(harness);

        Assert.Equal(harness.Localization.FormatLaunchUnknownRuntime("StarMap", "mono"), harness.ViewModel.LaunchMessage);
        Assert.Empty(starter.Plans);
    }

    [Fact]
    public async Task PlayActiveInstance_UnknownKeyForThisSystem_StartsNothingAndSaysWhy()
    {
        var starter = new RunningStarter();
        using var harness = await CreateWithPlatformEntryAsync(starter, new JsonObject { ["launch"] = "StarMap.exe", ["arch"] = "x64" });

        await PlayActiveInstanceAsync(harness);

        Assert.Equal(harness.Localization.FormatLaunchUnknownPlatformKey("StarMap", "arch"), harness.ViewModel.LaunchMessage);
        Assert.Empty(starter.Plans);
    }

    [Fact]
    public async Task PlayActiveInstance_EntryFileForThisSystemMissing_StartsNothingAndNamesTheFile()
    {
        var starter = new RunningStarter();
        using var harness = await CreateWithPlatformEntryAsync(starter, new JsonObject { ["launch"] = "StarMap.dll", ["runtime"] = "dotnet" });

        await PlayActiveInstanceAsync(harness);

        var entryFile = Path.Combine(Path.GetDirectoryName(harness.Services.Paths.GetBoreaSettingsPath())!, "Loaders", "StarMap", "StarMap.dll");
        Assert.Equal(harness.Localization.FormatLaunchTargetMissing(entryFile, "StarMap"), harness.ViewModel.LaunchMessage);
        Assert.Empty(starter.Plans);
    }

    /// <summary>A game folder that holds KSA.exe and KSA.dll and no Linux app host, inside a Wine prefix when asked.</summary>
    private static Task<ViewModelHarness> CreateWithWindowsBuildAsync(IProcessStarter starter, bool inPrefix) =>
        ViewModelHarness.CreateAsync(
            services =>
            {
                var root = Path.GetDirectoryName(services.Paths.GetBoreaSettingsPath())!;
                if (inPrefix)
                {
                    Directory.CreateDirectory(Path.Combine(root, "dosdevices"));
                    File.WriteAllText(Path.Combine(root, "system.reg"), "WINE REGISTRY Version 2\n");
                }

                var game = Directory.CreateDirectory(Path.Combine(root, "Game")).FullName;
                File.WriteAllBytes(Path.Combine(game, "KSA.exe"), []);
                File.WriteAllBytes(Path.Combine(game, "KSA.dll"), []);
                var settings = services.Settings.WithGameDirectory(game).WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"));
                return services.SettingsRepository.SaveAsync(settings);
            },
            processStarter: starter);

    [UnixFact("Windows runs the Windows build.")]
    public async Task PlayActiveInstance_WindowsBuildWithoutWine_StartsNothingAndSaysWhy()
    {
        var starter = new RunningStarter();
        using var harness = await CreateWithWindowsBuildAsync(starter, inPrefix: false);
        harness.Localization.TrySetCulture("de");

        await PlayActiveInstanceAsync(harness);

        Assert.Equal(harness.Localization.LaunchWindowsBuildWithoutWine, harness.ViewModel.LaunchMessage);
        Assert.Empty(starter.Plans);
    }

    [UnixFact("Windows runs the Windows build.")]
    public async Task PlayWithoutModLoader_WindowsBuildInAWinePrefix_StartsNothingAndNamesThePrefix()
    {
        var starter = new RunningStarter();
        using var harness = await CreateWithWindowsBuildAsync(starter, inPrefix: true);
        harness.Localization.TrySetCulture("de");
        await harness.ViewModel.LoadAsync();

        await harness.ViewModel.PlayWithoutModLoaderCommand.ExecuteAsync(null);

        var prefix = new WinePrefixProbe().Find(harness.Services.Settings.GameDirectoryPath!)!.PrefixRoot;
        Assert.Equal(harness.Localization.FormatLaunchWindowsBuildInPrefix(prefix), harness.ViewModel.LaunchMessage);
        Assert.Empty(starter.Plans);
    }

    private const string WrapperBundle = "/Applications/Kitten Space Agency.app";

    private static readonly WineInstall WrapperInstall = new(
        WrapperBundle + "/Contents/SharedSupport/prefix",
        new WineDriveMap(new Dictionary<char, string>(), StringComparison.OrdinalIgnoreCase),
        new WineWrapper(WrapperBundle, WrapperBundle + "/Contents/MacOS/launcher"));

    private static LaunchPlan WrapperPlan => new(Path.Combine(Path.GetTempPath(), "launcher"), [], Path.GetTempPath(), new Dictionary<string, string>());

    /// <summary>A harness with StarMap recorded whose loader launches all end in <paramref name="launcher"/>.</summary>
    internal static Task<ViewModelHarness> CreateWithLauncherAsync(ILauncher launcher) =>
        ViewModelHarness.CreateAsync(
            services => services.SettingsRepository.SaveAsync(services.Settings.WithLoaderInstallation("StarMap", CreateLoader(services, "StarMap"))),
            loaderLauncher: launcher);

    [Theory]
    [InlineData(LaunchOutcome.WrapperBusy)]
    [InlineData(LaunchOutcome.WrapperNeedsVariable)]
    [InlineData(LaunchOutcome.WrapperArguments)]
    [InlineData(LaunchOutcome.WrapperRuntime)]
    [InlineData(LaunchOutcome.PathOutsidePrefix)]
    public async Task PlayActiveInstance_WrapperRefusesTheLaunch_SaysWhyInTheDisplayLanguage(LaunchOutcome outcome)
    {
        var unmapped = Path.Combine(Path.GetTempPath(), "Instances", "Main");
        var launcher = new FixedLauncher(LaunchResult.Failed(outcome, "English text.", wine: WrapperInstall, unmappedPath: unmapped));
        using var harness = await CreateWithLauncherAsync(launcher);
        harness.Localization.TrySetCulture("de");

        await PlayActiveInstanceAsync(harness);

        var localization = harness.Localization;
        var expected = outcome switch
        {
            LaunchOutcome.WrapperBusy => localization.FormatLaunchWrapperBusy(WrapperBundle),
            LaunchOutcome.WrapperNeedsVariable => localization.FormatLaunchWrapperNeedsVariable("StarMap", "-InstancePath", WrapperBundle),
            LaunchOutcome.WrapperArguments => localization.FormatLaunchWrapperArguments(WrapperBundle, "StarMap"),
            LaunchOutcome.WrapperRuntime => localization.FormatLaunchWrapperRuntime("StarMap", WrapperBundle),
            _ => localization.FormatLaunchPathOutsidePrefix(unmapped, WrapperInstall.PrefixRoot),
        };
        Assert.Equal(expected, harness.ViewModel.LaunchMessage);
        Assert.NotEqual("English text.", harness.ViewModel.LaunchMessage);
    }

    [Theory]
    [InlineData(LaunchOutcome.OtherBuildRunning)]
    [InlineData(LaunchOutcome.LoaderTakesNoGamePath)]
    [InlineData(LaunchOutcome.LoaderConfigurationUnreadable)]
    public async Task PlayActiveInstance_GameBuildRefusesTheLaunch_SaysWhyInTheDisplayLanguage(LaunchOutcome outcome)
    {
        var file = Path.Combine(Path.GetTempPath(), "StarMap", "StarMapConfig.json");
        using var harness = await CreateWithLauncherAsync(new FixedLauncher(LaunchResult.Failed(outcome, "English text.", configurationFile: file)));
        harness.Localization.TrySetCulture("de");

        await PlayActiveInstanceAsync(harness);

        var expected = outcome switch
        {
            LaunchOutcome.LoaderTakesNoGamePath => harness.Localization.FormatLaunchLoaderTakesNoGamePath("StarMap"),
            LaunchOutcome.LoaderConfigurationUnreadable => harness.Localization.FormatLaunchLoaderConfigurationUnreadable(file, "StarMap"),
            _ => harness.Localization.FormatLaunchOtherBuildRunning("StarMap"),
        };
        Assert.Equal(expected, harness.ViewModel.LaunchMessage);
        Assert.NotEqual("English text.", harness.ViewModel.LaunchMessage);
        Assert.True(harness.ViewModel.HasLaunchFailed);
    }

    [Fact]
    public async Task PlayActiveInstance_WrapperStopsBeforeTheGame_OpensTheModalThatNamesTheWrapper()
    {
        var started = LaunchResult.Success(WrapperPlan, 4244, "Started.");
        var stopped = LaunchResult.ExitedEarly(WrapperPlan, 0, ["Sikarugir: launching"], blamedModId: null, "English text.", wine: WrapperInstall);
        using var harness = await CreateWithLauncherAsync(new FixedLauncher(started, stopped));

        await PlayActiveInstanceAsync(harness);

        var viewModel = harness.ViewModel;
        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchWrapperStopped(WrapperBundle, "StarMap"), viewModel.LaunchMessage);
        Assert.Contains("Sikarugir: launching", viewModel.LaunchOutputText);
        Assert.False(viewModel.CanDisableBlamedMod);
    }

    [Theory]
    [InlineData(SharedProfileLaunchOutcome.WrapperBusy)]
    [InlineData(SharedProfileLaunchOutcome.PathOutsidePrefix)]
    public async Task PlayWithoutModLoader_WrapperRefusesTheLaunch_SaysWhyInTheDisplayLanguage(SharedProfileLaunchOutcome outcome)
    {
        var executable = Path.Combine(Path.GetTempPath(), "KSA.exe");
        var launcher = new FixedSharedProfileLauncher(SharedProfileLaunchResult.Failed(outcome, "English text.", wine: WrapperInstall, unmappedPath: outcome == SharedProfileLaunchOutcome.PathOutsidePrefix ? executable : null));
        using var harness = await ViewModelHarness.CreateAsync(sharedProfileLauncher: launcher);
        harness.Localization.TrySetCulture("de");

        await harness.ViewModel.PlayWithoutModLoaderCommand.ExecuteAsync(null);

        var expected = outcome switch
        {
            SharedProfileLaunchOutcome.WrapperBusy => harness.Localization.FormatLaunchWrapperBusy(WrapperBundle),
            _ => harness.Localization.FormatLaunchPathOutsidePrefix(executable, WrapperInstall.PrefixRoot),
        };
        Assert.Equal(expected, harness.ViewModel.LaunchMessage);
    }

    [Theory]
    [InlineData("en", "Windows blocked StarMap.exe. Windows Application Control stopped it,")]
    [InlineData("de", "Windows hat StarMap.exe blockiert. Die Windows-Anwendungssteuerung hat sie gestoppt,")]
    public async Task PlayActiveInstance_ApplicationControlBlocksTheLoader_ExplainsTheBlockInTheDisplayLanguage(string culture, string start)
    {
        var plan = new LaunchPlan(Path.Combine(Path.GetTempPath(), "StarMap", "StarMap.exe"), [], Path.GetTempPath(), new Dictionary<string, string>());
        using var harness = await CreateWithLauncherAsync(new FixedLauncher(LaunchResult.BlockedByApplicationControl(plan)));
        harness.Localization.TrySetCulture(culture);

        await PlayActiveInstanceAsync(harness);

        Assert.StartsWith(start, harness.ViewModel.LaunchMessage);
        Assert.Contains("3077", harness.ViewModel.LaunchMessage);
        Assert.True(harness.ViewModel.HasLaunchFailed);
        Assert.False(harness.ViewModel.IsLaunchFailureOpen);
    }

    [Fact]
    public async Task PlayActiveInstance_ApplicationControlBlocksADllOfTheGame_OpensTheModalThatNamesTheDll()
    {
        var started = LaunchResult.Success(WrapperPlan, 4244, "Started.");
        var stopped = LaunchResult.ExitedEarly(WrapperPlan, -532462766, ["Unable to load DLL 'glfw3'"], blamedModId: null, "English text.", LoaderCrashCause.BlockedByApplicationControl, blockedFile: "glfw3.dll");
        using var harness = await CreateWithLauncherAsync(new FixedLauncher(started, stopped));

        await PlayActiveInstanceAsync(harness);

        var viewModel = harness.ViewModel;
        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchBlockedByApplicationControl("glfw3.dll"), viewModel.LaunchMessage);
        Assert.StartsWith("Windows blocked glfw3.dll. Windows Application Control stopped it,", viewModel.LaunchMessage);
        Assert.Contains("glfw3", viewModel.LaunchOutputText);
    }

    [Fact]
    public async Task PlayWithoutModLoader_ApplicationControlBlocksTheGame_ExplainsTheBlock()
    {
        var plan = new LaunchPlan(Path.Combine(Path.GetTempPath(), "KSA.exe"), [], Path.GetTempPath(), new Dictionary<string, string>());
        using var harness = await ViewModelHarness.CreateAsync(sharedProfileLauncher: new FixedSharedProfileLauncher(SharedProfileLaunchResult.BlockedByApplicationControl(plan)));

        await harness.ViewModel.PlayWithoutModLoaderCommand.ExecuteAsync(null);

        Assert.StartsWith("Windows blocked KSA.exe. Windows Application Control stopped it,", harness.ViewModel.LaunchMessage);
        Assert.True(harness.ViewModel.HasLaunchFailed);
    }

    private static readonly DotnetRuntimeNeed Dotnet10 = DotnetRuntimeNeed.Parse("""{ "runtimeOptions": { "framework": { "name": "Microsoft.NETCore.App", "version": "10.0.0" } } }""")!;

    private static LaunchResult RuntimeMissing => LaunchResult.Failed(LaunchOutcome.WrapperRuntimeMissing, "English text.", WrapperPlan, wine: WrapperInstall, missingRuntime: Dotnet10);

    [Fact]
    public async Task PlayActiveInstance_WrapperLacksTheRuntime_OpensThePromptInTheDisplayLanguage()
    {
        var launcher = new SequenceLauncher(RuntimeMissing);
        using var harness = await CreateWithLauncherAsync(launcher);
        harness.Localization.TrySetCulture("de");

        await PlayActiveInstanceAsync(harness);

        var viewModel = harness.ViewModel;
        var localization = harness.Localization;
        Assert.True(viewModel.IsRuntimePromptOpen);
        Assert.Equal(localization.FormatLaunchRuntimeTitle("10.0"), viewModel.RuntimePromptTitle);
        Assert.Equal(localization.FormatLaunchRuntimeMissing("StarMap", "10.0", WrapperBundle), viewModel.RuntimePromptText);
        Assert.Contains(WrapperBundle, viewModel.RuntimePromptText);
        Assert.Equal(localization.FormatLaunchRuntimeDownload("10.0"), viewModel.RuntimeDownloadText);
        Assert.Contains("Install Software", localization.LaunchRuntimeInstallStep);
        Assert.Null(viewModel.RuntimePromptError);
        Assert.Null(viewModel.LaunchMessage);
        Assert.False(viewModel.IsLaunchFailureOpen);
    }

    [Fact]
    public async Task CheckRuntimeAgain_RuntimeNowThere_StartsTheLaunchAndClosesThePrompt()
    {
        var launcher = new SequenceLauncher(RuntimeMissing, LaunchResult.Success(WrapperPlan, 4244, "Started StarMap."));
        using var harness = await CreateWithLauncherAsync(launcher);
        await PlayActiveInstanceAsync(harness);
        var viewModel = harness.ViewModel;
        Assert.True(viewModel.IsRuntimePromptOpen);
        bool? openWhileWatched = null;
        launcher.OnWatch = () => openWhileWatched = viewModel.IsRuntimePromptOpen;

        await viewModel.CheckRuntimeAgainCommand.ExecuteAsync(null);

        Assert.Equal(2, launcher.Launches);
        Assert.Equal(1, launcher.Watches);
        Assert.False(openWhileWatched);
        Assert.False(viewModel.IsRuntimePromptOpen);
        Assert.Equal(harness.Localization.FormatLaunchStarted("StarMap", "Main"), viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchFailed);
    }

    [Fact]
    public async Task CheckRuntimeAgain_RuntimeStillMissing_KeepsThePromptAndSaysSo()
    {
        var launcher = new SequenceLauncher(RuntimeMissing, RuntimeMissing);
        using var harness = await CreateWithLauncherAsync(launcher);
        harness.Localization.TrySetCulture("de");
        await PlayActiveInstanceAsync(harness);
        var viewModel = harness.ViewModel;

        await viewModel.CheckRuntimeAgainCommand.ExecuteAsync(null);

        Assert.Equal(2, launcher.Launches);
        Assert.True(viewModel.IsRuntimePromptOpen);
        Assert.Equal(harness.Localization.FormatLaunchRuntimeStillMissing("10.0.0"), viewModel.RuntimePromptError);
        Assert.Equal(0, launcher.Watches);
    }

    [Fact]
    public async Task CheckRuntimeAgain_LaunchStopsForAnotherReason_ClosesThePromptAndSaysWhy()
    {
        var launcher = new SequenceLauncher(RuntimeMissing, LaunchResult.Failed(LaunchOutcome.WrapperBusy, "English text.", wine: WrapperInstall));
        using var harness = await CreateWithLauncherAsync(launcher);
        await PlayActiveInstanceAsync(harness);
        var viewModel = harness.ViewModel;

        await viewModel.CheckRuntimeAgainCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsRuntimePromptOpen);
        Assert.Equal(harness.Localization.FormatLaunchWrapperBusy(WrapperBundle), viewModel.LaunchMessage);
    }

    [Fact]
    public async Task CheckRuntimeAgain_InstanceGoneBeforeTheLaunch_ClosesThePromptAndSaysWhy()
    {
        var launcher = new SequenceLauncher(RuntimeMissing);
        using var harness = await CreateWithLauncherAsync(launcher);
        await PlayActiveInstanceAsync(harness);
        var viewModel = harness.ViewModel;
        await harness.Services.Instances.DeleteAsync(viewModel.ActiveInstance!.InstanceId);

        await viewModel.CheckRuntimeAgainCommand.ExecuteAsync(null);

        Assert.Equal(1, launcher.Launches);
        Assert.False(viewModel.IsRuntimePromptOpen);
        Assert.Equal(harness.Localization.LaunchInstanceMissing, viewModel.LaunchMessage);
    }

    [Fact]
    public async Task OpenRuntimeDownload_OpensTheDownloadPageOfTheMajorVersion()
    {
        using var harness = await CreateWithLauncherAsync(new SequenceLauncher(RuntimeMissing));
        await PlayActiveInstanceAsync(harness);
        var viewModel = harness.ViewModel;
        var opened = new List<string>();
        viewModel.OpenWithSystem = opened.Add;

        viewModel.OpenRuntimeDownloadCommand.Execute(null);

        Assert.Equal(["https://dotnet.microsoft.com/download/dotnet/10.0"], opened);
        Assert.Null(viewModel.RuntimePromptError);

        viewModel.CloseRuntimePromptCommand.Execute(null);

        Assert.False(viewModel.IsRuntimePromptOpen);
    }

    [Fact]
    public async Task PlayWithoutModLoader_PassesNoSavedLaunchArguments()
    {
        var starter = new RunningStarter();
        using var harness = await ViewModelHarness.CreateAsync(
            services =>
            {
                var game = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(services.Paths.GetBoreaSettingsPath())!, "Game")).FullName;
                File.WriteAllBytes(Path.Combine(game, "KSA.exe"), []);
                File.WriteAllBytes(Path.Combine(game, "KSA"), []);
                return services.SettingsRepository.SaveAsync(services.Settings.WithGameDirectory(game));
            },
            processStarter: starter);
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await harness.Services.Instances.UpdateAsync(instance.InstanceId, saved =>
        {
            saved.SetLaunchArguments(["-windowed"]);
            return true;
        });
        await viewModel.LoadAsync();

        await viewModel.PlayWithoutModLoaderCommand.ExecuteAsync(null);

        Assert.Empty(Assert.Single(starter.Plans).Arguments);
    }

    [Fact]
    public async Task PlayActiveInstance_AfterAnotherInstancePage_StartsTheActiveInstance()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var active = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        var other = (await harness.Services.Instances.CreateAsync("Other", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(active.InstanceId);
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(active.InstanceId);
        await viewModel.LoadAsync();
        await viewModel.Instances.Single(instance => instance.InstanceId == other.InstanceId).OpenCommand.ExecuteAsync(null);
        viewModel.SetMainWindowHome();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(harness.Services.Launcher.IsRunning(active.InstanceId));
        Assert.False(harness.Services.Launcher.IsRunning(other.InstanceId));
        Assert.True(viewModel.CurrentWindowHome);
    }

    [Fact]
    public async Task PlayActiveInstance_LoaderCrashesOnAMod_OffersTheWayOutOnHome()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "KSArmory", activate: true);
        await viewModel.LoadAsync();

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLaunchFailureOpen);
        Assert.Equal(harness.Localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
        Assert.True(viewModel.HasLaunchOutput);
        Assert.True(viewModel.CanDisableBlamedMod);
        Assert.Equal(harness.Localization.FormatLaunchDisableMod("KSArmory"), viewModel.DisableBlamedModText);

        await viewModel.DisableBlamedModCommand.ExecuteAsync(null);

        Assert.False(await harness.Services.ModState.IsActiveAsync(instance.InstanceId, "KSArmory"));
        Assert.Equal(harness.Localization.FormatLaunchModDisabled("KSArmory"), viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchOutput);
        Assert.False(viewModel.IsLaunchFailureOpen);
        Assert.True(viewModel.CurrentWindowHome);
    }

    [Fact]
    public async Task PlayOnTheActiveLibraryRow_LoaderCrashesOnAMod_OffersTheWayOutInTheLibrary()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true);
        await viewModel.LoadAsync();
        viewModel.SetMainWindowLibraryCommand.Execute(null);

        await viewModel.ActiveInstance!.PlayCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
        Assert.True(viewModel.HasLaunchOutput);
        Assert.True(viewModel.CanDisableBlamedMod);
        Assert.True(viewModel.CurrentWindowLibrary);
    }

    [Fact]
    public async Task PlayOnALibraryRow_StartsOnlyTheActiveInstance()
    {
        var starter = new RunningStarter();
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var active = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        var other = (await harness.Services.Instances.CreateAsync("Other", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(active.InstanceId);
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(active.InstanceId);
        await viewModel.LoadAsync();
        viewModel.SetMainWindowLibraryCommand.Execute(null);

        await viewModel.OtherInstances.Single().PlayCommand.ExecuteAsync(null);

        Assert.Null(viewModel.LaunchMessage);
        Assert.False(harness.Services.Launcher.IsRunning(other.InstanceId));

        await viewModel.ActiveInstance!.PlayCommand.ExecuteAsync(null);

        Assert.True(harness.Services.Launcher.IsRunning(active.InstanceId));
        Assert.False(harness.Services.Launcher.IsRunning(other.InstanceId));
        Assert.NotNull(viewModel.LaunchMessage);
        Assert.False(viewModel.IsLaunching);
    }

    [Fact]
    public async Task PlayActiveInstance_InstanceDeletedAfterLoad_SaysItIsGone()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(instance.InstanceId);
        await viewModel.LoadAsync();
        await harness.Services.Instances.DeleteAsync(instance.InstanceId);

        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.LaunchInstanceMissing, viewModel.LaunchMessage);
        Assert.False(viewModel.IsLaunching);
    }

    [Fact]
    public async Task PlayActiveInstance_WhileTheStartIsWatched_KeepsTheMessageOnAnotherPage()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starter = new RunningStarter { Gate = gate };
        using var harness = await CreateAsync(starter);
        var viewModel = harness.ViewModel;
        var active = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        var other = (await harness.Services.Instances.CreateAsync("Other", InstanceSource.Custom.Value)).Instance;
        await harness.Services.Instances.SetActiveInstanceAsync(active.InstanceId);
        starter.GameLog = harness.Services.Paths.GetInstanceGameLogPath(active.InstanceId);
        await viewModel.LoadAsync();
        var launch = viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        await starter.Watched.Task.WaitAsync(TimeSpan.FromSeconds(30));

        await viewModel.Instances.Single(instance => instance.InstanceId == other.InstanceId).OpenCommand.ExecuteAsync(null);
        var watchedMessage = viewModel.LaunchMessage;
        gate.SetResult();
        await launch;

        Assert.Equal(harness.Localization.FormatLaunchStarting("StarMap"), watchedMessage);
        Assert.Equal(other.InstanceId, viewModel.SelectedInstance?.InstanceId);
    }

    [Fact]
    public async Task PlayWithoutModLoader_AfterACrash_ClearsTheWayOut()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true);
        await viewModel.LoadAsync();
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);
        Assert.True(viewModel.CanDisableBlamedMod);

        await viewModel.PlayWithoutModLoaderCommand.ExecuteAsync(null);

        Assert.NotNull(viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchOutput);
        Assert.False(viewModel.CanDisableBlamedMod);
        Assert.Null(viewModel.DisableBlamedModText);
    }

    [Fact]
    public async Task OpenInstance_AfterACrashOnHome_KeepsTheWayOutOnlyOnTheCrashedInstance()
    {
        using var harness = await CreateAsync();
        var viewModel = harness.ViewModel;
        await InstalledContent.AddAsync(harness, "KSArmory", activate: true);
        var other = (await harness.Services.Instances.CreateAsync("Other", InstanceSource.Custom.Value)).Instance;
        await viewModel.LoadAsync();
        await viewModel.PlayActiveInstanceCommand.ExecuteAsync(null);

        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);

        Assert.True(viewModel.CurrentWindowInstance);
        Assert.Equal(harness.Localization.FormatLaunchModBroke("KSArmory", "0.8.44", "StarMap"), viewModel.LaunchMessage);
        Assert.True(viewModel.CanDisableBlamedMod);

        await viewModel.Instances.Single(instance => instance.InstanceId == other.InstanceId).OpenCommand.ExecuteAsync(null);

        Assert.Null(viewModel.LaunchMessage);
        Assert.False(viewModel.HasLaunchOutput);
    }

    /// <summary>Hands out a loader process that keeps running, and writes <see cref="GameLog"/> once the launch is watched and <see cref="Gate"/> is open, like a game that started.</summary>
    private sealed class RunningStarter : IProcessStarter
    {
        public const int ProcessId = 4243;

        public string? GameLog { get; set; }

        public TaskCompletionSource? Gate { get; init; }

        public TaskCompletionSource Watched { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<LaunchPlan> Plans { get; } = [];

        public IStartedProcess Start(LaunchPlan plan)
        {
            Plans.Add(plan);
            return new RunningProcess(this);
        }

        /// <summary>Runs until <see cref="Kill"/>, which ends it with the exit code that Windows gives a process that was ended.</summary>
        private sealed class RunningProcess(RunningStarter owner) : IStartedProcess
        {
            private bool _killed;

            public int Id => ProcessId;

            public bool HasExited => _killed;

            public int? ExitCode => _killed ? -1 : null;

            public IReadOnlyList<string> RecentOutput => [];

            public void Kill() => _killed = true;

            public async Task<bool> WaitForExitAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
            {
                if (_killed)
                    return true;

                owner.Watched.TrySetResult();
                if (owner.Gate is { } gate)
                    await gate.Task;

                if (owner.GameLog is { } log)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(log)!);
                    File.WriteAllText(log, "KSA started.");
                }

                return false;
            }

            public void Dispose()
            {
            }
        }
    }

    /// <summary>A loader launcher that answers every launch with <paramref name="launched"/> and its watch with <paramref name="watched"/>.</summary>
    internal sealed class FixedLauncher(LaunchResult launched, LaunchResult? watched = null) : ILauncher
    {
        public int Launches { get; private set; }

        public LaunchResult Launch(Instance instance, ModMetadata? loader, IReadOnlyList<string>? arguments = null)
        {
            Launches++;
            return launched;
        }

        public Task<LaunchResult> WatchStartAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default) => Task.FromResult(watched ?? started);

        public Task<GameExit> WatchExitAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default) => Task.FromResult(GameExit.Unknown);

        public bool IsRunning(Guid instanceId) => false;
    }

    /// <summary>A loader launcher that answers the launches with <paramref name="results"/> in turn, and each watch with the started result.</summary>
    private sealed class SequenceLauncher(params LaunchResult[] results) : ILauncher
    {
        public int Launches { get; private set; }

        public int Watches { get; private set; }

        /// <summary>Runs when a watch starts.</summary>
        public Action? OnWatch { get; set; }

        public LaunchResult Launch(Instance instance, ModMetadata? loader, IReadOnlyList<string>? arguments = null) => results[Launches++];

        public Task<LaunchResult> WatchStartAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default)
        {
            Watches++;
            OnWatch?.Invoke();
            return Task.FromResult(started);
        }

        public Task<GameExit> WatchExitAsync(Instance instance, LaunchResult started, CancellationToken cancellationToken = default) => Task.FromResult(GameExit.Unknown);

        public bool IsRunning(Guid instanceId) => false;
    }

    internal sealed class FixedSharedProfileLauncher(SharedProfileLaunchResult result) : ISharedProfileLauncher
    {
        public SharedProfileLaunchResult Launch(IReadOnlyList<string>? arguments = null) => result;
    }

    /// <summary>Hands out a loader process that has already exited with the given code and output.</summary>
    private sealed class CrashingStarter(int exitCode, IReadOnlyList<string> output) : IProcessStarter
    {
        public IStartedProcess Start(LaunchPlan plan) => new CrashedProcess(exitCode, output);

        private sealed class CrashedProcess(int exitCode, IReadOnlyList<string> output) : IStartedProcess
        {
            public int Id => 4242;

            public bool HasExited => true;

            public int? ExitCode => exitCode;

            public IReadOnlyList<string> RecentOutput => output;

            public Task<bool> WaitForExitAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => Task.FromResult(true);

            public void Dispose()
            {
            }
        }
    }
}
