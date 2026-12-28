using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The progress bar: Fluent's bar, 6 high or 4 with small, the accent on a Brush.Divider track, rounded as a pill,
/// as wide as the screen writes it.
/// </summary>
public sealed class ProgressBarTests
{
    /// <summary>The theme changes the look only: the bar keeps Fluent's template, so it still fills and moves.</summary>
    [Fact]
    public async Task TheTheme_IsBasedOnFluents()
    {
        var (theme, fluents, indicator) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new ProgressBar { Value = 40 }, bar =>
        {
            var fluent = TopLevel.GetTopLevel(bar)!.Styles.OfType<BoreaTheme>().Single().OfType<FluentTheme>().Single();
            fluent.TryGetResource(typeof(ProgressBar), bar.ActualThemeVariant, out var fluentTheme);
            return ((ControlTheme)bar.FindResource(typeof(ProgressBar))!, fluentTheme,
                bar.GetVisualDescendants().OfType<Border>().Any(border => border.Name == "PART_Indicator"));
        }));

        Assert.NotNull(fluents);
        Assert.NotSame(fluents, theme);
        Assert.Same(fluents, theme.BasedOn);
        Assert.True(indicator);
    }

    [Fact]
    public async Task ABar_Is6High_AndSmallIs4()
    {
        var (plain, small) = await HeadlessApp.RunAsync(() =>
        {
            var smallBar = new ProgressBar { Classes = { "small" } };
            return ThemedWindow.Read(new StackPanel { Children = { new ProgressBar(), smallBar } }, panel =>
                (panel.Children[0].Bounds.Height, smallBar.Bounds.Height));
        });

        Assert.Equal(6, plain);
        Assert.Equal(4, small);
    }

    [Fact]
    public async Task TheFillAndTheCorners_ComeFromTheTokens()
    {
        var (fill, corners) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new ProgressBar(), bar =>
            (ReferenceEquals(bar.Foreground, bar.FindResource("Brush.Accent")), bar.CornerRadius == (CornerRadius)bar.FindResource("Radius.Pill")!)));

        Assert.True(fill);
        Assert.True(corners);
    }

    [Fact]
    public async Task TheTrack_IsTheDivider()
    {
        var track = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new ProgressBar(), bar =>
            ReferenceEquals(bar.Background, bar.FindResource("Brush.Divider"))));

        Assert.True(track);
    }

    /// <summary>Fluent holds a bar at least 200 wide; the theme lifts that, so a bar draws the width its screen writes.</summary>
    [Fact]
    public async Task ABar_DrawsTheWidthItIsGiven()
    {
        var (narrow, small) = await HeadlessApp.RunAsync(() =>
        {
            var smallBar = new ProgressBar { Classes = { "small" }, Width = 32, IsIndeterminate = true };
            return ThemedWindow.Read(new StackPanel { Children = { new ProgressBar { Width = 38 }, smallBar } }, panel =>
                (panel.Children[0].Bounds.Width, smallBar.Bounds.Width));
        });

        Assert.Equal(38, narrow);
        Assert.Equal(32, small);
    }
}
