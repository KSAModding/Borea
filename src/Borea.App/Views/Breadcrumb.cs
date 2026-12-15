using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;

namespace Borea.App.Views;

/// <summary>
/// The row at the top of a page that says where the page is and leads back: an
/// arrow back on a page under another, then the <see cref="Crumb"/>s, the first
/// with the icon of its section, the others after a "/". What the page adds to
/// the row, such as a refresh button, goes in <see cref="End"/>. Where each
/// crumb leads stays with the page.
/// </summary>
public sealed class Breadcrumb : ItemsControl
{
    public static readonly StyledProperty<ICommand?> BackCommandProperty =
        AvaloniaProperty.Register<Breadcrumb, ICommand?>(nameof(BackCommand));

    /// <summary>The tooltip and the accessible name of the arrow back.</summary>
    public static readonly StyledProperty<string?> BackTextProperty =
        AvaloniaProperty.Register<Breadcrumb, string?>(nameof(BackText));

    /// <summary>Whether the arrow back shows while it has a command, for a page that is under another only some of the time.</summary>
    public static readonly StyledProperty<bool> ShowsBackProperty =
        AvaloniaProperty.Register<Breadcrumb, bool>(nameof(ShowsBack), true);

    /// <summary>What follows the crumbs, in the rest of the row.</summary>
    public static readonly StyledProperty<object?> EndProperty =
        AvaloniaProperty.Register<Breadcrumb, object?>(nameof(End));

    public ICommand? BackCommand
    {
        get => GetValue(BackCommandProperty);
        set => SetValue(BackCommandProperty, value);
    }

    public string? BackText
    {
        get => GetValue(BackTextProperty);
        set => SetValue(BackTextProperty, value);
    }

    public bool ShowsBack
    {
        get => GetValue(ShowsBackProperty);
        set => SetValue(ShowsBackProperty, value);
    }

    public object? End
    {
        get => GetValue(EndProperty);
        set => SetValue(EndProperty, value);
    }

    /// <summary>A crumb is its own container, so a crumb that is hidden takes no room and no gap.</summary>
    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey) =>
        NeedsContainer<Crumb>(item, out recycleKey);

    /// <summary>
    /// Keeps the arrow keys from moving the focus between the links, as in a
    /// row of buttons. Tab reaches every link.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BackCommandProperty || change.Property == ShowsBackProperty)
            PseudoClasses.Set(":back", BackCommand is not null && ShowsBack);
    }
}

/// <summary>
/// One level of a <see cref="Breadcrumb"/>: its name, a link when it has a
/// command, and the icon of its section when it is the first. A crumb without
/// an icon follows a "/".
/// </summary>
public sealed class Crumb : TemplatedControl
{
    public static readonly StyledProperty<Geometry?> IconProperty =
        AvaloniaProperty.Register<Crumb, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<Crumb, string?>(nameof(Text));

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<Crumb, ICommand?>(nameof(Command));

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }
}
