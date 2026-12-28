using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.Core.Instances;
using Borea.UI;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.Tests.Views;

/// <summary>
/// The actions that ask before they act, by a click on their button: the question opens
/// under its control, Cancel changes nothing, and the button in the question acts.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class ConfirmationQuestionTests
{
    [Fact]
    public async Task DeleteASettingsPreset_AsksUnderItsButton()
    {
        using var harness = await InstanceGameBuildTests.CreateWithKeptBuildAsync();
        var viewModel = harness.ViewModel;
        var source = Path.Combine(harness.Root, "source-settings.toml");
        File.WriteAllText(source, "[Graphics]\nQuality = \"high\"\n");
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
        await viewModel.ShowGameSettingsCommand.ExecuteAsync(null);
        await viewModel.WhenGameTabReopenRefreshedAsync();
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
