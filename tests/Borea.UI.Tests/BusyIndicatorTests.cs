using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The busy indicator: the moving bar at 38 and its words in body-sm secondary, 12 apart, the words wrapping beside the bar.</summary>
public sealed class BusyIndicatorTests
{
    private const string Short = "Checking...";
    private const string Long = "Borea checks whether your mods are compatible with the current game build...";

    [Fact]
    public async Task TheWords_SitBesideTheMovingBar_12Apart()
    {
        var (bar, words) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new BusyIndicator { Text = Short }, indicator =>
        {
            var parts = Parts(indicator);
            return ((parts.Bar.Bounds, parts.Bar.IsIndeterminate), (parts.Words.Bounds, parts.Words.Text, Classes: parts.Words.Classes.ToArray(), Grey: ReferenceEquals(parts.Words.Foreground, indicator.FindResource("Brush.TextSecondary"))));
        }));

        Assert.Equal(38, bar.Bounds.Width);
        Assert.True(bar.IsIndeterminate);
        Assert.Equal(12, words.Bounds.X - bar.Bounds.Right);
        Assert.Equal(Short, words.Text);
        Assert.Equal(["body-sm", "secondary"], words.Classes);
        Assert.True(words.Grey);
    }

    /// <summary>Long words wrap in a narrow place, and the bar stays centered against them.</summary>
    [Fact]
    public async Task LongWords_WrapBesideTheBar()
    {
        var (oneLine, wrapped, bar) = await HeadlessApp.RunAsync(() =>
        {
            var line = ThemedWindow.Read(new BusyIndicator { Text = Short }, indicator => Parts(indicator).Words.Bounds.Height);
            return ThemedWindow.Read(new BusyIndicator { Text = Long, Width = 200 }, indicator =>
            {
                var parts = Parts(indicator);
                return (line, parts.Words.Bounds, parts.Bar.Bounds);
            });
        });

        Assert.True(wrapped.Height > oneLine * 2, $"the words are {wrapped.Height} high, one line is {oneLine}");
        Assert.True(wrapped.Right <= 200);
        Assert.Equal(wrapped.Center.Y, bar.Center.Y, 0.5);
    }

    [Fact]
    public async Task ItsLiveSetting_ReachesTheWords()
    {
        var setting = await HeadlessApp.RunAsync(() =>
        {
            var indicator = new BusyIndicator { Text = Short };
            AutomationProperties.SetLiveSetting(indicator, AutomationLiveSetting.Polite);
            return ThemedWindow.Read(indicator, shown => AutomationProperties.GetLiveSetting(Parts(shown).Words));
        });

        Assert.Equal(AutomationLiveSetting.Polite, setting);
    }

    [Fact]
    public async Task AScreenReader_FindsTheWords()
    {
        var found = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new BusyIndicator { Text = Short },
            indicator => ControlAutomationPeer.CreatePeerForElement(Parts(indicator).Words).IsControlElement()));

        Assert.True(found);
    }

    /// <summary>The indicator's own bar and words, not the parts inside Fluent's bar.</summary>
    private static (ProgressBar Bar, TextBlock Words) Parts(BusyIndicator indicator)
    {
        var parts = indicator.GetVisualDescendants().OfType<Control>().Where(part => part.TemplatedParent == indicator).ToList();
        return (parts.OfType<ProgressBar>().Single(), parts.OfType<TextBlock>().Single());
    }
}
