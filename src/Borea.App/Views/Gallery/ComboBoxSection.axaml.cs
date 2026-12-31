using System.Collections.Generic;
using Avalonia.Controls;

namespace Borea.App.Views.Gallery;

public partial class ComboBoxSection : UserControl
{
    /// <summary>The lines a screen writes, as the page shows them.</summary>
    public const string Markup = """
        <ComboBox ItemsSource="{Binding Presets}" SelectedItem="{Binding SelectedPreset}" PlaceholderText="{Binding Localization.SelectAPreset}" />
        <ComboBox Classes="small" ItemsSource="{Binding GameVersions}" SelectedItem="{Binding GameMax}" ui:ClearButton.Text="{Binding Localization.DiscoverGameVersionClearMax}" />
        """;

    /// <summary>The versions of the example with a warning.</summary>
    public static IReadOnlyList<SampleRelease> Releases { get; } =
    [
        new("1.2.0", null),
        new("1.1.0", "This version needs a newer build of the game than the one of this instance."),
        new("1.0.0", null),
    ];

    public ComboBoxSection()
    {
        InitializeComponent();
    }
}

/// <summary>A version in the list of an example, with what speaks against it.</summary>
public sealed record SampleRelease(string Version, string? Warning);
