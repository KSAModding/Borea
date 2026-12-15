using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Borea.App.Views;

/// <summary>
/// The bar of tabs that switches the view inside a page: a pill in the header
/// colour that fills its column and holds the tab buttons. The page says which
/// tab is chosen, with the class <c>active</c> on it. The chosen tab shows as
/// purple words, or filled in a bar with the class <c>filled</c>, for a page
/// with no main action of its own.
/// </summary>
public sealed class TabBar : ItemsControl
{
    /// <summary>A tab is its own container, so a tab that is hidden takes no room and no gap.</summary>
    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey) =>
        NeedsContainer<Button>(item, out recycleKey);

    /// <summary>
    /// Keeps the arrow keys from moving the focus between the tabs, as in a row
    /// of buttons. Tab reaches every tab.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
    }
}

/// <summary>
/// Lays out the tabs of a <see cref="TabBar"/> in one row, 16 apart, with 16 of
/// room at each side of their words. When the row is too narrow for that, the
/// tabs first move closer, down to 4 apart, and then give up room at the sides
/// of their words, down to 4. When even that is too wide, as in a long language
/// in a narrow window, the longest words end in "…", all cut to one width, so
/// the short ones stay whole. A cut tab has the class <c>cut</c> and shows its
/// words in full in its tooltip.
/// </summary>
public sealed class TabBarPanel : Panel
{
    /// <summary>The space between two tabs, while the row has room for it.</summary>
    internal const double Gap = 16;

    /// <summary>The least space between two tabs.</summary>
    internal const double MinGap = 4;

    /// <summary>The room at each side of a tab's words, which the panel gives in place of the tab's own padding.</summary>
    internal const double Room = 16;

    /// <summary>The least room at each side of a tab's words.</summary>
    internal const double MinRoom = 4;

    /// <summary>The room at the sides of each tab and the gap between tabs, from the last measure.</summary>
    private (double Room, double Gap) _fit = (Room, Gap);

    /// <summary>The width the words of a cut tab take, from the last measure.</summary>
    private double _cap = double.PositiveInfinity;

    protected override Size MeasureOverride(Size availableSize)
    {
        var tabs = Children.Where(tab => tab.IsVisible).ToList();
        foreach (var tab in tabs)
            tab.Measure(Size.Infinity);

        var words = tabs.Select(Whole).ToList();
        _fit = Fit(availableSize.Width, words.Sum(), tabs.Count);
        var gaps = Math.Max(0, tabs.Count - 1) * _fit.Gap;
        _cap = Cap(availableSize.Width - tabs.Count * 2 * _fit.Room - gaps, words);
        var width = gaps;
        var height = 0.0;
        foreach (var tab in tabs)
        {
            // the class turns on the "…" before the tab is measured at the narrower width, so only a cut tab can end in it
            var cut = Whole(tab) > _cap;
            tab.Classes.Set("cut", cut);
            if (cut)
                tab.Measure(new Size(_cap, double.PositiveInfinity));
            width += WordsWidth(tab) + 2 * _fit.Room;
            height = Math.Max(height, tab.DesiredSize.Height);
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = 0.0;
        foreach (var tab in Children.Where(tab => tab.IsVisible))
        {
            var width = WordsWidth(tab) + 2 * _fit.Room;
            tab.Arrange(new Rect(left, 0, width, finalSize.Height));
            left += width + _fit.Gap;
        }

        return finalSize;
    }

    /// <summary>The width of a tab's words: the width it asks for, or for a cut tab the one width all cut tabs share.</summary>
    private double WordsWidth(Control tab) => tab.Classes.Contains("cut") ? _cap : Whole(tab);

    /// <summary>The width a tab asks for, in whole pixels, so the tabs and the gaps between them land on whole pixels and no tab is cut by a fraction.</summary>
    private static double Whole(Control tab) => Math.Ceiling(tab.DesiredSize.Width);

    /// <summary>
    /// The room at the sides of each tab and the gap between tabs, for <paramref name="count"/> tabs
    /// whose words are <paramref name="words"/> wide together in a row <paramref name="width"/> wide:
    /// the full room and gap when they fit, else a smaller gap, else less room. Both stay whole
    /// pixels, and neither goes below its least.
    /// </summary>
    internal static (double Room, double Gap) Fit(double width, double words, int count)
    {
        var gaps = count - 1;
        var free = width - words - count * 2 * Room;
        if (count == 0 || free >= gaps * Gap)
            return (Room, Gap);
        if (free >= gaps * MinGap)
            return (Room, Math.Floor(free / gaps));

        var room = Math.Floor((width - words - gaps * MinGap) / (count * 2));
        return (Math.Max(MinRoom, room), MinGap);
    }

    /// <summary>
    /// The widest the words of a tab may be so that the words of all the tabs, <paramref name="words"/>,
    /// fit in <paramref name="width"/>: the short ones keep their whole words and the long ones share
    /// what is left, in whole pixels. Infinite when they all fit already, and nothing when the row has no room for words.
    /// </summary>
    internal static double Cap(double width, IReadOnlyList<double> words)
    {
        if (words.Sum() <= width)
            return double.PositiveInfinity;

        var left = width;
        var sorted = words.Order().ToList();
        for (var index = 0; index < sorted.Count; index++)
        {
            var share = left / (sorted.Count - index);
            if (sorted[index] > share)
                return Math.Max(0, Math.Floor(share));
            left -= sorted[index];
        }

        return double.PositiveInfinity;
    }
}
