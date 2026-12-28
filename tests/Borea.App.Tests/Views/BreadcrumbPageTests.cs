using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views.Pages;
using Borea.UI;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class BreadcrumbPageTests
{
    /// <summary>
    /// A crumb of a page takes the page's way to a section as it is written
    /// there, and a click on it opens that section.
    /// </summary>
    [Fact]
    public async Task TheSectionCrumbOfAPage_IsALink_AndOpensItsSection()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        viewModel.SetMainWindowLibrary();

        var (isLink, opened) = await HeadlessApp.RunAsync(harness, () =>
        {
            var page = new ListingPage { DataContext = viewModel };
            var window = new Window { Width = 1280, Height = 832, Content = page, DataContext = viewModel };
            window.Show();
            try
            {
                window.UpdateLayout();
                var crumb = page.GetVisualDescendants().OfType<Crumb>().Single(crumb => crumb.Icon == IconKind.Compass);
                var link = crumb.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_Link");
                var isLink = link.IsEffectivelyVisible;
                var middle = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), window)!.Value;
                window.MouseDown(middle, MouseButton.Left);
                window.MouseUp(middle, MouseButton.Left);
                return Task.FromResult((isLink, viewModel.CurrentWindowDiscover));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.True(isLink);
        Assert.True(opened);
    }
}
