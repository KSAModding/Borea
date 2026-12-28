using System.Collections.Generic;
using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class TagChipRowSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ui:TagChipRow Tags="{Binding AllTags}" />
        <ui:TagChipRow Tags="{Binding AllTags}" Lead="{Binding Localization.DiscoverInstalled}" ShowsLead="{Binding IsInstalled}" LeadTip="{Binding InstalledInText}" />
        """;

    /// <summary>The tags of the examples.</summary>
    public static IReadOnlyList<string> Tags { get; } = ["Parts", "Gameplay", "Audio", "Weapons", "Physics", "Tools", "Visual", "Library"];

    public TagChipRowSection()
    {
        InitializeComponent();
    }
}
