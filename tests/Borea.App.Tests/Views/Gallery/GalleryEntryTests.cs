using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;
using Borea.App.Views.Gallery;
using Borea.App.Views.Settings;

namespace Borea.App.Tests.Views.Gallery;

[Collection(HeadlessCollection.Name)]
public sealed class GalleryEntryTests
{
    [Fact]
    public async Task TheEntry_SitsOnTheAboutTab_AfterItsFirstButtons()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var isLast = await OnMainWindowAsync(harness, (window, entry) =>
        {
            var actions = window.GetLogicalDescendants().OfType<AboutSettings>().Single().AboutActions;
            return Task.FromResult(actions.Children[^1] == entry.Button);
        });

        Assert.True(isLast);
    }

    [Fact]
    public async Task OpeningTwice_KeepsOneGallery_AndTheGalleryClosesWithTheMainWindow()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        GalleryWindow? gallery = null;

        var (first, second) = await OnMainWindowAsync(harness, (window, entry) =>
        {
            entry.Open();
            var first = entry.Gallery;
            entry.Open();
            gallery = entry.Gallery;
            return Task.FromResult((first, gallery));
        });

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.False(gallery!.IsVisible);
    }

    [Fact]
    public async Task TheNavigation_ShowsEachComponentOnAPageOfItsOwn_WithItsPropertiesAndMarkup()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var pages = await OnMainWindowAsync(harness, (window, entry) =>
        {
            entry.Open();
            var gallery = entry.Gallery!;
            var shown = new List<(string Name, string? Title, string? Element, string? About, int Properties, string? Markup)>();
            for (var index = 0; index < gallery.PageNames.Count; index++)
            {
                gallery.ShowPage(index);
                gallery.UpdateLayout();
                var page = gallery.GetVisualDescendants().OfType<GalleryPage>().Single();
                shown.Add((gallery.PageNames[index], page.Title, page.Element, page.About, page.PropertyRows?.Count ?? 0, page.Markup));
            }

            return Task.FromResult(shown);
        });

        Assert.Equal(["Colors", "Text", "Icon", "Button", "SplitButton", "DropDownButton", "MenuFlyout", "ButtonGroup", "Field", "TextBox", "SearchBox", "ComboBox", "MultiSelect", "SegmentedInput", "ToggleSwitch", "CheckBox", "RadioButton", "Banner", "Toast", "Dialog", "ConfirmationFlyout", "InfoButton", "ProgressBar", "ProgressRing", "BusyIndicator", "TabBar", "Breadcrumb", "Card", "Table", "ActionList", "Expander", "Thumbnail", "Chip", "TagChipRow", "IconText", "CodeBlock", "Separator", "PageBodyPanel", "ContentHeaderPanel", "TileRowPanel", "TileGrid"], pages.Select(page => page.Name));
        Assert.All(pages, page =>
        {
            Assert.Equal(page.Name, page.Title);
            Assert.False(string.IsNullOrWhiteSpace(page.Element));
            Assert.False(string.IsNullOrWhiteSpace(page.About));
            if (page.Name != "Colors")
                Assert.NotEqual(0, page.Properties);
            Assert.False(string.IsNullOrWhiteSpace(page.Markup));
        });
    }

    /// <summary>The Colors page lists every brush, and the table of the Text page every text class, so one that the library gains is not left out.</summary>
    [Fact]
    public async Task TheColorsAndTextPages_ShowEveryBrushAndEveryTextClass()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var (brushes, classes) = await OnMainWindowAsync(harness, (window, entry) =>
        {
            entry.Open();
            var gallery = entry.Gallery!;
            gallery.ShowPage(gallery.PageNames.ToList().IndexOf("Colors"));
            gallery.UpdateLayout();
            var brushes = gallery.GetVisualDescendants().OfType<ItemsControl>().SelectMany(list => list.Items.OfType<GalleryColor>()).Select(color => color.Name).ToList();
            gallery.ShowPage(gallery.PageNames.ToList().IndexOf("Text"));
            gallery.UpdateLayout();
            var classes = gallery.GetVisualDescendants().OfType<GalleryPage>().Single().ClassRows!.Select(row => row.Name).ToList();
            return Task.FromResult((brushes, classes));
        });

        var themes = Path.Combine(SourceFiles.Folder, "Borea.UI", "Themes");
        Assert.Equal(Named("Colors.axaml", "x:Key=\"(Brush\\.\\w+)\""), brushes.Order(StringComparer.Ordinal));
        Assert.Equal(Named("Type.axaml", "Selector=\"([^\"]+)\"").SelectMany(ClassNameTests.ClassesNamedBy).Distinct().Order(StringComparer.Ordinal), classes.Order(StringComparer.Ordinal));

        IEnumerable<string> Named(string file, string pattern) =>
            Regex.Matches(File.ReadAllText(Path.Combine(themes, file)), pattern).Select(match => match.Groups[1].Value).Order(StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheGallerysSidebar_SwitchesTheAppsTheme()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var (light, dark) = await OnMainWindowAsync(harness, (window, entry) =>
        {
            entry.Open();
            var gallery = entry.Gallery!;
            Press(gallery, "LightButton");
            var light = Application.Current!.RequestedThemeVariant;
            Press(gallery, "DarkButton");
            return Task.FromResult((light, Application.Current.RequestedThemeVariant));
        });

        Assert.Equal(ThemeVariant.Light, light);
        Assert.Equal(ThemeVariant.Dark, dark);
    }

    [Fact]
    public async Task TheGallerysSidebar_ShowsWhichThemeIsOn()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var (opened, changed, fromTheApp) = await OnMainWindowAsync(harness, (window, entry) =>
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            entry.Open();
            var gallery = entry.Gallery!;
            string On() => string.Join(" ", new[] { "DarkButton", "LightButton" }
                .Where(name => gallery.FindControl<Button>(name)!.Classes.Contains("active")));

            var opened = On();
            Press(gallery, "LightButton");
            var changed = On();

            // a change made in the app, as Settings makes it, shows in the gallery too
            Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
            return Task.FromResult((opened, changed, On()));
        });

        Assert.Equal("DarkButton", opened);
        Assert.Equal("LightButton", changed);
        Assert.Equal("DarkButton", fromTheApp);
    }

    [Fact]
    public async Task ClosingTheGallery_PutsTheAppsThemeBack()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var theme = await OnMainWindowAsync(harness, (window, entry) =>
        {
            var before = Application.Current!.RequestedThemeVariant;
            entry.Open();
            Press(entry.Gallery!, "LightButton");
            entry.Gallery!.Close();
            return Task.FromResult(Application.Current.RequestedThemeVariant == before);
        });

        Assert.True(theme);
    }

    private static void Press(GalleryWindow gallery, string name) =>
        gallery.FindControl<Button>(name)!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    private static Task<T> OnMainWindowAsync<T>(ViewModelHarness harness, Func<MainWindow, GalleryEntry, Task<T>> body) =>
        HeadlessApp.RunAsync(harness, async () =>
        {
            var window = new MainWindow { DataContext = harness.ViewModel };
            var entry = GalleryEntry.AddTo(window);
            window.Show();
            try
            {
                window.UpdateLayout();
                return await body(window, entry);
            }
            finally
            {
                window.Close();
            }
        });
}
