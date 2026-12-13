using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Borea.App.Tests.Views;

/// <summary>
/// The controls Borea takes from the Fluent theme draw in Borea's colours, not in the colours of the
/// system or of Fluent itself.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class FluentColorTests
{
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task FluentsAccent_IsBoreasAccent(string theme)
    {
        var (fluent, borea) = await InThemeAsync(theme, window => (ColorOf(window, "SystemAccentColor"), ColorOf(window, "Color.Accent")));

        Assert.Equal(borea, fluent);
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task SelectedText_IsTheAccentAtThirtyPercent_InAFieldAndInSelectableText(string theme)
    {
        var seen = await InThemeAsync(theme, window =>
        {
            var field = new TextBox();
            field.Classes.Add("field");
            var words = new SelectableTextBlock();
            window.Content = new StackPanel { Children = { field, words } };
            window.UpdateLayout();
            return (Accent: ColorOf(window, "Color.Accent"), Brushes: new[] { field.SelectionBrush, words.SelectionBrush }
                .Select(brush => brush is ISolidColorBrush solid ? (solid.Color, solid.Opacity) : default((Color Color, double Opacity)?))
                .ToArray());
        });

        Assert.All(seen.Brushes, brush =>
        {
            Assert.NotNull(brush);
            Assert.Equal(seen.Accent, brush.Value.Color);
            Assert.Equal(0.3, brush.Value.Opacity, 3);
        });
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ACheckbox_ThatIsChecked_IsDrawnLikeTheRadio_UnderThePointerAndPressed(string theme)
    {
        string[] states = ["Checked", "CheckedPointerOver", "CheckedPressed", "Indeterminate", "IndeterminatePointerOver", "IndeterminatePressed"];
        var seen = await InThemeAsync(theme, window => (
            Fill: ColorOf(window, "RadioButtonOuterEllipseCheckedFill"),
            Dot: ColorOf(window, "RadioButtonCheckGlyphFill"),
            Fills: states.Select(state => ColorOf(window, "CheckBoxCheckBackgroundFill" + state)).ToArray(),
            // Fluent has no stroke of its own for the plain checked state: the fill covers it
            Strokes: states.Skip(1).Select(state => ColorOf(window, "CheckBoxCheckBackgroundStroke" + state)).ToArray(),
            Checks: states.Select(state => ColorOf(window, "CheckBoxCheckGlyphForeground" + state)).ToArray()));

        Assert.All(seen.Fills, fill => Assert.Equal(seen.Fill, fill));
        Assert.All(seen.Strokes, stroke => Assert.Equal(seen.Fill, stroke));
        Assert.All(seen.Checks, check => Assert.Equal(seen.Dot, check));
    }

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

    private static async Task<T> InThemeAsync<T>(string theme, Func<Window, T> read)
    {
        return await HeadlessApp.RunAsync(async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var window = new Window { Width = 400, Height = 200 };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(2);
                return read(window);
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });
    }
}
