using Avalonia;
using Avalonia.Media;

namespace Borea.UI;

public static class BoreaAppBuilderExtensions
{
    /// <summary>IBM Plex Sans as the default font of the whole app.</summary>
    public static AppBuilder WithBoreaFont(this AppBuilder builder) =>
        builder.With(new FontManagerOptions { DefaultFamilyName = "avares://Borea.UI/Assets/Fonts#IBM Plex Sans" });
}
