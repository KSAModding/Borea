# Borea.UI

The look of the App: colors, text styles, icons and controls, on top of Avalonia's Fluent theme. The project references only Avalonia and does not know the App's view models.

To see the controls, start a Debug build of the App and open the gallery in Settings > About. Each page shows a control with examples, its markup, and its classes and properties. The pages themselves are in [Views/Gallery](../Borea.App/Views/Gallery/GalleryWindow.axaml.cs).

## Setup

The App includes the theme before its own styles, so its own styles win:

```xml
<Application.Styles>
    <ui:BoreaTheme />
    <!-- the App's own styles -->
</Application.Styles>
```

[`.WithBoreaFont()`](BoreaAppBuilderExtensions.cs) on the app builder sets the default font.

`Application.Resources` loads before `Application.Styles`, so a resource there reaches a Borea.UI key with `DynamicResource`. There, `StaticResource` works only inside templates and control themes.

## Structure

| Place | What it holds |
| --- | --- |
| [Themes](Themes/Colors.axaml) | Colors and shadows, text styles, corner radii, motion, state opacities, and Fluent's own resources in Borea's colors |
| [Icons](Icons/Icons.txt) | The icons, from [Phosphor](https://phosphoricons.com) |
| `Controls` | One folder for each control: the look in `.axaml`, any code in `.cs` |
| `Layout` | The panels that lay out a page |

Comments beside the values explain many of them.

## Colors and lines

Views use the `Brush.*` keys from [Colors.axaml](Themes/Colors.axaml), which has a value for the dark and the light theme. A new color needs a `Color.*` value in both themes, one `Brush.*` that uses it, and a line on the gallery's Colors page. Text has the right color by default.

A `Separator` is the line between two parts of a page. `Brush.Divider` is for a line that belongs to a box, such as the one above a table row.

## Corner radius, motion and state

[Radius.axaml](Themes/Radius.axaml), [Motion.axaml](Themes/Motion.axaml) and [Opacity.axaml](Themes/Opacity.axaml) hold the shared values, such as `Radius.Small`, `Motion.Fast` and `Opacity.Off`. Colors fade with [`ui:BrushFade`](Themes/BrushFade.cs), so that a fade from or to transparent does not pass through another color.

## Keys

A `DynamicResource` with a key that does not exist gives no error, so a test looks for unknown keys. If you rename a key, the test lists the places that still use the old name.

## Classes and properties

Classes set how a control looks, and properties set what it shows or does:

```xml
<Button Classes="primary large" Content="{Binding Localization.InstancePlay}" Command="{Binding PlayCommand}" />
```

An unknown class gives no error either, so a test looks for those too. Styles that only one view needs can stay in the App.

## Add an icon

1. Add the icon's Phosphor name to [Icons.txt](Icons/Icons.txt).
2. Run `python3 .github/scripts/write_icons.py`. It downloads Phosphor from npm; `--package` uses a downloaded copy of the same version.
3. Commit Icons.txt and the generated [IconData.g.cs](Icons/IconData.g.cs).

## Tests

- [TokenUseTests](../../tests/Borea.App.Tests/Views/TokenUseTests.cs): views use the shared colors, radii, motion and opacities
- [ResourceKeyTests](../../tests/Borea.App.Tests/Views/ResourceKeyTests.cs) and [ClassNameTests](../../tests/Borea.App.Tests/Views/ClassNameTests.cs): every key and class in the markup exists
- [ColorTokenTests](../../tests/Borea.UI.Tests/ColorTokenTests.cs): both themes have the same colors, and the shades fit together
- [GalleryEntryTests](../../tests/Borea.App.Tests/Views/Gallery/GalleryEntryTests.cs): the gallery shows every color and text style
- [ReadmeTests](../../tests/Borea.UI.Tests/ReadmeTests.cs): the names and links on this page exist
