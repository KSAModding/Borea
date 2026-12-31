using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.Core.Dependencies;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.UI;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.Tests.Views;

/// <summary>
/// The actions that ask before they act, by a click on their button or when the app finds a reason: the question opens
/// under its control, Cancel changes nothing, and the button in the question acts.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class ConfirmationQuestionTests
{
    [Fact]
    public async Task DeleteABackup_AsksUnderItsButton()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "MeasureTools", activate: true);
        var backup = Directory.CreateDirectory(Path.Combine(harness.Services.Paths.GetBackupsRoot(), instance.InstanceId.ToString(), "saves", "Orbit-2026-09-01T080000Z")).FullName;
        File.WriteAllText(Path.Combine(backup, "meta.toml"), "name = \"Orbit\"\nupdated = 2026-08-01T14:34:32.4054896\nversion = \"v2026.8.3.5117\"\n");
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        await viewModel.ShowInstanceGameDataCommand.ExecuteAsync(null);
        var row = Assert.Single(viewModel.BackupItems);

        await AskAsync(harness, row, harness.Localization.LibraryDelete, harness.Localization.BackupDeleteConfirm, row.DeleteCommand, () => Directory.Exists(backup));

        Assert.False(Directory.Exists(backup));
    }

    [Fact]
    public async Task DeleteASettingsPreset_AsksUnderItsButton()
    {
        using var harness = await InstanceGameBuildTests.CreateWithKeptBuildAsync();
        var viewModel = harness.ViewModel;
        var source = Guid.NewGuid();
        Directory.CreateDirectory(harness.Services.Paths.GetInstanceRoot(source));
        File.WriteAllText(harness.Services.Paths.GetInstanceSettingsPath(source), "[Graphics]\nQuality = \"high\"\n");
        await harness.Services.GameSettingsPresets.SaveAsync("Full screen", harness.Services.InstalledVersion.GetInstalledVersion()!.Version!.Value, source);
        await ShowGameSettingsAsync(viewModel);
        await viewModel.LoadGameSettingsPresetsAsync();
        var row = Assert.Single(viewModel.SavedGameSettingsPresets);

        await AskAsync(harness, row, harness.Localization.LibraryDelete, harness.Localization.SettingsPresetsDeleteConfirm, row.DeleteCommand, () => viewModel.SavedGameSettingsPresets.Contains(row));

        Assert.Empty(viewModel.SavedGameSettingsPresets);
    }

    [Fact]
    public async Task DeleteAKeptGameBuild_AsksUnderItsButton()
    {
        using var harness = await InstanceGameBuildTests.CreateWithKeptBuildAsync();
        var viewModel = harness.ViewModel;
        await ShowGameSettingsAsync(viewModel);
        await viewModel.WhenKeptGameBuildsLoadedAsync();
        var row = Assert.Single(viewModel.KeptGameBuilds);

        await AskAsync(harness, row, harness.Localization.LibraryDelete, row.RemoveConfirmText, row.RemoveCommand, () => Directory.Exists(row.Folder));

        Assert.Empty(viewModel.KeptGameBuilds);
        Assert.False(Directory.Exists(row.Folder));
    }

    [Fact]
    public async Task AKeptGameBuildThatIsBeingDeleted_SaysSoInPlaceOfItsButton()
    {
        using var harness = await InstanceGameBuildTests.CreateWithKeptBuildAsync();
        var viewModel = harness.ViewModel;
        await ShowGameSettingsAsync(viewModel);
        await viewModel.WhenKeptGameBuildsLoadedAsync();
        var row = Assert.Single(viewModel.KeptGameBuilds);

        var (before, during) = await InWindowAsync(harness, window =>
        {
            (bool Button, bool Text) Shown() => (Asking(window, row, harness.Localization.LibraryDelete).Any(),
                window.GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text == row.RemovingText));
            var idle = Shown();
            row.IsRemoving = true;
            window.UpdateLayout();
            var removing = Shown();
            row.IsRemoving = false;
            return Task.FromResult((idle, removing));
        });

        Assert.Equal((true, false), before);
        Assert.Equal((false, true), during);
    }

    [Fact]
    public async Task RemoveALoaderVersion_AsksUnderItsButton()
    {
        var (harness, viewModel, _) = await LoaderUpdateTests.CreateWithTwoVersionsAsync();
        using var _ = harness;
        await ShowGameSettingsAsync(viewModel);
        var row = viewModel.LoaderVersionItems.Single(item => item.CanRemove);

        await AskAsync(harness, row, harness.Localization.ContentRemove, harness.Localization.SettingsLoaderRemoveConfirm, row.RemoveCommand, () => Directory.Exists(row.Version.DirectoryPath));

        Assert.False(Directory.Exists(row.Version.DirectoryPath));
    }

    /// <summary>Forget leaves the folder of the player alone, so there is nothing to ask.</summary>
    [Fact]
    public async Task ForgetALoaderFolderOfThePlayer_DoesNotAsk()
    {
        using var harness = await LoaderUpdateTests.CreateAsync(adoptedOutsideTheLoaders: true);
        var viewModel = harness.ViewModel;
        await ShowGameSettingsAsync(viewModel);
        var row = Assert.Single(viewModel.LoaderVersionItems);
        Assert.True(row.IsAdopted);

        await InWindowAsync(harness, async window =>
        {
            var forget = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible && button.DataContext == row);
            Assert.Null(forget.Flyout);
            await ClickAsync(window, forget, () => row.RemoveCommand.ExecutionTask is not null);
            await row.RemoveCommand.ExecutionTask!;
            return true;
        });

        Assert.Empty(viewModel.LoaderVersionItems);
        Assert.True(Directory.Exists(row.Version.DirectoryPath));
    }

    [Fact]
    public async Task RemoveMissingModsFromTheList_AsksUnderItsButton()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        Directory.Delete(Path.Combine(harness.Services.Paths.GetInstanceModsFolder(instance.InstanceId), "MeasureTools"), recursive: true);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var notice = viewModel.MissingContent!;

        await AskAsync(harness, viewModel, harness.Localization.ContentRemoveFromList, harness.Localization.ContentRemoveFromListConfirm, notice.DropCommand, () => viewModel.MissingContent == notice);

        Assert.Null(viewModel.MissingContent);
        Assert.Empty((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
    }

    [Fact]
    public async Task EndTheGame_AsksUnderItsButton()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "MeasureTools", activate: true);
        await viewModel.LoadAsync();
        viewModel.LaunchMessage = harness.Localization.LaunchAlreadyRunning;
        viewModel.HasLaunchFailed = true;
        viewModel.LaunchRunningInstanceId = instance.InstanceId;

        await AskAsync(harness, viewModel, harness.Localization.LaunchEndGame, harness.Localization.LaunchEndGameConfirm, viewModel.EndRunningGameCommand, () => viewModel.ShowsEndGame);

        Assert.False(viewModel.ShowsEndGame);
        Assert.NotEqual(harness.Localization.LaunchAlreadyRunning, viewModel.LaunchMessage);
    }

    [Fact]
    public async Task RemoveAModOnItsPage_AsksUnderItsButton()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        await viewModel.DiscoverItems.Single(item => item.ModId == "MeasureTools").OpenCommand.ExecuteAsync(null);
        var mod = viewModel.SelectedContent!;

        await AskedAsync(harness, () => Run(mod.BeginRemoveCommand), () => mod.IsConfirmingRemove, () => mod.RemoveConfirmText, mod.ConfirmRemoveCommand);

        Assert.Empty((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
    }

    [Fact]
    public async Task RemoveAModInTheList_AsksUnderItsMenu_AndTurnsTheActionsOffMeanwhile()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = await InstalledContent.AddAsync(harness, "MeasureTools", activate: true, ownership: ModInstallOwnership.Borea);
        await viewModel.LoadAsync();
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var row = viewModel.ContentGroups.SelectMany(group => group.Items).Single();
        var enabled = new List<bool>();

        await AskedAsync(harness, () => Run(row.BeginRemoveCommand), () => row.IsConfirmingRemove, () => row.RemoveConfirmText, row.ConfirmRemoveCommand, (window, _) => WatchMenuButton(window, row, enabled));

        Assert.Contains(false, enabled);
        Assert.Empty((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
    }

    [Fact]
    public async Task RemoveAVehicleWithChangedFiles_AsksOnceMore_AndNamesTheFiles()
    {
        using var harness = await UserContentViewModelTests.VehicleHarnessAsync();
        var viewModel = harness.ViewModel;
        var instance = await UserContentViewModelTests.ActiveInstanceWithRoverAsync(harness);
        var folder = Path.Combine(harness.Services.Paths.GetInstanceVehiclesFolder(instance.InstanceId), "Example Rover");
        File.WriteAllText(Path.Combine(folder, "vehicle.xml"), "<Vehicle edited=\"yes\" />");
        viewModel.SetMainWindowDiscover();
        viewModel.ShowDiscoverVehiclesCommand.Execute(null);
        var row = Assert.Single(viewModel.DiscoverItems);

        await InWindowAsync(harness, async window =>
        {
            row.BeginRemoveCommand.Execute(null);
            await ClickAsync(window, (await QuestionAsync(window, row.RemoveConfirmText))[1], () => row.ConfirmRemoveCommand.ExecutionTask is not null);
            await row.ConfirmRemoveCommand.ExecutionTask!;
            Assert.True(Directory.Exists(folder));

            await ClickAsync(window, (await QuestionAsync(window, harness.Localization.FormatContentRemoveChanged("Example Rover", "vehicle.xml")))[1], () => !Directory.Exists(folder));
            await row.ConfirmRemoveCommand.ExecutionTask!;
            return true;
        });

        Assert.False(Directory.Exists(folder));
        Assert.False(row.IsConfirmingRemove);
    }

    [Fact]
    public async Task LetBoreaManageAMod_AsksUnderItsMenu_WithTheChoiceToInstallWhatItNeeds()
    {
        const string own = ViewModelHarness.FakeSpaceDock.OwnId;
        using var harness = await ViewModelHarness.CreateAsync(respond: ContentUpdateTests.ServeArchive);
        harness.SpaceDock.Releases.AddRange([ContentUpdateTests.Release("1.0.0", dependencies: [new ModDependency("library", ModDependencyKind.Required)]), ContentUpdateTests.Release("1.0.0", modId: "library")]);
        var instance = await InstalledContent.AddAsync(harness, own, activate: true, version: "1.0.0");
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var row = harness.ViewModel.ContentGroups.SelectMany(group => group.Items).Single();

        await AskedAsync(harness, () => Run(row.BeginManageCommand), () => row.IsConfirmingManage, () => row.ManageConfirmText, row.ConfirmManageCommand, async (window, question) =>
        {
            var choice = Assert.Single(question.GetVisualDescendants().OfType<CheckBox>(), box => box.IsEffectivelyVisible);
            Assert.True(choice.IsChecked);
            await ClickAsync(window, choice, () => !row.InstallManageDependencies);
        });

        var managed = Assert.Single((await harness.Services.Instances.GetByIdAsync(instance.InstanceId))!.Mods);
        Assert.Equal(ModInstallOwnership.Borea, managed.Ownership);
    }

    [Fact]
    public async Task DisableAModThatAVehicleNeeds_AsksUnderItsSwitch()
    {
        using var harness = await UserContentViewModelTests.VehicleHarnessAsync(dependencies: UserContentFixtures.Required("AdvancedFlightComputer"));
        var viewModel = harness.ViewModel;
        var instance = await UserContentViewModelTests.InstanceWithAfcAndRoverAsync(harness);
        await viewModel.ActiveInstance!.OpenCommand.ExecuteAsync(null);
        var row = viewModel.ContentGroups.SelectMany(group => group.Items).Single(item => item.ModId == "AdvancedFlightComputer");

        await AskedAsync(harness, () =>
        {
            row.IsEnabled = false;
            return Run(row.ToggleEnabledCommand);
        }, () => row.IsConfirmingDisable, () => row.DisableConfirmText!, row.ConfirmDisableCommand);

        Assert.False(await harness.Services.ModState.IsActiveAsync(instance.InstanceId, "AdvancedFlightComputer"));
    }

    [Fact]
    public async Task ReplaceAFolderOfThePlayer_AsksUnderItsMenu()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        ManualInstallsViewModelTests.WriteForeignMod(harness, instance, "KSArmory");
        await viewModel.LoadAsync();
        await viewModel.Instances.Single().OpenCommand.ExecuteAsync(null);
        var row = Assert.Single(viewModel.ManualInstallItems);

        await AskedAsync(harness, () => Run(row.BeginReplaceCommand), () => row.IsConfirmingReplace, () => row.ReplaceWarningText, row.ConfirmReplaceCommand);

        Assert.True(row.PendingPlan is not null || row.InstallError is not null);
    }

    [Fact]
    public async Task DeleteAndReplaceASave_AskUnderItsMenu()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var first = (await harness.Services.Instances.CreateAsync("First", InstanceSource.Custom.Value)).Instance;
        var second = (await harness.Services.Instances.CreateAsync("Second", InstanceSource.Custom.Value)).Instance;
        var source = harness.Services.Paths.GetInstanceSavesFolder(first.InstanceId);
        var target = harness.Services.Paths.GetInstanceSavesFolder(second.InstanceId);
        WriteSave(source, 300);
        WriteSave(target, 20);
        await viewModel.LoadAsync();
        await viewModel.Instances.Single(item => item.Name == "First").OpenCommand.ExecuteAsync(null);
        var row = Assert.Single(viewModel.SavesSection.Items);
        var enabled = new List<bool>();

        await AskedAsync(harness, () =>
        {
            row.BeginCopyCommand.Execute(null);
            return Run(row.CopyCommand);
        }, () => row.IsConfirmingReplace, () => harness.Localization.FormatGameSaveReplace("Orbit", "Second"), row.ConfirmReplaceCommand, (window, _) => WatchMenuButton(window, row, enabled));
        Assert.Equal([false, true], enabled);
        Assert.Equal(300, new FileInfo(Path.Combine(target, "Orbit", "universe.xml")).Length);

        await AskedAsync(harness, () => Run(row.BeginDeleteCommand), () => row.IsConfirmingDelete, () => row.DeleteConfirmText, row.ConfirmDeleteCommand);
        Assert.False(Directory.Exists(Path.Combine(source, "Orbit")));
    }

    [Fact]
    public async Task RestoreABackupOverASave_AsksUnderItsButton()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        var saves = harness.Services.Paths.GetInstanceSavesFolder(instance.InstanceId);
        WriteSave(saves, 300);
        await harness.Services.GameSaves.DeleteAsync(instance.InstanceId, Assert.Single(await harness.Services.GameSaves.ListAsync(instance.InstanceId, GameSaveKind.Save)));
        WriteSave(saves, 20);
        await viewModel.LoadAsync();
        await viewModel.Instances.Single().OpenCommand.ExecuteAsync(null);
        await viewModel.ShowInstanceGameDataCommand.ExecuteAsync(null);
        var row = Assert.Single(viewModel.BackupItems);

        await AskedAsync(harness, () => Run(row.RestoreCommand), () => row.IsConfirmingReplace, () => row.ReplaceText, row.ConfirmReplaceCommand);

        Assert.Equal(300, new FileInfo(Path.Combine(saves, "Orbit", "universe.xml")).Length);
    }

    [Fact]
    public async Task CopyASaveThatTheInstanceHas_AsksUnderCopy_AndCancelKeepsTheChooser()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var instance = (await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value)).Instance;
        var saves = harness.Services.Paths.GetInstanceSavesFolder(instance.InstanceId);
        WriteSave(Path.Combine(harness.Services.Paths.GetSharedProfileRoot(), "saves"), 300);
        WriteSave(saves, 20);
        await viewModel.LoadAsync();
        await viewModel.Instances.Single().OpenCommand.ExecuteAsync(null);
        var section = viewModel.SavesSection;
        await section.BeginCopyFromProfileCommand.ExecuteAsync(null);
        section.ProfileItems.Single().IsSelected = true;

        await AskedAsync(harness, () =>
        {
            Assert.True(section.IsChoosingFromProfile);
            return Run(section.CopyFromProfileCommand);
        }, () => section.IsConfirmingProfileReplace, () => harness.Localization.GameSaveProfileReplace, section.ReplaceFromProfileCommand);

        Assert.Equal(300, new FileInfo(Path.Combine(saves, "Orbit", "universe.xml")).Length);
    }

    /// <summary>
    /// Lets the app ask with <paramref name="begin"/>, cancels, asks again and clicks outside, then asks once more and confirms.
    /// </summary>
    private static Task AskedAsync(ViewModelHarness harness, Func<Task> begin, Func<bool> asked, Func<string> question, IAsyncRelayCommand confirm, Func<Window, Control, Task>? answer = null) =>
        InWindowAsync(harness, async window =>
        {
            await begin();
            await ClickAsync(window, (await QuestionAsync(window, question()))[0], () => !asked());
            Assert.False(asked());

            await begin();
            await QuestionAsync(window, question());
            window.MouseDown(new Point(2, 2), MouseButton.Left);
            window.MouseUp(new Point(2, 2), MouseButton.Left);
            await HeadlessApp.FramesUntilAsync(() => !asked());
            Assert.False(asked());
            Assert.Null(confirm.ExecutionTask);

            await begin();
            var actions = await QuestionAsync(window, question());
            if (answer is not null)
                await answer(window, actions[0].GetVisualAncestors().OfType<FlyoutPresenter>().Single());
            await ClickAsync(window, actions[1], () => confirm.ExecutionTask is not null);
            await confirm.ExecutionTask!;
            Assert.False(asked());
            return true;
        });

    /// <summary>The two buttons of the open question with these words.</summary>
    private static async Task<List<Button>> QuestionAsync(Window window, string question)
    {
        FlyoutPresenter? Open() => window.GetVisualDescendants().OfType<FlyoutPresenter>().SingleOrDefault(presenter =>
            presenter.IsEffectivelyVisible && presenter.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == question));
        await HeadlessApp.FramesUntilAsync(() => Open() is not null);
        var actions = Open()!.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.Content is string).ToList();
        Assert.Equal(2, actions.Count);
        return actions;
    }

    /// <summary>Notes each time the menu button of the row turns on or off.</summary>
    private static Task WatchMenuButton(Window window, object row, List<bool> enabled)
    {
        var button = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible && button.Flyout is MenuFlyout && button.DataContext == row);
        button.PropertyChanged += (_, change) =>
        {
            if (change.Property == InputElement.IsEffectivelyEnabledProperty)
                enabled.Add(change.GetNewValue<bool>());
        };
        return Task.CompletedTask;
    }

    private static async Task Run(System.Windows.Input.ICommand command)
    {
        command.Execute(null);
        if (command is IAsyncRelayCommand { ExecutionTask: { } running })
            await running;
    }

    private static void WriteSave(string saves, int bytes)
        => GameSavesViewModelTests.WriteItem(saves, "Orbit", "2026-08-01T14:34:32.4054896", "v2026.8.3.5117", bytes);

    /// <summary>
    /// Clicks the button that asks, cancels, asks again and confirms. <paramref name="untouched"/> tells that nothing
    /// happened yet, and holds until the confirm.
    /// </summary>
    private static Task AskAsync(ViewModelHarness harness, object row, string text, string question, IAsyncRelayCommand command, Func<bool> untouched) =>
        InWindowAsync(harness, async window =>
        {
            var button = Assert.Single(Asking(window, row, text));
            var flyout = (ConfirmationFlyout)button.Flyout!;

            await ClickAsync(window, button, () => flyout.IsOpen);
            Assert.True(flyout.IsOpen);
            Assert.Equal(question, flyout.Text);
            Assert.Equal([harness.Localization.LibraryCancel, text], flyout.Actions.Cast<Button>().Select(action => action.Content));

            await ClickAsync(window, (Button)flyout.Actions[0], () => !flyout.IsOpen);
            Assert.False(flyout.IsOpen);
            Assert.Null(command.ExecutionTask);
            Assert.True(untouched());

            await ClickAsync(window, button, () => flyout.IsOpen);
            Assert.True(untouched());
            await ClickAsync(window, (Button)flyout.Actions[1], () => !flyout.IsOpen);
            Assert.False(flyout.IsOpen);
            await command.ExecutionTask!;
            return true;
        });

    private static IEnumerable<Button> Asking(Window window, object row, string text) =>
        window.GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible && button.Flyout is ConfirmationFlyout && button.DataContext == row && Equals(button.Content, text));

    private static async Task ShowGameSettingsAsync(MainViewModel viewModel)
    {
        await viewModel.LoadAsync();
        viewModel.SetMainWindowSettings();
        await viewModel.WhenGameTabReopenRefreshedAsync();
        await viewModel.ShowGameSettingsCommand.ExecuteAsync(null);
    }

    private static Task<T> InWindowAsync<T>(ViewModelHarness harness, Func<Window, Task<T>> body) =>
        HeadlessApp.RunAsync(harness, async () =>
        {
            var window = new MainWindow { DataContext = harness.ViewModel, Width = 1280, Height = 832 };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(5);
                return await body(window);
            }
            finally
            {
                window.DataContext = null;
                window.Close();
            }
        });

    private static async Task ClickAsync(Window window, Control button, Func<bool> done)
    {
        button.BringIntoView();
        await HeadlessApp.FramesAsync(10);
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        await HeadlessApp.FramesUntilAsync(done);
    }
}
