using System.Globalization;
using Borea.App.Views;
using Borea.Core.Mods;
using Borea.UI;

namespace Borea.App.Tests.Views;

public sealed class ContentIconTests
{
    [Theory]
    [InlineData(ContentType.Mod, IconKind.PuzzlePiece)]
    [InlineData(ContentType.ModLoader, IconKind.PuzzlePiece)]
    [InlineData(ContentType.Unknown, IconKind.PuzzlePiece)]
    [InlineData(ContentType.ModPack, IconKind.Cube)]
    [InlineData(ContentType.Vehicle, IconKind.Cylinder)]
    [InlineData(ContentType.Save, IconKind.Planet)]
    [InlineData(null, null)]
    public void FromType_IsTheIconOfTheType_OrNoneWithoutOne(ContentType? type, IconKind? icon)
    {
        Assert.Equal(icon, ContentIcon.FromType.Convert(type, typeof(IconKind?), null, CultureInfo.InvariantCulture));
    }
}
