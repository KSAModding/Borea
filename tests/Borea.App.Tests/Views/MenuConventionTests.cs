using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;

namespace Borea.App.Tests.Views;

/// <summary>
/// The destructive item of a menu comes last behind its own separator and wears the danger class,
/// and a separator is the app's divider.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class MenuConventionTests
{
    [Fact]
    public async Task InstanceMenu_EndsWithASeparatorAndTheDangerDelete()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var (lastIsDanger, separatorBefore) = await HeadlessApp.RunAsync(harness, () =>
        {
            var menu = new InstanceMenu();
            var items = ((MenuFlyout)((Button)menu.Content!).Flyout!).Items.ToList();
            var last = Assert.IsType<MenuItem>(items[^1]);
            return Task.FromResult((last.Classes.Contains("danger"), items[^2] is Separator));
        });

        Assert.True(lastIsDanger);
        Assert.True(separatorBefore);
    }

    [Fact]
    public async Task AMenuSeparator_IsDrawnInTheDivider()
    {
        var (drawn, found) = await HeadlessApp.RunAsync(async () =>
        {
            var separator = new Separator();
            var flyout = new MenuFlyout { Items = { new MenuItem { Header = "Open page" }, separator, new MenuItem { Header = "Remove" } } };
            var opener = new Button { Content = "Opener", Flyout = flyout };
            var window = new Window { Width = 400, Height = 300, Content = opener };
            window.Show();
            try
            {
                flyout.ShowAt(opener);
                await HeadlessApp.FramesUntilAsync(() => flyout.IsOpen && separator.IsArrangeValid);
                Assert.True(flyout.IsOpen);
                // what paints the line: the separator itself or a part of its template
                var paints = new[] { separator.Background }
                    .Concat(separator.GetVisualDescendants().OfType<Border>().Select(border => border.Background))
                    .Concat(separator.GetVisualDescendants().OfType<Shape>().Select(shape => shape.Fill))
                    .Where(brush => brush is not null)
                    .ToList();
                var divider = Application.Current!.FindResource("Brush.Divider");
                // read on the UI thread, as text, so a failure can print what was drawn
                return (paints.Select(brush => ReferenceEquals(brush, divider) ? "the divider" : Describe(brush!)).ToList(), divider is not null);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.True(found);
        Assert.NotEmpty(drawn);
        Assert.All(drawn, brush => Assert.Equal("the divider", brush));
    }

    private static string Describe(IBrush brush) =>
        brush is ISolidColorBrush solid ? $"{solid.Color} at {solid.Opacity:0.##}" : brush.GetType().Name;
}
