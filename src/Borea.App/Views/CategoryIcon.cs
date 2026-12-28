using Avalonia.Data.Converters;
using Borea.UI;

namespace Borea.App.Views;

/// <summary>
/// The icon of a Discover category row. A tag without an icon of its own and
/// the Other row show the tag icon, because the index can add tags between releases.
/// </summary>
public static class CategoryIcon
{
    public static FuncValueConverter<string?, IconKind?> FromTag { get; } = new(tag =>
        tag?.ToLowerInvariant() switch
        {
            "parts" => IconKind.Cylinder,
            "celestial" => IconKind.Planet,
            "gameplay" => IconKind.Joystick,
            "user-interface" => IconKind.Cursor,
            "visual" => IconKind.Image,
            "audio" => IconKind.SpeakerLow,
            "tools" => IconKind.Eyedropper,
            _ => IconKind.Tag,
        });
}
