using Avalonia;
using Avalonia.Controls;
using Borea.App.ViewModels;

namespace Borea.App.Views;

public enum InstallSlotLook
{
    /// <summary>A ring as big as an icon button.</summary>
    Ring,

    /// <summary>A ring as big as the add button of a Discover row.</summary>
    LargeRing,

    /// <summary>The ring with a word, as high as the large button of a page.</summary>
    Word,
}

/// <summary>The place of an install button. It holds any button, and shows the install in its place while one runs.</summary>
public sealed class InstallSlot : ContentControl
{
    public static readonly StyledProperty<InstallState?> StateProperty =
        AvaloniaProperty.Register<InstallSlot, InstallState?>(nameof(State));

    public static readonly StyledProperty<InstallSlotLook> LookProperty =
        AvaloniaProperty.Register<InstallSlot, InstallSlotLook>(nameof(Look));

    public InstallState? State
    {
        get => GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public InstallSlotLook Look
    {
        get => GetValue(LookProperty);
        set => SetValue(LookProperty, value);
    }
}
