using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;

namespace Borea.App.Tests.Views;

/// <summary>A window with the old styles, as a screen that does not use Borea.UI yet has them.</summary>
internal sealed class OldScreenWindow : Window
{
    public OldScreenWindow()
    {
        var source = new Uri("avares://Borea.App/Views/Legacy/LegacyStyles.axaml");
        Styles.Add(new StyleInclude(source) { Source = source });
    }

    protected override Type StyleKeyOverride => typeof(Window);
}
