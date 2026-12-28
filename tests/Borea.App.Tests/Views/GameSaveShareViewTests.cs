using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.App.Views.Pages;
using Borea.App.Views.Share;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.Core.Sharing;
using Borea.UI;
using Banner = Borea.UI.Banner;
using ContentPage = Borea.App.Views.Pages.ContentPage;
using PageBodyPanel = Borea.UI.PageBodyPanel;

namespace Borea.App.Tests.Views;

/// <summary>Share on the row and in the menu of a vehicle, the steps it opens on the listing page, the card that starts them, and the card of the full form.</summary>
[Collection(HeadlessCollection.Name)]
public sealed class GameSaveShareViewTests
{
    [Fact]
    public async Task VehicleMenu_ShowsShareOnlyOnceTheIndexAcceptsVehicles()
    {
        using var gated = await ViewModelHarness.CreateAsync(respond: GameSaveShareTests.Gated);
        using var ungated = await ViewModelHarness.CreateAsync();
        foreach (var harness in new[] { gated, ungated })
        {
            await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
            await GameSaveShareTests.OpenAsync(harness);
        }

        Assert.DoesNotContain(gated.Localization.GameSaveShare, await VehicleMenuAsync(gated));
        Assert.Contains(ungated.Localization.GameSaveShare, await VehicleMenuAsync(ungated));
    }

    [Fact]
    public async Task RowButton_ShowsOnlyForAnOwnIdleItemThatTheIndexAccepts()
    {
        using var gated = await ViewModelHarness.CreateAsync(respond: GameSaveShareTests.Gated);
        using var ungated = await ViewModelHarness.CreateAsync();
        foreach (var harness in new[] { gated, ungated })
        {
            await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
            await GameSaveShareTests.OpenAsync(harness);
        }

        var whenGated = await RowButtonShowsAsync(gated, _ => { });
        var whenAccepted = await RowButtonShowsAsync(ungated, _ => { });
        var whileChoosingTarget = await RowButtonShowsAsync(ungated, row => row.IsChoosingTarget = true);
        var afterChoosingTarget = await RowButtonShowsAsync(ungated, row => row.IsChoosingTarget = false);
        var withRecord = await RowButtonShowsAsync(ungated, row => row.ShowRecord(new InstalledContentRecord(Release, row.FolderName, DateTimeOffset.UnixEpoch, new Dictionary<string, string>()), listing: null, newer: null));

        Assert.False(whenGated);
        Assert.True(whenAccepted);
        Assert.False(whileChoosingTarget);
        Assert.True(afterChoosingTarget);
        Assert.False(withRecord);
    }

    [Fact]
    public async Task ListingStart_ItsFirstCardOpensTheFirstStepOnVehicles_AndTheCardsTakeTheRoomOfTheSidePanel()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await harness.ViewModel.OpenListingAsync();
        harness.ViewModel.ShowDiscoverSavesCommand.Execute(null);

