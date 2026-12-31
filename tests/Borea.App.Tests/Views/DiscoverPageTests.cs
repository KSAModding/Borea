using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.ViewModels;
using Borea.App.Views;
using Borea.App.Views.Pages;
using Borea.Core.Instances;
using Borea.UI;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class DiscoverPageTests
{
    private sealed record GameVersionControls(GameVersionOption? Min, GameVersionOption? Max, int ClearButtons, bool CanClearMin, bool CanClearMax);

    [Fact]
    public async Task GameVersion_EachBoxClearsItsOwnBound()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        var older = viewModel.GameVersionOptions.Single(build => build.Revision == 5261);
        var newer = viewModel.GameVersionOptions.Single(build => build.Revision == 5402);

        var (maxCleared, bothCleared) = await RenderAsync(harness, 1280, page =>
        {
            viewModel.DiscoverGameMin = older;
            viewModel.DiscoverGameMax = newer;
            Click(ClearOf(page, harness.Localization.DiscoverGameVersionClearMax));
            var maxCleared = ReadGameVersionControls(viewModel, page);

            Click(ClearOf(page, harness.Localization.DiscoverGameVersionClearMin));
            return (maxCleared, ReadGameVersionControls(viewModel, page));
        });

        Assert.Equal(new GameVersionControls(older, null, 1, true, false), maxCleared);
        Assert.Equal(new GameVersionControls(null, null, 0, false, false), bothCleared);
    }

    [Fact]
    public async Task UnreachableIndex_IsOneBannerWithTheWayToTryAgain()
    {
        using var harness = await ViewModelHarness.CreateAsync(indexOffline: true);
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var (messages, retried) = await RenderAsync(harness, 1280, async page =>
        {
            var banners = page.GetVisualDescendants().OfType<Banner>().Where(banner => banner.IsEffectivelyVisible && banner.Classes.Contains("danger")).ToList();
            Click(banners[0].GetVisualDescendants().OfType<Button>().Single(button => button.Command == viewModel.RetryContentIndexCommand));
            var retried = viewModel.RetryContentIndexCommand.ExecutionTask;
            if (retried is not null)
                await retried;
            return (banners.Select(banner => banner.Message).ToList(), retried);
        });

        Assert.Equal([harness.Localization.FormatIndexUnreachable(ViewModelHarness.OfflineMessage)], messages);
        Assert.NotNull(retried);
    }

    [Fact]
    public async Task EmptyTab_CanBeSelectedAndSaysSo_AndASearchWithNoMatchLeadsBackThroughTheLink()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        var localization = harness.Localization;

        var (tabActive, emptyTab, noMatch, cleared) = await RenderAsync(harness, 1000, page =>
        {
            List<string?> Messages()
            {
                page.UpdateLayout();
                return page.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text)
                    .Where(text => text == localization.DiscoverNoSaves || text == localization.DiscoverNoSavesHint || text == localization.DiscoverEmpty)
                    .ToList();
            }

            var tab = page.GetVisualDescendants().OfType<Button>().Single(button => button.Command == viewModel.ShowDiscoverSavesCommand);
            Click(tab);
            var tabActive = tab.Classes.Contains("active");
            var emptyTab = Messages();

            viewModel.ShowDiscoverModsCommand.Execute(null);
            viewModel.SearchText = "no listing has this name";
            var noMatch = Messages();
            Click(page.GetVisualDescendants().OfType<Button>().Single(button => button.Command == viewModel.ClearDiscoverSearchAndFiltersCommand));
            return (tabActive, emptyTab, noMatch, Messages());
        });

        Assert.True(tabActive);
        Assert.Equal([localization.DiscoverNoSaves, localization.DiscoverNoSavesHint], emptyTab);
        Assert.Equal([localization.DiscoverEmpty], noMatch);
        Assert.Empty(cleared);
        Assert.Equal(string.Empty, viewModel.SearchText);
    }

    [Fact]
    public async Task InstalledInOtherInstances_IsOfferedOnlyWithAnotherInstance()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        bool Offered(DiscoverPage page) => page.GetVisualDescendants().OfType<ToggleSwitch>()
            .Single(toggle => toggle.Content as string == harness.Localization.DiscoverInstalledInOtherInstances).IsEffectivelyVisible;
        await harness.Services.Instances.CreateAsync("Main", InstanceSource.Custom.Value);
        await viewModel.LoadAsync();
        Assert.Empty(viewModel.OtherInstances);
        var alone = await RenderAsync(harness, 1280, Offered);

        await harness.Services.Instances.CreateAsync("Other", InstanceSource.Custom.Value);
        await viewModel.LoadAsync();
        Assert.Single(viewModel.OtherInstances);
        var withAnother = await RenderAsync(harness, 1280, Offered);

        Assert.False(alone);
        Assert.True(withAnother);
    }

    [Fact]
    public async Task License_TheChosenGroupIsSelectedUntilItIsChosenAgain_AndNamesItsLicensesWithoutAHover()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var seen = await RenderAsync(harness, 1280, page =>
        {
            var group = SidePanel(page).GetVisualDescendants().OfType<ActionRow>().Single(row => row.Text == harness.Localization.DiscoverLicenseFree);
            bool Selected()
            {
                page.UpdateLayout();
                return group.IsSelected;
            }

            var licenses = SidePanel(page).GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text == "MIT");
            var before = Selected();
            Click(group);
            var chosen = Selected();
            Click(group);
            return (licenses, before, chosen, Selected());
        });

        Assert.Equal((true, false, true, false), seen);
        Assert.Empty(viewModel.SelectedLicenseGroups);
    }

    [Fact]
    public async Task OperatingSystem_TheChosenRowIsSelectedUntilItIsChosenAgain()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        // no mod of the test index names an operating system, so the list gets its two rows here
        const string os = "windows";
        viewModel.OsOptions.Add(new DiscoverChoice("linux"));
        viewModel.OsOptions.Add(new DiscoverChoice(os));

        var seen = await RenderAsync(harness, 1280, page =>
        {
            var row = SidePanel(page).GetVisualDescendants().OfType<ActionRow>().Single(row => row.Text == os);
            bool Selected()
            {
                page.UpdateLayout();
                return row.IsSelected;
            }

            var before = Selected();
            Click(row);
            var chosen = (Selected(), viewModel.SelectedOs);
            Click(row);
            return (before, chosen, After: Selected());
        });

        Assert.Equal((false, (true, os), false), seen);
        Assert.Null(viewModel.SelectedOs);
    }

    [Fact]
    public async Task License_AGroupShowsItsCount_AndItsLicensesStartUnderItsName()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        var free = viewModel.LicenseGroupOptions.Single(group => group.Name == harness.Localization.DiscoverLicenseFree);

        var seen = await RenderAsync(harness, 1280, page =>
        {
            var group = SidePanel(page).GetVisualDescendants().OfType<ActionRow>().Single(row => row.Text == free.Name);
            var name = group.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_Text");
            var count = group.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_TrailingText");
            var license = SidePanel(page).GetVisualDescendants().OfType<TextBlock>().First(text => text.IsEffectivelyVisible && text.Text == "MIT");
            double Left(Visual visual) => visual.TranslatePoint(default, page)!.Value.X;

            return (Count: count.IsEffectivelyVisible ? count.Text : null, Name: Left(name), License: Left(license));
        });

        Assert.Equal(free.Count.ToString(), seen.Count);
        Assert.Equal(seen.Name, seen.License, 0.5);
    }

    [Fact]
    public async Task License_TheChosenExactLicenseIsCheckedUntilItIsChosenAgain_AndTheBoxNamesIt()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var marks = await RenderAsync(harness, 1280, async page =>
        {
            var license = await OpenLicenseOptionAsync(page, "MIT");
            var before = (license.IsChecked, LicenseBoxText(page));
            Click(license);
            var chosen = (license.IsChecked, LicenseBoxText(page));
            Click(license);
            return (before, chosen, (license.IsChecked, LicenseBoxText(page)));
        });

        Assert.Equal(((false, "Exact license"), (true, "MIT"), (false, "Exact license")), marks);
        Assert.Empty(viewModel.SelectedLicenses);
    }

    [Fact]
    public async Task License_SeveralStayChosen_AndEachChipTakesOneAway()
    {
        using var harness = await ViewModelHarness.CreateAsync(editSnapshot: DiscoverViewModelTests.WithMixedLicenses);
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var (active, box, chips, left) = await RenderAsync(harness, 1280, async page =>
        {
            List<string?> Chips()
            {
                page.UpdateLayout();
                return page.GetVisualDescendants().OfType<Button>()
                    .Where(button => button.Classes.Contains("chip") && button.IsEffectivelyVisible && button.Command == viewModel.ToggleLicenseCommand)
                    .Select(button => button.GetVisualDescendants().OfType<TextBlock>().Single().Text)
                    .ToList();
            }

            Click(await OpenLicenseOptionAsync(page, "MIT"));
            Click(await OpenLicenseOptionAsync(page, "CC-BY-SA-4.0"));
            var active = new List<string>();
            foreach (var license in viewModel.LicenseOptions)
            {
                if ((await OpenLicenseOptionAsync(page, license.Value)).IsChecked is true)
                    active.Add(license.Value);
            }

            // a click outside the open list only closes it, so the list closes before a chip takes its click
            LicenseBox(page).Flyout!.Hide();
            var box = LicenseBoxText(page);
            var chips = Chips();
            Click(page.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("chip") && button.CommandParameter as string == "CC-BY-SA-4.0"));
            return (active, box, chips, Chips());
        });

        Assert.Equal(["MIT", "CC-BY-SA-4.0"], active);
        Assert.Equal("2 licenses", box);
        Assert.Equal(["MIT", "CC-BY-SA-4.0"], chips);
        Assert.Equal(["MIT"], left);
        Assert.Equal(["AdvancedFlightComputer", "MeasureTools"], viewModel.DiscoverItems.Select(item => item.ModId));
    }

    [Theory]
    [InlineData(860)]
    [InlineData(1280)]
    [InlineData(1920)]
    public async Task ActiveFilters_EveryChipStaysInsideTheFilterRow(double windowWidth)
    {
        var tags = ViewModelHarness.CuratedTags(("control", "Flight control and autopilots"), ("parts", "Parts"), ("weapons", "Weapons and armament"), ("physics", "Physics and simulation"), ("information", "Information and readouts"));
        using var harness = await ViewModelHarness.CreateAsync(editSnapshot: tags);
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        foreach (var category in viewModel.CategoryOptions)
            viewModel.ToggleCategoryCommand.Execute(category);
        viewModel.HideInstalled = true;
        viewModel.HideIncompatible = true;
        viewModel.FavoritesOnly = true;
        viewModel.InstalledInOtherInstances = true;
        viewModel.SelectOsCommand.Execute("windows");
        viewModel.ToggleLicenseCommand.Execute("MIT");
        viewModel.DiscoverGameMin = viewModel.GameVersionOptions.Single(build => build.Revision == 5261);
        viewModel.DiscoverGameMax = viewModel.GameVersionOptions.Single(build => build.Revision == 5402);

        var (chips, outside) = await RenderAsync(harness, windowWidth, page =>
        {
            var body = page.GetVisualDescendants().OfType<PageBodyPanel>().Single().Children.Single();
            var sort = page.GetVisualDescendants().OfType<Borea.UI.DropDownButton>().Single();
            var left = Corner(body, page).X;
            var row = new Rect(left, 0, Corner(sort, page).X - left, page.Bounds.Height);
            var chips = page.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("chip") && button.IsEffectivelyVisible).ToList();
            var outside = chips
                .Where(chip => !row.Contains(new Rect(Corner(chip, page), chip.Bounds.Size)))
                .Select(chip => string.Concat(chip.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text)))
                .ToList();
            return (chips.Count, outside);
        });

        Assert.Equal(viewModel.CategoryOptions.Count + 8, chips);
        Assert.Empty(outside);
    }

    [Fact]
    public async Task ListYourMod_TheTextLinesUpWithTheSection()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var offset = await RenderAsync(harness, 1280, page =>
        {
            var link = SidePanelButton(page, viewModel.ListYourModCommand);
            var text = link.GetVisualDescendants().OfType<TextBlock>().Single();
            var heading = SidePanel(page).GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == viewModel.Localization.DiscoverForModAuthors);
            return Corner(text, page).X - Corner(heading, page).X;
        });

        Assert.Equal(0, offset, 0.5);
    }

    /// <summary>An index with no vehicle shows the empty state, whose hint and button go away with a schema that refuses the type, and so does the block of the panel.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShareEntries_ShowOnlyWhileTheIndexAcceptsTheType(bool isGated)
    {
        using var harness = await ViewModelHarness.CreateAsync(respond: isGated ? GameSaveShareTests.Gated : null);
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        viewModel.ShowDiscoverVehiclesCommand.Execute(null);
        await viewModel.ShareSchemaLoad!;

        var (buttons, panelLinks, texts) = await RenderAsync(harness, 860, page =>
        (
            page.GetVisualDescendants().OfType<Button>().Count(button => button.IsEffectivelyVisible && button.Command == viewModel.ShareFromDiscoverCommand),
            SidePanel(page).GetVisualDescendants().OfType<Button>().Count(button => button.IsEffectivelyVisible && button.Command == viewModel.ShareFromDiscoverCommand),
            page.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList()));

        var localization = harness.Localization;
        Assert.Equal(isGated ? 0 : 2, buttons);
        Assert.Equal(isGated ? 0 : 1, panelLinks);
        Assert.Contains(localization.DiscoverNoVehicles, texts);
        Assert.Equal(!isGated, texts.Contains(localization.DiscoverNoVehiclesHint));
        Assert.Equal(!isGated, texts.Contains(localization.DiscoverShareVehicleHeading));
        Assert.Equal(!isGated, texts.Contains(localization.DiscoverShareVehicleText));
    }

    [Theory]
    [InlineData(860)]
    [InlineData(1280)]
    [InlineData(1920)]
    public async Task Count_StaysAtTheFootOfTheSidePanelWhileItsFiltersScroll(double windowWidth)
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        viewModel.SearchText = "advanced flight";

        var (overflows, text, before, after) = await RenderAsync(harness, windowWidth, page =>
        {
            var panel = SidePanel(page);
            var filters = panel.GetVisualDescendants().OfType<ScrollViewer>().First();
            var count = panel.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == viewModel.DiscoverCountText);
            var before = new Rect(Corner(count, panel), count.Bounds.Size);
            filters.Offset = new Vector(0, filters.Extent.Height);
            page.UpdateLayout();
            var after = new Rect(Corner(count, panel), count.Bounds.Size);
            return (filters.Extent.Height > filters.Viewport.Height, count.Text, before, after);
        }, windowHeight: 500);

        Assert.True(overflows, "The filters must be taller than the panel, or the test proves nothing.");
        Assert.Equal("1 of 3 mods", text);
        Assert.Equal(before, after);
        Assert.True(after.Bottom <= 500, $"The count ends at {after.Bottom} px, below the window.");
    }

    [Fact]
    public async Task BackToTop_ShowsPastOneViewport_AndAClickTakesTheListUpWithItsSearchFiltersAndRows()
    {
        using var harness = await ViewModelHarness.CreateAsync(editSnapshot: json => ViewModelHarness.WithCopies(json, "KSArmory", 60));
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();
        viewModel.SearchText = "KSArmory";
        viewModel.HideInstalled = true;
        var rows = viewModel.DiscoverItems.ToList();

        var seen = await RenderAsync(harness, 1280, async page =>
        {
            var (scroller, button) = BackToTop(page);
            var atTop = button.IsEffectivelyVisible;
            scroller.Offset = new Vector(0, scroller.Viewport.Height / 2);
            var nearTop = button.IsEffectivelyVisible;
            scroller.Offset = new Vector(0, 2 * scroller.Viewport.Height);
            var farDown = (button.IsEffectivelyVisible, scroller.Offset.Y);
            Click(button);
            await HeadlessApp.FramesAsync();
            return (atTop, nearTop, farDown, AfterClick: button.IsEffectivelyVisible, Offset: scroller.Offset.Y);
        });

        Assert.False(seen.atTop);
        Assert.False(seen.nearTop);
        Assert.True(seen.farDown.IsEffectivelyVisible);
        Assert.True(seen.farDown.Y > 0, "The list must be long enough to scroll two viewports, or the test proves nothing.");
        Assert.False(seen.AfterClick);
        Assert.Equal(0, seen.Offset);
        Assert.Equal("KSArmory", viewModel.SearchText);
        Assert.True(viewModel.HideInstalled);
        Assert.Equal(61, rows.Count);
        Assert.Equal(rows, viewModel.DiscoverItems);
    }

    [Fact]
    public async Task BackToTop_ShowsItsLabelAndAName_AndTheKeyboardReachesItAndGoesOnFromTheTop()
    {
        using var harness = await ViewModelHarness.CreateAsync(editSnapshot: json => ViewModelHarness.WithCopies(json, "KSArmory", 60));
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var seen = await RenderAsync(harness, 1280, async page =>
        {
            var (scroller, button) = BackToTop(page);
            var window = (Window)TopLevel.GetTopLevel(page)!;
            scroller.Offset = new Vector(0, 2 * scroller.Viewport.Height);
            window.UpdateLayout();

            // the button sits between the list and the side panel in the tab order
            SidePanel(page).GetVisualDescendants().OfType<TextBox>().First().Focus(NavigationMethod.Tab);
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            var reached = button.IsFocused;
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            // the header's menu, which holds Refresh, is the first stop of the page here
            var menu = page.GetVisualDescendants().OfType<Breadcrumb>().Single().GetVisualDescendants().OfType<Button>().Single(candidate => candidate.Flyout is not null);
            var label = button.GetVisualDescendants().OfType<TextBlock>().Single().Text;
            await HeadlessApp.FramesAsync();
            return (Tip: ToolTip.GetTip(button), Label: label, Name: AutomationProperties.GetName(button), reached, Offset: scroller.Offset.Y, TopFocused: menu.IsFocused);
        });

        // the label is on the button, so a tooltip would only repeat it
        Assert.Null(seen.Tip);
        Assert.Equal(harness.Localization.DiscoverBackToTop, seen.Label);
        Assert.Equal(harness.Localization.DiscoverBackToTop, seen.Name);
        Assert.True(seen.reached);
        Assert.Equal(0, seen.Offset);
        Assert.True(seen.TopFocused);
    }

    [Fact]
    public async Task TheMenuOfTheHeader_HoldsRefresh()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        await viewModel.EnsureDiscoverLoadedAsync();

        var (header, refreshes) = await RenderAsync(harness, 1280, async page =>
        {
            var menu = page.GetVisualDescendants().OfType<Breadcrumb>().Single().GetVisualDescendants().OfType<Button>().Single(candidate => candidate.Flyout is not null);
            menu.Flyout!.ShowAt(menu);
            await HeadlessApp.FramesAsync();
            var item = Assert.IsType<MenuItem>(Assert.Single(((MenuFlyout)menu.Flyout).Items));
            return (item.Header, item.Command == viewModel.RefreshContentIndexCommand);
        });

        Assert.Equal(harness.Localization.DiscoverRefresh, header);
        Assert.True(refreshes);
    }

    /// <summary>Renders Discover next to a navigation rail, as the main window does.</summary>
    private static Task<T> RenderAsync<T>(ViewModelHarness harness, double windowWidth, Func<DiscoverPage, T> read, double windowHeight = 832) =>
        RenderAsync(harness, windowWidth, page => Task.FromResult(read(page)), windowHeight);

    private static Task<T> RenderAsync<T>(ViewModelHarness harness, double windowWidth, Func<DiscoverPage, Task<T>> read, double windowHeight = 832) =>
        HeadlessApp.RunAsync(harness, async () =>
        {
            var page = new DiscoverPage { DataContext = harness.ViewModel };
            Grid.SetColumn(page, 1);
            var body = new Grid { ColumnDefinitions = new ColumnDefinitions($"{PageBodyPanel.NavigationRailWidth},*"), Children = { page } };
            var window = new Window { Width = windowWidth, Height = windowHeight, Content = body, DataContext = harness.ViewModel };
            window.Show();
            try
            {
                window.UpdateLayout();
                return await read(page);
            }
            finally
            {
                window.Close();
            }
        });

    /// <summary>
    /// The five tabs stay on one line inside their bar. With room, each has 16 at the sides of its words; on a narrow
    /// page the bar takes some of that back and cuts no word.
    /// </summary>
    [Theory]
    [InlineData("de", 860, false)]
    [InlineData("en", 860, false)]
    [InlineData("de", 1000, true)]
    public async Task CategoryTabs_StayOnOneLine_AndKeepTheirFullRoomWhenTheyHaveIt(string culture, double windowWidth, bool fullRoom)
    {
        using var harness = await ViewModelHarness.CreateAsync();
        Assert.True(harness.Localization.TrySetCulture(culture));

        var (barRight, tabs) = await RenderAsync(harness, windowWidth, page =>
        {
            var bar = page.GetVisualDescendants().OfType<TabBar>().Single();
            return (Corner(bar, page).X + bar.Bounds.Width, bar.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("tab"))
                .Select(button => (Corner(button, page).Y, button.Bounds.Height, Right: Corner(button, page).X + button.Bounds.Width,
                    Room: (button.Bounds.Width - button.GetVisualDescendants().OfType<TextBlock>().First().Bounds.Width) / 2, Cut: button.Classes.Contains("cut")))
                .ToList());
        });

        Assert.Equal(5, tabs.Count);
        Assert.Single(tabs.Select(tab => tab.Y).Distinct());
        Assert.Single(tabs.Select(tab => tab.Height).Distinct());
        Assert.True(tabs[^1].Right <= barRight - 6, $"The last tab ends at {tabs[^1].Right}, and the bar at {barRight}.");
        Assert.All(tabs, tab => Assert.False(tab.Cut));
        if (fullRoom)
            Assert.All(tabs, tab => Assert.Equal(16, tab.Room, 0.5));
        else
            Assert.All(tabs, tab => Assert.InRange(tab.Room, 4, 16));
    }

    private static GameVersionControls ReadGameVersionControls(MainViewModel viewModel, Control page)
    {
        page.UpdateLayout();
        return new GameVersionControls(
            viewModel.DiscoverGameMin,
            viewModel.DiscoverGameMax,
            page.GetVisualDescendants().OfType<Button>().Count(button => button.Command == viewModel.ClearDiscoverGameVersionRangeCommand && button.IsEffectivelyVisible),
            ClearOf(page, viewModel.Localization.DiscoverGameVersionClearMin).IsEffectivelyVisible,
            ClearOf(page, viewModel.Localization.DiscoverGameVersionClearMax).IsEffectivelyVisible);
    }

    /// <summary>The scroll viewer of the list, which is the first one of the page, and the button that takes it back to the top.</summary>
    private static (ScrollViewer Scroller, ScrollToTopButton Button) BackToTop(Visual page) =>
        (page.GetVisualDescendants().OfType<ScrollViewer>().First(), page.GetVisualDescendants().OfType<ScrollToTopButton>().Single());

    private static Border SidePanel(Visual page) =>
        page.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("side-panel"));

    private static Button SidePanelButton(Visual page, ICommand command) =>
        SidePanel(page).GetVisualDescendants().OfType<Button>().Single(button => button.Command == command);

    /// <summary>The x in a box of the side panel, by what it is called.</summary>
    private static ClearButton ClearOf(Visual page, string text) =>
        SidePanel(page).GetVisualDescendants().OfType<ClearButton>().Single(button => ClearButton.GetText(button) == text);

    /// <summary>The box of the exact licenses of the License filter, which opens their list.</summary>
    private static MultiSelect LicenseBox(Visual page) =>
        SidePanel(page).GetVisualDescendants().OfType<MultiSelect>().Single();

    private static string? LicenseBoxText(Control page)
    {
        page.UpdateLayout();
        return LicenseBox(page).GetVisualDescendants().OfType<TextBlock>().Single().Text;
    }

    /// <summary>Opens the list of exact licenses when it is closed, and gives the check box of <paramref name="license"/>.</summary>
    private static async Task<CheckBox> OpenLicenseOptionAsync(Visual page, string license)
    {
        var box = LicenseBox(page);
        var flyout = (Flyout)box.Flyout!;
        if (!flyout.IsOpen)
        {
            flyout.ShowAt(box);
            await HeadlessApp.FramesAsync(5);
        }

        var list = (Control)flyout.Content!;
        TopLevel.GetTopLevel(list)!.UpdateLayout();
        return list.GetVisualDescendants().OfType<CheckBox>().Single(check => check.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == license));
    }

    /// <summary>Clicks the middle of the button, in the window or in the popup that shows it.</summary>
    private static void Click(Button button)
    {
        var root = TopLevel.GetTopLevel(button)!;
        root.UpdateLayout();
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), root)!.Value;
        root.MouseDown(center, MouseButton.Left);
        root.MouseUp(center, MouseButton.Left);
    }

    private static Point Corner(Visual control, Visual page) =>
        control.TranslatePoint(new Point(0, 0), page)
        ?? throw new InvalidOperationException($"{control} is not laid out inside the page.");
}
