using Avalonia.Data.Converters;
using Borea.Core.Mods;
using Borea.UI;

namespace Borea.App.Views;

/// <summary>The icon that stands in for the picture of a mod, a pack, a vehicle or a save, by its type.</summary>
public static class ContentIcon
{
    public static FuncValueConverter<ContentType?, IconKind?> FromType { get; } = new(type =>
        type switch
        {
            null => null,
            ContentType.ModPack => IconKind.Cube,
            ContentType.Vehicle => IconKind.Cylinder,
            ContentType.Save => IconKind.Planet,
            _ => IconKind.PuzzlePiece,
        });
}
