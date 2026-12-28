using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Borea.UI;

/// <summary>
/// A text that is cut off with "…" shows the whole text in a tooltip, so no screen writes that tooltip. The pointer
/// marks a cut text with <c>:cut</c>, and Type.axaml gives such a text its tooltip. A tooltip that a screen gives the
/// text, or what holds the text, comes first. One that only repeats a text the user can read whole stays closed.
/// </summary>
internal static class CutText
{
    internal static void Register()
    {
        InputElement.PointerEnteredEvent.AddClassHandler<TextBlock>((text, _) => ((IPseudoClasses)text.Classes).Set(":cut", IsCut(text) && !HolderHasToolTip(text)));
        ToolTip.ToolTipOpeningEvent.AddClassHandler<Control>((owner, args) => args.Cancel |= ToolTip.GetTip(owner) is string tip && ShowsWhole(owner, tip));
    }

    // a text with line breaks of its own can lose its last lines without a "…"
    private static bool IsCut(TextBlock text) =>
        text.TextLayout.TextLines is [.., var last] lines && (lines.Any(line => line.HasCollapsed) || last.FirstTextSourceIndex + last.Length < text.Text?.Length);

    private static bool HolderHasToolTip(TextBlock text) => text.GetVisualAncestors().OfType<Control>().Any(holder => ToolTip.GetTip(holder) is not null);

    private static bool ShowsWhole(Control owner, string tip) =>
        owner.GetSelfAndVisualDescendants().OfType<TextBlock>().Any(text => text.Text == tip && text.IsEffectivelyVisible && !IsCut(text));
}
