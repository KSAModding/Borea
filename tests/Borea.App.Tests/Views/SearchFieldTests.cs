using System.Runtime.InteropServices;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;
using Borea.App.Views.Pages;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class SearchFieldTests
{
    // The layout box of a line is centered already, so the test measures the drawn letters, which are what a reader sees.
    [Theory]
    [InlineData("")]
    [InlineData("KSA")]
    public async Task SearchField_DrawsItsTextAndItsIconInTheMiddle(string typed)
    {
        var (field, text, icon) = await HeadlessApp.RunAsync(async () =>
        {
            var magnifier = new Avalonia.Controls.Shapes.Path { Classes = { "icon", "size-16" }, Margin = new Thickness(10, 0, 0, 0) };
            // a placeholder without descenders, so its ink runs from the cap height to the baseline
            var box = new TextBox { Classes = { "field", "search" }, PlaceholderText = "Search mods", Text = typed, Width = 280, InnerLeftContent = magnifier };
            var window = new OldScreenWindow { Width = 400, Height = 120, Content = new StackPanel { Margin = new Thickness(20), Children = { box } } };
            magnifier.Data = (Geometry)window.FindResource("Icon.Search")!;
            window.Show();
            window.UpdateLayout();
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = window.CaptureRenderedFrame()!;
            using var buffer = frame.Lock();
            var top = box.TranslatePoint(default, window)!.Value;
            var iconLeft = magnifier.TranslatePoint(default, window)!.Value.X;
            var rows = ((int)top.Y + 3, (int)(top.Y + box.Bounds.Height) - 3);
            var background = Pixel(buffer, (int)(top.X + box.Bounds.Width - 20), (int)(top.Y + box.Bounds.Height / 2));
            (double Field, double Text, double Icon) result = (
                top.Y + box.Bounds.Height / 2,
                InkMiddle(buffer, background, (int)(iconLeft + magnifier.Bounds.Width + 4), (int)(top.X + box.Bounds.Width - 30), rows),
                InkMiddle(buffer, background, (int)iconLeft, (int)(iconLeft + magnifier.Bounds.Width), rows));
            window.Close();
            return result;
        });

        Assert.InRange(text - field, -1, 1);
        Assert.InRange(icon - field, -1, 1);
    }

    [Fact]
    public async Task ClearButton_ShowsOnlyWhileTheFieldHoldsText_AndAClickEmptiesTheFieldAndKeepsItsFocus()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var box = new SearchBox { Width = 280, ClearText = "Clear search" };
            var window = new OldScreenWindow { Width = 400, Height = 120, Content = new StackPanel { Margin = new Thickness(20), Children = { box } } };
            window.Show();
            window.UpdateLayout();
            var clear = ClearButton(box);
            var whileEmpty = clear.IsVisible;

            box.Focus();
            window.KeyTextInput("KSA");
            window.UpdateLayout();
            var typed = (box.Text, clear.IsVisible, Name: AutomationProperties.GetName(clear), Tip: ToolTip.GetTip(clear));

            ClickCenter(window, clear);
            window.UpdateLayout();
            var result = (whileEmpty, typed, AfterClick: (box.Text, clear.IsVisible, box.IsFocused));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.False(seen.whileEmpty);
        Assert.Equal(("KSA", true, "Clear search", "Clear search"), seen.typed);
        Assert.Equal((string.Empty, false, true), seen.AfterClick);
    }

    [Fact]
    public async Task ClearButton_StaysInsideTheField_AndLeavesTheTextItsRoom()
    {
        var (field, button, text) = await HeadlessApp.RunAsync(() =>
        {
            var box = new SearchBox { Width = 280, Text = "KSA" };
            var window = new OldScreenWindow { Width = 400, Height = 120, Content = new StackPanel { Margin = new Thickness(20), Children = { box } } };
            window.Show();
            window.UpdateLayout();
            var clear = ClearButton(box);
            var presenter = box.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.TextPresenter>().Single();
            var result = (
                new Rect(box.Bounds.Size),
                new Rect(clear.TranslatePoint(default, box)!.Value, clear.Bounds.Size),
                new Rect(presenter.TranslatePoint(default, box)!.Value, presenter.Bounds.Size));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.True(field.Deflate(1).Contains(button));
        Assert.InRange(button.Center.Y - field.Center.Y, -0.5, 0.5);
        Assert.True(text.Right <= button.Left);
    }

    [Fact]
    public async Task ClearButtonOfDiscover_EmptiesTheSearchOfTheViewModel()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        harness.ViewModel.SetMainWindowDiscover();
        await harness.ViewModel.EnsureDiscoverLoadedAsync();
        harness.ViewModel.SearchText = "Flight";

        var (name, shown) = await HeadlessApp.RunAsync(harness, () =>
        {
            var window = new MainWindow { DataContext = harness.ViewModel };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var box = window.GetVisualDescendants().OfType<DiscoverPage>().Single().GetVisualDescendants().OfType<Borea.UI.SearchBox>().Single();
                var clear = ClearButton(box);
                var result = (AutomationProperties.GetName(clear), clear.IsEffectivelyVisible);
                ClickCenter(window, clear);
                return Task.FromResult(result);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(harness.Localization.SearchClear, name);
        Assert.True(shown);
        Assert.Equal(string.Empty, harness.ViewModel.SearchText);
    }

    /// <summary>
    /// The round search field heads Discover's filter panel. Every other search field is a regular field
    /// that keeps its magnifier and its x.
    /// </summary>
    [Fact]
    public async Task OnlyDiscoversSearchField_IsRound()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        harness.ViewModel.SetMainWindowDiscover();
        await harness.ViewModel.EnsureDiscoverLoadedAsync();

        var discover = await HeadlessApp.RunAsync(harness, () =>
        {
            var window = new MainWindow { DataContext = harness.ViewModel };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var round = window.GetVisualDescendants().OfType<DiscoverPage>().Single().GetVisualDescendants().OfType<Borea.UI.SearchBox>().Single();
                return Task.FromResult((round.CornerRadius, round.Bounds.Height));
            }
            finally
            {
                window.Close();
            }
        });

        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var searchFields = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "Gallery"))
            .SelectMany(path => XDocument.Load(path).Descendants()
                .Where(element => element.Name.LocalName == "SearchBox")
                .Select(field => (File: Path.GetFileName(path), Round: ((string?)field.Attribute("Classes") ?? "").Split(' ').Contains("round"))))
            .ToList();

        Assert.Equal((new CornerRadius(16), 38d), discover);
        // Discover, the Listing page twice and the search for a dependency
        Assert.Equal(4, searchFields.Count);
        Assert.Equal([("DiscoverPage.axaml", true)], searchFields.Where(field => field.Round));
    }

    private static Button ClearButton(TextBox box) =>
        box.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("search-clear") || button.Name == "PART_ClearButton");

    private static void ClickCenter(Window window, Visual target)
    {
        var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
    }

    private static double InkMiddle(ILockedFramebuffer buffer, Color background, int left, int right, (int Top, int Bottom) rows)
    {
        var inked = Enumerable.Range(rows.Top, rows.Bottom - rows.Top + 1)
            .Where(y => Enumerable.Range(left, right - left).Any(x => Distance(Pixel(buffer, x, y), background) > 60))
            .ToList();
        Assert.NotEmpty(inked);
        return (inked[0] + inked[^1] + 1) / 2.0;
    }

    private static int Distance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    private static Color Pixel(ILockedFramebuffer buffer, int x, int y)
    {
        var offset = y * buffer.RowBytes + x * 4;
        return Color.FromRgb(Marshal.ReadByte(buffer.Address, offset), Marshal.ReadByte(buffer.Address, offset + 1), Marshal.ReadByte(buffer.Address, offset + 2));
    }
}
