using Avalonia;
using Avalonia.Controls;
using Borea.App.ViewModels;

namespace Borea.App.Views;

/// <summary>The ring on a mod or a pack that an install changes. The card and the Tasks drawer hold its size, its time and its buttons.</summary>
public partial class InstallRing : UserControl
{
    public static readonly StyledProperty<InstallMark?> MarkProperty =
        AvaloniaProperty.Register<InstallRing, InstallMark?>(nameof(Mark));

    public static readonly StyledProperty<bool> IsLargeProperty =
        AvaloniaProperty.Register<InstallRing, bool>(nameof(IsLarge));

    public InstallRing()
    {
        InitializeComponent();
    }

    public InstallMark? Mark
    {
        get => GetValue(MarkProperty);
        set => SetValue(MarkProperty, value);
    }

    /// <summary>As big as an add button, whose place it takes, and not as an icon button.</summary>
    public bool IsLarge
    {
        get => GetValue(IsLargeProperty);
        set => SetValue(IsLargeProperty, value);
    }
}
