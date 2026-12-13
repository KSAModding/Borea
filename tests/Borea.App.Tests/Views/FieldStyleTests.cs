using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.App.Tests.Views;

/// <summary>
/// A text field, a select and the select button share one look: a corner of 8 and the page color inside.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class FieldStyleTests
{
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ASelectAndTheSelectButton_LookLikeATextField_AtRestAndUnderThePointer(string theme)
    {
        var seen = await InThemeAsync(theme, async window =>
        {
            var fields = Fields();
            window.Content = Column(fields);
            await HeadlessApp.FramesAsync(2);
            var atRest = fields.Select(Look).ToArray();
            var over = new List<(CornerRadius Corner, Color Fill)>();
            foreach (var field in fields.Skip(1))
            {
                window.MouseMove(Center(field, window));
                await HeadlessApp.FramesAsync(20);
                over.Add(Look(field));
            }

            window.MouseMove(new Point(1, 1));
            return (Window: ColorOf(window, "Color.Window"), AtRest: atRest, Over: over);
        });

        Assert.All(seen.AtRest.Concat(seen.Over), look =>
        {
            Assert.Equal(new CornerRadius(8), look.Corner);
            Assert.Equal(seen.Window, look.Fill);
        });
    }

    private static Control[] Fields() =>
    [
        new TextBox { Classes = { "field" }, Text = "Orbital", Width = 200 },
        new ComboBox { ItemsSource = new[] { "English" }, SelectedIndex = 0, Width = 200 },
        new Button { Classes = { "select" }, Content = "Any", Width = 200 },
    ];

    private static StackPanel Column(IEnumerable<Control> controls)
    {
        var column = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        column.Children.AddRange(controls);
        return column;
    }

    /// <summary>The part of the template that draws the box of the field.</summary>
    private static Visual Box(Control field) => field switch
    {
        TextBox => field.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_BorderElement"),
        ComboBox => field.GetVisualDescendants().OfType<Border>().First(border => border.Name == "Background"),
        Button => field.GetVisualDescendants().OfType<ContentPresenter>().First(),
        _ => throw new ArgumentException($"{field.GetType().Name} is not a field"),
    };

    private static (CornerRadius Corner, Color Fill) Look(Control field) => Box(field) switch
    {
        Border border => (border.CornerRadius, Colour(border.Background)),
        ContentPresenter presenter => (presenter.CornerRadius, Colour(presenter.Background)),
        _ => default,
    };

    private static Color Colour(IBrush? brush) => brush is ISolidColorBrush solid ? solid.Color : default;

    private static Point Center(Visual target, Window window) =>
        target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;

    private static Color ColorOf(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out var value), $"{key} is not a resource");
        return value switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => throw new InvalidOperationException($"{key} is a {value?.GetType().Name}, not a colour"),
        };
    }

    private static async Task<T> InThemeAsync<T>(string theme, Func<Window, Task<T>> read)
    {
        return await HeadlessApp.RunAsync(async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var window = new Window { Width = 400, Height = 400 };
            window.Show();
            try
            {
                return await read(window);
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });
    }
}
