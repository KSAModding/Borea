using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Borea.UI;

namespace Borea.App.Views.Gallery;

public partial class IconSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:Icon Kind="MagnifyingGlass" Size="16" Weight="Bold" />
        <ui:Icon Kind="X" />
        <ui:Icon Classes.open="{Binding IsExpanded}" Kind="CaretDown" Size="16" />
        """;

    /// <summary>Every icon of the library, in the order of Icons.txt.</summary>
    public static IReadOnlyList<IconKind> Kinds { get; } = Enum.GetValues<IconKind>();

    public IconSection()
    {
        InitializeComponent();
    }
}
