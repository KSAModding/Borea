using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;

namespace Borea.UI;

/// <summary>
/// The row at the top of a page that says where the page is and leads back: an
/// arrow back on a page under another, then the <see cref="Crumb"/>s, the first
/// with the icon of its section, the others after a "/". What the page adds to
/// the row, such as the line that says which instance a page adds to, goes in
/// <see cref="Actions"/>. Where each
/// crumb leads stays with the page.
/// </summary>
[PseudoClasses(":back")]
public sealed partial class Breadcrumb : ItemsControl
{
    [GeneratedStyledProperty]
    public partial ICommand? BackCommand { get; set; }

    /// <summary>The tooltip and the accessible name of the arrow back.</summary>
    [GeneratedStyledProperty]
    public partial string? BackText { get; set; }

    /// <summary>False hides the arrow back while it has a command, for a page that is under another only some of the time.</summary>
    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool IsBackButtonVisible { get; set; }

    /// <summary>What the page adds after the crumbs. It takes the rest of the row, and the page aligns it there.</summary>
    [GeneratedStyledProperty]
    public partial object? Actions { get; set; }

    static Breadcrumb()
    {
        ActionsProperty.Changed.AddClassHandler<Breadcrumb>((breadcrumb, change) => breadcrumb.Adopt(change));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BackCommandProperty || change.Property == IsBackButtonVisibleProperty)
            PseudoClasses.Set(":back", BackCommand is not null && IsBackButtonVisible);
    }

    /// <summary>
    /// Keeps the arrow keys from moving the focus from a crumb to what a page
    /// writes among the crumbs. Tab reaches every link and button of the row.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
    }

    // what the page writes into Actions is the breadcrumb's own child, so its bindings read the page's data
    private void Adopt(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.OldValue is ILogical old)
            LogicalChildren.Remove(old);
        if (change.NewValue is ILogical added)
            LogicalChildren.Add(added);
    }
}

/// <summary>
/// One level of a <see cref="Breadcrumb"/>: its name, a link when it has a
/// command, and the icon of its section when it is the first. A crumb without
/// an icon follows a "/".
/// </summary>
public sealed partial class Crumb : TemplatedControl
{
    [GeneratedStyledProperty]
    public partial IconKind? Icon { get; set; }

    [GeneratedStyledProperty]
    public partial string? Text { get; set; }

    [GeneratedStyledProperty]
    public partial ICommand? Command { get; set; }
}
