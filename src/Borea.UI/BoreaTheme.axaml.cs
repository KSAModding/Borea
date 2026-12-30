using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Borea.UI;

/// <summary>
/// Borea's look, the way an app takes Fluent: <c>&lt;ui:BoreaTheme /&gt;</c> first in the app's styles, so the app's
/// own styles come after and win. It holds Fluent, Borea.UI's resources, the basic look and the text styles. Pair it with
/// <see cref="BoreaAppBuilderExtensions.WithBoreaFont"/>.
/// </summary>
public sealed class BoreaTheme : Styles
{
    static BoreaTheme()
    {
        ComboBoxClear.Register();
        CutText.Register();
        DropdownAnimation.Register();
    }

    public BoreaTheme(IServiceProvider? serviceProvider = null)
    {
        AvaloniaXamlLoader.Load(serviceProvider, this);
        TakeColorsIntoFluent();
    }

    /// <summary>
    /// Fluent's palette holds plain colors and cannot read a resource while it loads, so each theme's palette
    /// takes Borea.UI's accent and text color here, and each color is written in one place. BaseHigh is the color
    /// every window, popup and control gives its text, so a text sets no color of its own to be in the text color.
    /// Fluent reads BaseHigh once, when a control first asks for one of its brushes, so this runs before any control.
    /// </summary>
    private void TakeColorsIntoFluent()
    {
        foreach (var (theme, palette) in this.OfType<FluentTheme>().Single().Palettes)
        {
            palette.BaseHigh = ColorOf(theme, "Color.Text");
            palette.Accent = ColorOf(theme, "Color.Accent");
        }
    }

    private Color ColorOf(ThemeVariant theme, string key)
    {
        return Resources.TryGetResource(key, theme, out var value) && value is Color color
            ? color
            : throw new InvalidOperationException($"Borea.UI defines no {key} for the {theme} theme.");
    }
}
