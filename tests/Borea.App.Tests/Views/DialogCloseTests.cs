using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;
using Borea.Core.Mods;
using Borea.Core.Updates;

namespace Borea.App.Tests.Views;

/// <summary>A press beside a dialog closes it as its close button does, except the three that only their buttons close.</summary>
[Collection(HeadlessCollection.Name)]
public sealed class DialogCloseTests
{
    [Fact]
    public async Task PressBesideTheNameModal_CancelsIt()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        viewModel.BeginCreateInstanceCommand.Execute(null);

        var open = await HeadlessApp.RunAsync(harness, () =>
        {
            var modal = new InstanceNameModal();
            var window = new Window { Width = 1280, Height = 832, DataContext = viewModel, Content = modal };
            window.Show();
            window.UpdateLayout();
            var card = modal.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Card");

            Press(window, card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height - 8), window)!.Value);
            var afterInside = viewModel.IsNameModalOpen;
            Press(window, new Point(10, 10));
            var result = (afterInside, AfterBackdrop: viewModel.IsNameModalOpen);
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal((true, false), open);
    }

    [Fact]
    public async Task PressBesideTheGitHubSignIn_KeepsItRunning()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        viewModel.IsGitHubSignInOpen = true;

        var open = await HeadlessApp.RunAsync(harness, () =>
        {
            var window = new Window { Width = 1280, Height = 832, DataContext = viewModel, Content = new GitHubSignInModal() };
            window.Show();
            window.UpdateLayout();
            Press(window, new Point(10, 10));
            var result = viewModel.IsGitHubSignInOpen;
            window.Close();
            return Task.FromResult(result);
        });

        Assert.True(open);
    }

    [Fact]
    public async Task PressBesideThePresetForm_KeepsItOpen()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        viewModel.IsCreatingGameSettingsPreset = true;

        var open = await HeadlessApp.RunAsync(harness, () =>
        {
            var window = new Window { Width = 1280, Height = 832, DataContext = viewModel, Content = new CreateGameSettingsPresetModal() };
            window.Show();
            window.UpdateLayout();
            Press(window, new Point(10, 10));
            var result = viewModel.IsCreatingGameSettingsPreset;
            window.Close();
            return Task.FromResult(result);
        });

        Assert.True(open);
    }

    /// <summary>The question comes by itself, so it takes the focus from the page, and neither a press beside it nor a key answers it.</summary>
    [Fact]
    public async Task TheRestartQuestion_TakesTheFocus_AndOnlyItsButtonsAnswerIt()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;

        var (focused, open, later) = await HeadlessApp.RunAsync(harness, async () =>
        {
            var window = new MainWindow { DataContext = viewModel, Width = 1280, Height = 832 };
            window.Show();
            await HeadlessApp.FramesAsync(5);
            viewModel.StagedSelfUpdate = new StagedSelfUpdate(ModVersion.Parse("999.0.0"), "folder", "borea", "borea.old", () => { }, () => { });
            await HeadlessApp.FramesAsync(5);
            var focus = (window.FocusManager!.GetFocusedElement() as Control)?.Name;

            Press(window, new Point(10, 10));
            foreach (var key in new[] { PhysicalKey.Enter, PhysicalKey.Escape })
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }

            await HeadlessApp.FramesAsync(5);
            var stays = viewModel.IsSelfUpdateQuestionOpen;
            viewModel.PostponeSelfUpdateCommand.Execute(null);
            var result = (focus, stays, viewModel.IsSelfUpdateQuestionOpen);
            window.Close();
            return result;
        });

        Assert.Equal(("PART_Scroll", true, false), (focused, open, later));
    }

    private static void Press(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }
}
