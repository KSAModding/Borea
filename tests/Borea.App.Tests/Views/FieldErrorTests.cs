using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;
using Borea.Core.Listings;
using Borea.UI;

namespace Borea.App.Tests.Views;

/// <summary>
/// A value that is not valid shows the error of its field under the box, on the real screens. The error stays while
/// the player types on and the value is still wrong, and goes with a valid one.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class FieldErrorTests
{
    private static readonly string TooLong = new('a', ListingDraft.AbstractLimit + 1);

    [Fact]
    public async Task Share_TheSentenceTheLicenseTheShortNameAndTheVersion()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);
        var text = harness.Localization;
        var editor = harness.ViewModel.ListingEditor;
        editor.SelectedShareLicense = editor.ShareLicenseChoices[^1];
        editor.IsShareMoreOptionsOpen = true;

        await CheckAsync(harness, new Typed(text.ShareOneSentence, TooLong, "A rover.", () => editor.ShareSentenceError),
            new Typed(text.ListingLicense, "my license", "MIT", () => editor.ShareLicenseError),
            new Typed(text.ShareShortName, "a rover", "Rover", () => editor.ShareIdError));

        using var publishing = await ShareHostShareTests.PictureHarnessAsync(false);
        var publish = publishing.ViewModel.ListingEditor;
        await publish.UploadToShareHostCommand.ExecuteAsync(Assert.Single(publish.ShareHostRows));
        publish.EditShareVersionCommand.Execute(null);

        await CheckAsync(publishing, new Typed(publishing.Localization.ListingShareHostVersion, "1.0", "1.0.0", () => publish.ShareVersionError));
    }

    [Fact]
    public async Task ChangeThePage_TheSentenceTheLicenseAndTheTags()
    {
        using var harness = await ShareHostShareTests.OwnedPageHarnessAsync();
        harness.ViewModel.ChangeContentOnHostCommand.Execute(null);
        var dialog = harness.ViewModel.ShareManage!;
        dialog.SelectedLicense = dialog.LicenseChoices[^1];

        await CheckAsync(harness, new Typed(harness.Localization.ShareOneSentence, TooLong, "A rover.", () => dialog.SentenceError),
            new Typed(harness.Localization.ListingLicense, "my license", "MIT", () => dialog.LicenseError),
            new Typed(harness.Localization.ListingTags, "big wheels!", "rover", () => dialog.TagsError));
    }

    [Fact]
    public async Task Steward_TheReasonsAndTheAuthorsRequest()
    {
        var session = new StewardSession();
        session.SignInDirectly();
        using var harness = await ViewModelHarness.CreateAsync(gitHub: session, indexStatusEditor: new FakeIndexStatusEditor(), releaseAmendments: new FakeReleaseAmendments());
        var viewModel = harness.ViewModel;
        await viewModel.WhenStewardRoleCheckedAsync();
        await viewModel.EnsureDiscoverLoadedAsync();
        await viewModel.OpenContentAsync(viewModel.DiscoverItems.First(item => item.ModId == "MeasureTools"));
        viewModel.AmendContentReleasesCommand.Execute(null);
        var amendment = viewModel.StewardAmendment!;
        await amendment.WhenDoneAsync();
        amendment.OnBehalfOfAuthor = true;

        await CheckAsync(harness, new Typed(harness.Localization.StewardAmendAuthorRequest, "ask me", "https://example.com/1", () => amendment.InvalidAuthorRequestText),
            new Typed(harness.Localization.StewardReason, "It\tbreaks", "It breaks.", () => amendment.InvalidReasonText));

        amendment.CloseCommand.Execute(null);
        viewModel.DelistContentCommand.Execute(null);
        var status = viewModel.StewardChange!;
        await status.WhenDoneAsync();

        await CheckAsync(harness, new Typed(harness.Localization.StewardReason, "It\tbreaks", "It breaks.", () => status.InvalidReasonText));
    }

    private sealed record Typed(string Field, string Wrong, string Right, Func<string?> Error);

    private static async Task CheckAsync(ViewModelHarness harness, params Typed[] fields)
    {
        var seen = await HeadlessApp.RunAsync(harness, async () =>
        {
            var window = new MainWindow { DataContext = harness.ViewModel, Width = 1280, Height = 2000 };
            window.Show();
            try
            {
                window.UpdateLayout();
                await HeadlessApp.FramesAsync(5);
                var seen = new List<(string Expected, string[] Shown)>();
                foreach (var field in fields)
                {
                    var box = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == field.Field);
                    box.Focus();
                    box.SelectAll();
                    foreach (var typed in new[] { field.Wrong, "!" })
                    {
                        window.KeyTextInput(typed);
                        await HeadlessApp.FramesAsync(2);
                        var error = field.Error();
                        Assert.NotNull(error);
                        seen.Add((error, Shown(window, box, error)));
                    }

                    box.SelectAll();
                    window.KeyTextInput(field.Right);
                    await HeadlessApp.FramesAsync(2);
                    Assert.Null(field.Error());
                    Assert.False(DataValidationErrors.GetHasErrors(box), field.Field);
                }

                return seen;
            }
            finally
            {
                window.DataContext = null;
                window.Close();
            }
        });

        Assert.All(seen, field => Assert.Equal([field.Expected], field.Shown));
    }

    /// <summary>The red words that say the error, all of which the field of the box draws.</summary>
    private static string[] Shown(Window window, TextBox box, string error)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return DataValidationErrors.GetHasErrors(box)
            ? [.. window.GetVisualDescendants().OfType<TextBlock>().Where(words => words.IsEffectivelyVisible && words.Text == error && words.Classes.Contains("danger")).Select(words => box.FindAncestorOfType<Field>()!.IsVisualAncestorOf(words) ? error : "outside")]
            : ["no error"];
    }
}
