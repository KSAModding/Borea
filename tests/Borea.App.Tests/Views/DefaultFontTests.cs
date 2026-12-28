using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class DefaultFontTests
{
    [Fact]
    public async Task TheWindowMenusAndTooltips_AreDrawnInPlex()
    {
        var families = await HeadlessApp.RunAsync(async () =>
        {
            var flyout = new MenuFlyout { Items = { new MenuItem { Header = "Open page" } } };
            var opener = new Button { Content = "Opener", Flyout = flyout };
            var tip = new ToolTip { Content = "A tip" };
            ToolTip.SetTip(opener, tip);
            var window = new Window { Width = 400, Height = 300, Content = opener };
            window.Show();
            try
            {
                flyout.ShowAt(opener);
                ToolTip.SetIsOpen(opener, true);
                await HeadlessApp.FramesUntilAsync(() => flyout.IsOpen && ToolTip.GetIsOpen(opener));
                Assert.True(flyout.IsOpen);
                Assert.True(ToolTip.GetIsOpen(opener));
                return new[] { (Visual)opener, (Visual)flyout.Items[0]!, tip }.SelectMany(DrawnFamilies).ToList();
            }
            finally
            {
                ToolTip.SetIsOpen(opener, false);
                window.Close();
            }
        });

        Assert.Equal(3, families.Count);
        Assert.All(families, family => Assert.Equal("IBM Plex Sans", family));
    }

    /// <summary>The families the text under <paramref name="visual"/> is drawn in, read from its shaped runs.</summary>
    private static IEnumerable<string> DrawnFamilies(Visual visual) =>
        visual.GetVisualDescendants().OfType<TextBlock>()
            .SelectMany(text => text.TextLayout.TextLines)
            .SelectMany(line => line.TextRuns)
            .OfType<ShapedTextRun>()
            .Where(run => !string.IsNullOrWhiteSpace(run.Text.ToString()))
            .Select(run => run.GlyphRun.GlyphTypeface.FamilyName)
            .Distinct();
}