        var (firstHeading, hadSidePanel, hasSidePanel) = await HeadlessApp.RunAsync(harness, async () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var body = page.GetVisualDescendants().OfType<PageBodyPanel>().First();
            var hadPanel = body.HasSidePanel;
            var heading = page.GetVisualDescendants().OfType<TextBlock>().First(text => text.IsEffectivelyVisible && text.Classes.Contains("heading-md")).Text;
            Assert.Single(page.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible && button.Command == harness.ViewModel.ShareFromListingStartCommand);
            await harness.ViewModel.ShareFromListingStartCommand.ExecuteAsync(null);
            window.UpdateLayout();
            var hasPanel = body.HasSidePanel;
            window.Close();
            return (heading, hadPanel, hasPanel);
        });

        Assert.Equal(harness.Localization.ListingShareCardTitle, firstHeading);
        Assert.False(hadSidePanel);
        Assert.True(hasSidePanel);
        var editor = harness.ViewModel.ListingEditor;
        Assert.True(editor.IsShareChoose);
        Assert.True(editor.IsShareChooseVehicle);
    }

    [Fact]
    public async Task ListingStart_TheCardFollowsTheGate_AndOpensOnTheTypeThatTheIndexAccepts()
    {
        using var noVehicles = await ViewModelHarness.CreateAsync(respond: request => GameSaveShareTests.GatedOn(request, "vehicle"));
        using var noTypes = await ViewModelHarness.CreateAsync(respond: GameSaveShareTests.Gated);
        await noVehicles.ViewModel.OpenListingAsync();
        await noTypes.ViewModel.OpenListingAsync();

        Assert.True(await StartCardShowsAsync(noVehicles));
        Assert.False(await StartCardShowsAsync(noTypes));

        await noVehicles.ViewModel.ShareFromListingStartCommand.ExecuteAsync(null);
        Assert.True(noVehicles.ViewModel.ListingEditor.IsShareChooseSave);
    }

    [Fact]
    public async Task ListingPage_AfterShare_ShowsTheDescribeStepWithItsOwnHeadingAndSidePanel()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);

        var texts = await PageTextsAsync(harness);

        var localization = harness.Localization;
        Assert.Contains(localization.GameSaveShare, texts);
        Assert.Contains(localization.ShareFlowTitle, texts);
        Assert.Contains(localization.ShareFlowIntro, texts);
        Assert.Contains(localization.ShareDescribeVehicle, texts);
        Assert.Contains(localization.ShareNext, texts);
        Assert.Contains(localization.NavigationBack, texts);
        Assert.Contains(localization.ShareChange, texts);
        Assert.Contains(harness.ViewModel.ListingEditor.ShareNextReason, texts);
        Assert.Contains(localization.ShareEditAll, texts);
        Assert.Contains(localization.SharePreviewVehicle, texts);
        Assert.Contains(localization.SharePreviewSentence, texts);
        Assert.Contains(localization.ShareStepChoose, texts);
        Assert.DoesNotContain(localization.DiscoverListYourMod, texts);
        Assert.DoesNotContain(localization.ListingShareHeading, texts);
        Assert.DoesNotContain(localization.ListingSteps, texts);
        Assert.DoesNotContain(localization.ListingErrorsHeading, texts);
        Assert.DoesNotContain(localization.ShareShortName, texts);
        var editor = harness.ViewModel.ListingEditor;
        Assert.Contains(localization.ShareModsHeading, texts);
        Assert.Contains(localization.ShareModsVehicleHint, texts);
        Assert.Contains(editor.Dependencies.Single().ModName, texts);
        Assert.Contains(editor.Dependencies.Single().ShareVersionText, texts);
        Assert.Contains(localization.ListingRemove, texts);
        Assert.Contains(editor.Dependencies.Single().NoteText, texts);
        Assert.Contains(editor.ShareNotes.Single(), texts);
        Assert.Contains(localization.ShareAddMod, texts);
        Assert.Contains(localization.DiscoverSearchPlaceholder, texts);
        Assert.DoesNotContain(localization.ListingShareHint, texts);
        Assert.DoesNotContain(localization.ShareModsNone, texts);
        Assert.DoesNotContain(localization.ShareModProblem, texts);
    }

    [Theory]
    [InlineData(920)]
    [InlineData(1520)]
    [InlineData(1920)]
    public async Task DescribeStep_TakesTheWidthOfTheBody_AndTheTitleRowEndsWhereTheStepEnds(double width)
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);

        var (place, step, startOver) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = width, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var body = page.GetVisualDescendants().OfType<PageBodyPanel>().First();
            var describe = page.GetVisualDescendants().OfType<ShareDescribeStep>().Single();
            var button = page.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && button.Command == harness.ViewModel.ListingEditor.StartOverCommand);
            // a body with one child, beside a side panel and as wide as the page's, shows where a body sits
            var mark = new Border();
            var empty = new PageBodyPanel { HasSidePanel = true, Children = { mark } };
            empty.Measure(body.Bounds.Size);
            empty.Arrange(new Rect(body.Bounds.Size));
            var found = (mark.Bounds, BoundsIn(describe, body), BoundsIn(button, body));
            window.Close();
            return Task.FromResult(found);
        });

        Assert.Equal(place.Left, step.Left, 1);
        Assert.Equal(place.Width, step.Width, 1);
        Assert.Equal(step.Right, startOver.Right, 1);
    }

    [Fact]
    public async Task ChooseStep_WithAListTallerThanTheWindow_ShowsNextAtTheTopOfTheList()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var instance = await GameSaveShareTests.CreateInstanceAsync(harness, "Rover 01");
        var vehicles = harness.Services.Paths.GetInstanceVehiclesFolder(instance);
        foreach (var number in Enumerable.Range(2, 11))
        {
            var copy = Directory.CreateDirectory(Path.Combine(vehicles, $"Rover {number:00}")).FullName;
            foreach (var file in Directory.GetFiles(Path.Combine(vehicles, "Rover 01")))
                File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.OpenShareFlowAsync(GameSaveKind.Vehicle);
        await harness.ViewModel.ListingEditor.ShareChooseLoad;
        await harness.ViewModel.ListingEditor.ShareRowCompare;

        var (scrolls, step, next, height) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1000, Height = 700, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var scroller = page.FindControl<ScrollViewer>("PageScroller")!;
            var choose = page.GetVisualDescendants().OfType<ShareChooseStep>().Single();
            var button = page.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && button.Command == harness.ViewModel.ListingEditor.ContinueShareChooseCommand);
            var found = (scroller.Extent.Height > scroller.Viewport.Height + 200, BoundsIn(choose, page), BoundsIn(button, page), page.Bounds.Height);
            window.Close();
            return Task.FromResult(found);
        });

        Assert.True(scrolls);
        Assert.True(next.Bottom <= height, $"Next ends at {next.Bottom}, below the page height {height}.");
        Assert.Equal(step.Left, next.Left, 1);
    }

    [Fact]
    public async Task ChooseStep_WithNoVehiclesAndNoDraftBehind_ShowsNoActionBar()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value);
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.OpenShareFlowAsync(GameSaveKind.Vehicle);
        await harness.ViewModel.ListingEditor.ShareChooseLoad;

        var showsBar = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1000, Height = 700, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var found = page.GetVisualDescendants().OfType<ShareActionBar>().Single().IsEffectivelyVisible;
            window.Close();
            return Task.FromResult(found);
        });

        Assert.Equal(harness.Localization.ShareNoVehicles, harness.ViewModel.ListingEditor.ShareChooseEmptyText);
        Assert.False(showsBar);
    }

    [Fact]
    public async Task PublishStep_KeepsThePublicNoticeRightAbovePublish_OutsideTheScroller()
    {
        using var harness = await ShareHostShareTests.PictureHarnessAsync(publish: false);
        var editor = harness.ViewModel.ListingEditor;
        await editor.UploadToShareHostCommand.ExecuteAsync(Assert.Single(editor.ShareHostRows));
        Assert.True(editor.HasShareUpload);

        var (inScroller, notice, publish, height) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1000, Height = 600, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var scroller = page.FindControl<ScrollViewer>("PageScroller")!;
            var text = page.GetVisualDescendants().OfType<TextBlock>().Single(text => text.IsEffectivelyVisible && text.Text == editor.SharePublicNoticeText);
            var button = page.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && button.Command == editor.PublishToShareHostCommand);
            var found = (scroller.IsVisualAncestorOf(text), BoundsIn(text, page), BoundsIn(button, page), page.Bounds.Height);
            window.Close();
            return Task.FromResult(found);
        });

        Assert.False(inScroller);
        Assert.True(notice.Bottom <= publish.Top, $"The notice ends at {notice.Bottom}, below the top {publish.Top} of Publish.");
        Assert.True(publish.Bottom <= height, $"Publish ends at {publish.Bottom}, below the page height {height}.");
    }

    [Fact]
    public async Task DoneStep_KeepsOpenPageInViewAsItsMainAction()
    {
        using var harness = await ShareHostShareTests.PublishedHarnessAsync();
        var editor = harness.ViewModel.ListingEditor;

        var (inScroller, isMain, open, height) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1000, Height = 500, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var scroller = page.FindControl<ScrollViewer>("PageScroller")!;
            var button = page.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && button.Command == editor.OpenShareDonePageCommand);
            var found = (scroller.IsVisualAncestorOf(button), button.Classes.Contains("primary") && button.Classes.Contains("large"), BoundsIn(button, page), page.Bounds.Height);
            window.Close();
            return Task.FromResult(found);
        });

        Assert.False(inScroller);
        Assert.True(isMain);
        Assert.True(open.Bottom <= height, $"Open page ends at {open.Bottom}, below the page height {height}.");
    }

    [Fact]
    public async Task ChooseStep_ShowsTheRowsWithTheirChipsAndTheNoteOfTheSelectedRow()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var instance = await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.RecordAsync(harness, instance, Path.Combine(harness.Services.Paths.GetInstanceVehiclesFolder(instance), "Example Rover"));
        await harness.Services.Instances.SetActiveInstanceAsync(instance);
        harness.IsGameProcessRunning = () => true;
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.OpenShareFlowAsync(GameSaveKind.Vehicle);
        await harness.ViewModel.ListingEditor.ShareRowCompare;

        var texts = await PageTextsAsync(harness);

        var localization = harness.Localization;
        Assert.Contains(localization.ShareChooseHeading, texts);
        Assert.Contains(localization.ShareChooseHint, texts);
        Assert.Contains(localization.ContentTypeVehicle, texts);
        Assert.Contains(localization.ContentTypeSave, texts);
        Assert.Contains(localization.ShareGameRunning, texts);
        Assert.Contains("Main", texts);
        Assert.Contains(localization.LibraryActiveHeading, texts);
        Assert.Contains("Example Rover", texts);
        Assert.Contains(localization.FormatSharePickFrom("ExampleRover"), texts);
        Assert.Contains(localization.FormatShareUnchangedCopy("ExampleRover"), texts);
        Assert.Contains(localization.ShareNext, texts);
        Assert.DoesNotContain(localization.ShareSaveHoldsAll, texts);
        Assert.DoesNotContain(localization.SharePreviewVehicle, texts);
        Assert.DoesNotContain(localization.NavigationBack, texts);
    }

    [Fact]
    public async Task ChooseStep_OnAPageThatStandsBeforeTheInstancesLoad_OffersNoNewInstanceWhenOneExists()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value);

        var texts = await PageTextsAsync(harness, async () =>
        {
            await harness.ViewModel.LoadAsync();
            await harness.ViewModel.OpenShareFlowAsync(GameSaveKind.Vehicle);
        });

        Assert.Contains(harness.Localization.ShareNoVehicles, texts);
        Assert.DoesNotContain(harness.Localization.DiscoverCreateInstance, texts);
    }

    [Fact]
    public async Task ChooseStep_InstanceCreatedFromTheEmptyList_MovesToTheTextOfThatInstance()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;

        var texts = await PageTextsAsync(harness, async () =>
        {
            await viewModel.LoadAsync();
            await viewModel.OpenShareFlowAsync(GameSaveKind.Vehicle);
            viewModel.BeginCreateInstanceCommand.Execute(null);
            viewModel.ModalInstanceName = "Main";
            await viewModel.ConfirmNameModalCommand.ExecuteAsync(null);
        });

        Assert.Contains(harness.Localization.ShareNoVehicles, texts);
        Assert.DoesNotContain(harness.Localization.ShareNoInstance, texts);
        Assert.DoesNotContain(harness.Localization.DiscoverCreateInstance, texts);
    }

    [Fact]
    public async Task ChooseStep_WithNoInstance_ShowsItsTextAndOneActionAndNoNext()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await harness.ViewModel.LoadAsync();
        await harness.ViewModel.OpenShareFlowAsync(GameSaveKind.Vehicle);

        var texts = await PageTextsAsync(harness);

        Assert.Contains(harness.Localization.ShareNoInstance, texts);
        Assert.Contains(harness.Localization.DiscoverCreateInstance, texts);
        Assert.DoesNotContain(harness.Localization.ShareNext, texts);
    }

    [Fact]
    public async Task RowWithNoId_SaysThatItNeedsAFix()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);

        var mod = harness.ViewModel.ListingEditor.Dependencies.Single();
        mod.Id = string.Empty;
        mod.Min = string.Empty;

        Assert.Contains(harness.Localization.ShareModProblem, await PageTextsAsync(harness));

        var (row, error) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 900, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var banner = page.GetVisualDescendants().OfType<Banner>().Single(banner => banner.IsEffectivelyVisible && banner.Message == harness.Localization.ShareModProblem);
            var found = (BoundsIn(banner.FindAncestorOfType<WrapPanel>()!, page), BoundsIn(banner, page));
            window.Close();
            return Task.FromResult(found);
        });

        Assert.Equal(row.Left, error.Left, 1.0);
    }

    [Fact]
    public async Task NewVersion_ShowsTheModsCardButNotTheFields()
    {
        using var harness = await ShareHostShareTests.ListedRoverHarnessAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);
        var editor = harness.ViewModel.ListingEditor;

        var question = await PageTextsAsync(harness);

        Assert.Contains(editor.ShareLooksLikeText, question);
        Assert.Contains(editor.ShareAsNewVersionText, question);
        Assert.Contains(harness.Localization.ShareIsDifferentVehicle, question);
        Assert.DoesNotContain(harness.Localization.ShareYourName, question);
        Assert.DoesNotContain(harness.Localization.ShareModsHeading, question);
        Assert.DoesNotContain(harness.Localization.ShareNext, question);
        Assert.DoesNotContain(harness.Localization.ShareEditAll, question);

        editor.ShareAsNewVersionCommand.Execute(null);
        var texts = await PageTextsAsync(harness);

        Assert.True(editor.IsNewVersionShare);
        Assert.Contains(harness.Localization.ShareModsHeading, texts);
        Assert.DoesNotContain(harness.Localization.ShareYourName, texts);
        Assert.DoesNotContain(harness.Localization.ShareMoreOptions, texts);
    }

    /// <summary>
    /// "More options" follows the editor both ways: a click on its words opens and closes it
    /// for the editor too, and the editor still opens it when a field inside needs attention.
    /// </summary>
    [Fact]
    public async Task ListingPage_MoreOptions_OpensOnAClick_AndWhenTheEditorAsks()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);
        var editor = harness.ViewModel.ListingEditor;
        var localization = harness.Localization;

        var look = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            try
            {
                window.UpdateLayout();
                var expander = page.GetVisualDescendants().OfType<Expander>().Single(expander => expander.IsEffectivelyVisible && expander.Header as string == localization.ShareMoreOptions);
                var header = expander.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single();
                (bool Open, bool ShowsTheField) Read()
                {
                    window.UpdateLayout();
                    return (editor.IsShareMoreOptionsOpen, page.GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text == localization.ShareShortName));
                }

                void Click()
                {
                    header.BringIntoView();
                    window.UpdateLayout();
                    var middle = header.TranslatePoint(new Point(header.Bounds.Width / 2, header.Bounds.Height / 2), window)!.Value;
                    window.MouseDown(middle, MouseButton.Left);
                    window.MouseUp(middle, MouseButton.Left);
                }

                var closed = Read();
                Click();
                var opened = Read();
                Click();
                var closedAgain = Read();
                editor.ShareIdError = "Taken.";
                return Task.FromResult((closed, opened, closedAgain, ByTheEditor: Read()));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(((false, false), (true, true), (false, false), (true, true)), look);
    }

    [Fact]
    public async Task ListingPage_AfterShare_ShowsTheShareCardAndTheOptionalHints()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);
        harness.ViewModel.ListingEditor.EditAllShareFieldsCommand.Execute(null);

        var texts = await PageTextsAsync(harness);

        Assert.Contains(harness.Localization.ShareBackToSteps, texts);
        Assert.Contains(harness.Localization.ListingShareHeading, texts);
        Assert.Contains(harness.ViewModel.ListingEditor.ShareNotes.Single(), texts);
        Assert.Contains(harness.Localization.ListingShareArchiveHeading, texts);
        Assert.Contains(harness.Localization.ListingShareArchiveIntro, texts);
        Assert.Contains(harness.Localization.ListingShareSaveArchive, texts);
        Assert.Contains(harness.Localization.DiscoverSearchPlaceholder, texts);
        Assert.Contains(harness.Localization.ListingForumsOptionalHint, texts);
        Assert.Contains(harness.Localization.ListingGameMinFromArchiveHint, texts);
        Assert.DoesNotContain(harness.Localization.ListingForumsHint, texts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishStep_ShowsTheSummaryAndTheLimitOfEachHost(bool hasSeveralHosts)
    {
        const string host = """
            "ksamods": { "kind": "share", "name": "ksamods.gg", "api": "https://ksamods.gg/api/share/v1/", "types": ["vehicle"], "max_bytes": { "vehicle": 10485760 } }
            """;
        const string other = """
            "another": { "kind": "share", "name": "another.example", "api": "https://another.example/api/share/v1/", "types": ["vehicle"], "max_bytes": { "vehicle": 20971520 } }
            """;
        var hosts = "{" + host + (hasSeveralHosts ? "," + other : string.Empty) + "}";
        using var harness = await ViewModelHarness.CreateAsync(editSnapshot: ViewModelHarness.ShareHosts(hosts));
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);
        var editor = harness.ViewModel.ListingEditor;
        await editor.ShareHostsLoad;
        editor.ShareFlowStep = ShareFlowStep.Publish;

        var texts = await PageTextsAsync(harness);

        var localization = harness.Localization;
        Assert.Contains(localization.ShareEdit, texts);
        Assert.Contains(editor.ShareSummaryModsText, texts);
        Assert.Contains(editor.ShareNeedsBuildText, texts);
        Assert.Contains(editor.ShareHostHeadingText, texts);
        Assert.Contains(localization.FormatShareHostLimitVehicle("10 MB"), texts);
        Assert.Equal(hasSeveralHosts, texts.Contains(localization.FormatShareHostLimitVehicle("20 MB")));
        Assert.Contains(editor.ShareCheckOnHostText, texts);
        Assert.Contains(editor.ShareCheckHintText, texts);
        Assert.Contains(localization.ShareSaveZipInstead, texts);
        Assert.Contains(localization.ShareSaveZipInsteadHint, texts);
        Assert.DoesNotContain(localization.ShareRenameAndCheck, texts);
    }

    [Fact]
    public async Task PublishStep_WithNoHost_OffersTheZipFile()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);
        var editor = harness.ViewModel.ListingEditor;
        await editor.ShareHostsLoad;
        editor.ShareFlowStep = ShareFlowStep.Publish;

        var texts = await PageTextsAsync(harness);

        Assert.Contains(editor.ShareNoHostText, texts);
        Assert.Contains(harness.Localization.ShareSaveZipInsteadHint, texts);
    }

    [Fact]
    public async Task PublishStep_NamesThePictures_AndTheDoneStepShowsHowTheyEnded()
    {
        using var waiting = await ShareHostShareTests.PictureHarnessAsync(publish: false);
        using var published = await ShareHostShareTests.PictureHarnessAsync(publish: true);

        Assert.Contains(waiting.Localization.FormatShareSummaryPictures(2), await PageTextsAsync(waiting));

        var texts = await PageTextsAsync(published);
        Assert.Contains("shot1.png", texts);
        Assert.Contains("shot2.png", texts);
        Assert.Contains(published.Localization.SharePicturesSent, texts);
        Assert.DoesNotContain(published.Localization.DiscoverIndexRetry, texts);
    }

    [Fact]
    public async Task PublishStep_ShowsTheCoverThatBoreaDrew_AndSaysThatItBecomesPublic()
    {
        using var harness = await ShareHostShareTests.CoverHarnessAsync();

        var texts = await PageTextsAsync(harness);

        Assert.Contains(harness.Localization.ShareCoverHint, texts);
        Assert.Contains(harness.Localization.ShareCoverOwn, texts);
        Assert.Contains(harness.Localization.ShareCoverLeaveOut, texts);
        Assert.DoesNotContain(harness.Localization.ShareCoverLeftOut, texts);
    }

    [Theory]
    [InlineData(1280, true)]
    [InlineData(860, false)]
    public async Task DoneStep_ThePictureThatFailed_HasItsErrorBesideItsName_OrUnderIt(double width, bool beside)
    {
        using var harness = await ShareHostShareTests.PictureHarnessAsync(publish: true);
        var failed = harness.ViewModel.ListingEditor.SharePictures[1];
        failed.IsSent = false;
        failed.Error = "ksamods.gg says that this picture is too large, and asks for a smaller one.";

        var (name, error, row) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = width, Height = 900, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var words = page.GetVisualDescendants().OfType<TextBlock>().Single(text => text.IsEffectivelyVisible && text.Text == failed.Name);
            var banner = page.GetVisualDescendants().OfType<Banner>().Single(banner => banner.IsEffectivelyVisible && banner.Message == failed.Error);
            var found = (BoundsIn(words, page), BoundsIn(banner, page), BoundsIn(banner.FindAncestorOfType<WrapPanel>()!, page));
            window.Close();
            return Task.FromResult(found);
        });

        if (beside)
        {
            Assert.True(error.Left >= name.Right);
            Assert.Equal(row.Right, error.Right, 1.0);
            Assert.Equal(name.Center.Y, error.Center.Y, 1.0);
        }
        else
        {
            Assert.True(error.Top >= name.Bottom);
            Assert.Equal(name.Left, error.Left, 1.0);
        }
    }

    [Fact]
    public async Task DoneStep_HidesWhatWouldDropThePictures_WhileTheyGoUp()
    {
        var (harness, publish) = await ShareHostShareTests.HeldPictureHarnessAsync();
        using (harness)
        {
            var texts = await PageTextsAsync(harness);

            Assert.Contains(harness.Localization.LibraryCancel, texts);
            Assert.DoesNotContain(harness.Localization.ListingStartOver, texts);
            Assert.DoesNotContain(harness.Localization.ShareAnother, texts);

            harness.ViewModel.ListingEditor.CancelShareHostCommand.Execute(null);
            await publish;
        }
    }

    [Fact]
    public async Task DescribeStep_ShowsThePicturesWithTheCover()
    {
        using var harness = await ShareHostShareTests.PictureHarnessAsync(publish: false);
        harness.ViewModel.ListingEditor.BackToShareDescribeCommand.Execute(null);

        var texts = await PageTextsAsync(harness);

        Assert.Contains(harness.Localization.FormatSharePicturesHint(6, "10 MB"), texts);
        Assert.Contains("shot1.png", texts);
        Assert.Contains(harness.Localization.SharePictureCover, texts);
        Assert.Contains(harness.Localization.SharePictureAdd, texts);
    }

    [Fact]
    public async Task DoneStep_ReplacesThePublishStep_AndKeepsTheRequestInClosedDetails()
    {
        using var harness = await ShareHostShareTests.PublishedHarnessAsync();
        var editor = harness.ViewModel.ListingEditor;
        editor.ShareHostError = "No browser.";

        var texts = await PageTextsAsync(harness);

        var localization = harness.Localization;
        Assert.Contains(localization.FormatShareDoneHeading("Example Rover"), texts);
        Assert.Contains(localization.ShareDoneNow, texts);
        Assert.Contains(localization.FormatShareOpenHost("ksamods.gg"), texts);
        Assert.Contains(localization.ContentCopyLink, texts);
        Assert.Contains(localization.ShareAnother, texts);
        Assert.Contains(localization.ShareDoneNewListing, texts);
        Assert.Contains("No browser.", texts);
        Assert.Contains(localization.ShareManageChange, texts);
        Assert.Contains(localization.FormatShareTakeDownVersion("1.0.0"), texts);
        Assert.Contains(localization.ShareTechnicalDetails, texts);
        Assert.DoesNotContain(localization.ShareShowRequest, texts);
        Assert.DoesNotContain(editor.ShareCheckOnHostText, texts);
        Assert.DoesNotContain(localization.ShareSaveZipInsteadHint, texts);
    }

    [Fact]
    public async Task EditAllFields_OpensTheFormAtItsTop()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await GameSaveShareTests.OpenAsync(harness);
        await Assert.Single(harness.ViewModel.VehiclesSection.Items).ShareCommand.ExecuteAsync(null);

        var (before, after) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 300, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var scroller = page.FindControl<ScrollViewer>("PageScroller")!;
            scroller.Offset = new Vector(0, 100);
            var scrolled = scroller.Offset.Y;
            harness.ViewModel.ListingEditor.EditAllShareFieldsCommand.Execute(null);
            window.UpdateLayout();
            var opened = scroller.Offset.Y;
            window.Close();
            return Task.FromResult((scrolled, opened));
        });

        Assert.Equal(100, before);
        Assert.Equal(0, after);
    }

    private static readonly ModVersionMetadata Release = new(1, "ExampleRover", ModVersion.Parse("1.0.0"), ReleaseStatus.Stable, DateTimeOffset.UnixEpoch, "2026.9.7.5402", 5402,
        new DownloadInfo("https://example.invalid/rover.zip", new string('A', 64), null, "application/zip"), null, [], type: ContentType.Vehicle, install: new InstallInfo("Example Rover", derived: true, folder: "Example Rover"));

    /// <summary>Changes the row while the page shows, so the answer also proves that the button hears of the change.</summary>
    private static Task<bool> RowButtonShowsAsync(ViewModelHarness harness, Action<GameSaveItem> change) =>
        HeadlessApp.RunAsync(harness, () =>
        {
            var page = new InstancePage();
            var window = new Window { Width = 1280, Height = 900, DataContext = harness.ViewModel, Content = page };
            window.Show();
            page.UpdateLayout();
            var row = Assert.Single(harness.ViewModel.VehiclesSection.Items);
            change(row);
            page.UpdateLayout();
            var shows = page.GetVisualDescendants().OfType<Button>().Any(button => button.IsEffectivelyVisible && button.Command == row.ShareCommand);
            window.Close();
            return Task.FromResult(shows);
        });

    private static Task<bool> StartCardShowsAsync(ViewModelHarness harness) =>
        HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var shows = page.GetVisualDescendants().OfType<Button>().Any(button => button.IsEffectivelyVisible && button.Command == harness.ViewModel.ShareFromListingStartCommand);
            window.Close();
            return Task.FromResult(shows);
        });

    [Fact]
    public async Task ContentPage_OwnListing_ShowsTheWaysToManageIt()
    {
        using var harness = await ShareHostShareTests.OwnedPageHarnessAsync();
        var localization = harness.Localization;

        var texts = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ContentPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var shown = page.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
            window.Close();
            return Task.FromResult(shown);
        });

        Assert.Contains(localization.ShareManageHeading, texts);
        Assert.Contains(localization.ShareNewVersionButton, texts);
        Assert.Contains(localization.ShareManageChange, texts);
        Assert.Contains(localization.ShareManageTakeDown, texts);
        Assert.Contains(localization.FormatShareManageOnHost("ksamods.gg"), texts);
        Assert.DoesNotContain(localization.ShareManageMaybeYoursHeading, texts);
    }

    [Fact]
    public async Task ContentPage_ListingWithoutRecord_AsksWhetherThePlayerSharedIt_AndOffersANewVersion()
    {
        using var harness = await ShareHostShareTests.PageWithoutRecordHarnessAsync();
        var localization = harness.Localization;

        var texts = await ContentPageTextsAsync(harness);

        Assert.Contains(localization.ShareManageMaybeYoursHeading, texts);
        Assert.Contains(localization.FormatShareManageMaybeYoursHint("ksamods.gg"), texts);
        Assert.Contains(localization.ShareNewVersionButton, texts);
        Assert.Contains(localization.FormatShareManageOnHost("ksamods.gg"), texts);
        Assert.DoesNotContain(localization.ShareManageHeading, texts);
        Assert.DoesNotContain(localization.ShareManageChange, texts);
        Assert.DoesNotContain(localization.ShareManageTakeDown, texts);
    }

    [Fact]
    public async Task NewVersionFromThePage_ShowsItsLineAndTheWayToANewListing()
    {
        using var harness = await ShareHostShareTests.NewVersionFromPageHarnessAsync();
        var editor = harness.ViewModel.ListingEditor;

        var texts = await PageTextsAsync(harness);

        Assert.Contains(editor.ShareNewVersionText, texts);
        Assert.Contains(harness.Localization.ShareAsNewListingInstead, texts);
        Assert.DoesNotContain(harness.Localization.ShareIsDifferentVehicle, texts);
    }

    [Fact]
    public async Task VehicleMenu_OfAnOwnShare_SaysShareANewVersion()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        await GameSaveShareTests.CreateInstanceAsync(harness, "Example Rover");
        await harness.Services.SharedContent.RecordAsync(new SharedContentEntry(ContentType.Vehicle, "ksamods", "ksamods.gg", "ExampleRover", "Example Rover", "1.0.0", null), author: null);
        await GameSaveShareTests.OpenAsync(harness);

        var menu = await VehicleMenuAsync(harness);

        Assert.Contains(harness.Localization.ShareNewVersionButton, menu);
        Assert.DoesNotContain(harness.Localization.GameSaveShare, menu);
    }

    private static Task<List<string?>> ContentPageTextsAsync(ViewModelHarness harness) =>
        HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ContentPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var shown = page.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
            window.Close();
            return Task.FromResult(shown);
        });

    [Fact]
    public async Task ManageModal_TakeDown_ShowsTheWarningOnceAVersionIsChosen_AndTheButtonStaysOffUntilThen()
    {
        using var harness = await ShareHostShareTests.OwnedPageHarnessAsync();
        var localization = harness.Localization;
        await harness.ViewModel.TakeDownContentVersionCommand.ExecuteAsync(null);
        var dialog = harness.ViewModel.ShareManage!;

        var (before, buttonBefore, after, buttonAfter) = await HeadlessApp.RunAsync(harness, () =>
        {
            var modal = new ShareManageModal();
            var window = new Window { Width = 1280, Height = 480, Content = modal, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var shownBefore = Shown(modal);
            var hasButtonBefore = ShowsTakeDownButton(modal);
            dialog.SelectedVersion = "1.2.0";
            window.UpdateLayout();
            var shownAfter = Shown(modal);
            var hasButtonAfter = ShowsTakeDownButton(modal);
            window.Close();
            return Task.FromResult((shownBefore, hasButtonBefore, shownAfter, hasButtonAfter));
        });

        Assert.Contains(localization.ShareTakeDownChoose, before);
        Assert.Equal((true, false), buttonBefore);
        Assert.DoesNotContain(localization.FormatShareTakeDownWarning("1.2.0", "Example Rover", "ksamods.gg"), before);
        Assert.Contains(localization.FormatShareTakeDownWarning("1.2.0", "Example Rover", "ksamods.gg"), after);
        Assert.Equal((true, true), buttonAfter);
        Assert.Contains(localization.FormatShareManageOnHost("ksamods.gg"), after);

        (bool Shown, bool Enabled) ShowsTakeDownButton(Control modal) =>
            modal.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.Command == dialog.TakeDownCommand).Select(button => (true, button.IsEffectivelyEnabled)).SingleOrDefault();

        static List<string?> Shown(Control modal) =>
            [.. modal.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    [Fact]
    public async Task ManageModal_TakeDown_NoKnownVersion_SaysSo_AndKeepsTheLink()
    {
        using var harness = await ShareHostShareTests.OwnedPageWithoutVersionsHarnessAsync();
        var localization = harness.Localization;
        await harness.ViewModel.TakeDownContentVersionCommand.ExecuteAsync(null);

        var texts = await HeadlessApp.RunAsync(harness, () =>
        {
            var modal = new ShareManageModal();
            var window = new Window { Width = 1280, Height = 480, Content = modal, DataContext = harness.ViewModel };
            window.Show();
            window.UpdateLayout();
            var shown = modal.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
            window.Close();
            return Task.FromResult(shown);
        });

        Assert.Contains(localization.ShareTakeDownNoVersion, texts);
        Assert.Contains(localization.FormatShareManageOnHost("ksamods.gg"), texts);
    }

    /// <summary>The fields in the order of the modal, with the license box that shows for another license.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task ManageModal_Change_EscapeInAField_Closes(int field)
    {
        using var harness = await ShareHostShareTests.OwnedPageHarnessAsync();
        var viewModel = harness.ViewModel;
        viewModel.ChangeContentOnHostCommand.Execute(null);
        var dialog = viewModel.ShareManage!;
        dialog.SelectedLicense = dialog.LicenseChoices[^1];

        var isFocused = await HeadlessApp.RunAsync(harness, () =>
        {
            var modal = new ShareManageModal();
            var window = new Window { Width = 1280, Height = 832, Content = modal, DataContext = viewModel };
            window.Show();
            window.UpdateLayout();
            var focused = modal.GetVisualDescendants().OfType<TextBox>().Where(box => box.TemplatedParent is null).ElementAt(field).Focus();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.Close();
            return Task.FromResult(focused);
        });

        Assert.True(isFocused);
        Assert.False(viewModel.IsShareManageOpen);
    }

    private static Task<List<string?>> PageTextsAsync(ViewModelHarness harness, Func<Task>? afterShow = null) =>
        HeadlessApp.RunAsync(harness, async () =>
        {
            var page = new ListingPage { DataContext = harness.ViewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = harness.ViewModel };
            window.Show();
            if (afterShow is not null)
                await afterShow();

            window.UpdateLayout();
            var texts = page.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
            window.Close();
            return texts;
        });

    private static Rect BoundsIn(Control control, Visual ancestor) =>
        new(control.TranslatePoint(default, ancestor)!.Value, control.Bounds.Size);

    private static Task<List<string?>> VehicleMenuAsync(ViewModelHarness harness) =>
        HeadlessApp.RunAsync(harness, () =>
        {
            var page = new InstancePage();
            var window = new Window { Width = 1280, Height = 900, DataContext = harness.ViewModel, Content = page };
            window.Show();
            try
            {
                page.UpdateLayout();
                var row = Assert.Single(harness.ViewModel.VehiclesSection.Items);
                var button = page.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && button.DataContext == row && button.Flyout is MenuFlyout);
                button.Flyout!.ShowAt(button);
                page.UpdateLayout();
                var headers = ((MenuFlyout)button.Flyout).Items.OfType<MenuItem>().Where(item => item.IsVisible).Select(item => item.Header as string).ToList();
                button.Flyout.Hide();
                return Task.FromResult(headers);
            }
            finally
            {
                window.Close();
            }
        });
}
