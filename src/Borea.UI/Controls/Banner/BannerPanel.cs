using Avalonia;
using Avalonia.Controls;

namespace Borea.UI;

/// <summary>
/// Places the four parts of a banner, in this order: the icon, the words, the actions and the close button. The icon
/// is the first line. A button is taller than that line and keeps room around its own words, so it reaches that far
/// into the banner's padding, and its words stand where the banner's edge is. The actions stand beside the words, or
/// under them when they would take more than a third of the width.
/// </summary>
internal sealed class BannerPanel : Panel
{
    // The height of the first line: an icon.
    private const double Line = 24;

    // The gap between the icon and the words.
    private const double IconGap = 12;

    // The room a button keeps at each side of its words or its icon.
    private const double Reach = 8;

    // The gap between the words and the box of the actions beside them.
    private const double ActionsGap = 16;

    // The gap between the words' last line and the line of the actions under them.
    private const double StackGap = 2;

    private bool _stacked;

    // How far a row of actions reaches above and below its line.
    private double _over;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (icon, words, actions, close) = (Children[0], Children[1], Children[2], Children[3]);
        icon.Measure(Size.Infinity);
        actions.Measure(Size.Infinity);
        close.Measure(Size.Infinity);

        var row = actions.DesiredSize;
        _over = (row.Height - Line) / 2;
        _stacked = row.Width > 0 && !double.IsInfinity(availableSize.Width) && row.Width > availableSize.Width / 3;
        var left = Left(icon);
        var right = Right(row.Width, close);
        words.Measure(new Size(Math.Max(0, availableSize.Width - left - right), double.PositiveInfinity));

        var width = left + words.DesiredSize.Width + right;
        var height = Math.Max(Line, words.DesiredSize.Height);
        if (_stacked)
        {
            actions.Measure(new Size(Math.Max(0, availableSize.Width - left + Reach), double.PositiveInfinity));
            width = Math.Max(width, left - Reach + actions.DesiredSize.Width);
            height = words.DesiredSize.Height + StackGap + actions.DesiredSize.Height - 2 * _over;
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (icon, words, actions, close) = (Children[0], Children[1], Children[2], Children[3]);
        var left = Left(icon);
        var row = actions.DesiredSize;
        var closeLeft = finalSize.Width + Reach - close.DesiredSize.Width;
        var end = close.IsVisible ? closeLeft : finalSize.Width + Reach;

        icon.Arrange(new Rect(0, OnTheLine(icon.DesiredSize.Height), icon.DesiredSize.Width, icon.DesiredSize.Height));
        close.Arrange(new Rect(closeLeft, OnTheLine(close.DesiredSize.Height), close.DesiredSize.Width, close.DesiredSize.Height));
        words.Arrange(new Rect(left, 0, Math.Max(0, finalSize.Width - left - Right(row.Width, close)), words.DesiredSize.Height));
        actions.Arrange(_stacked
            ? new Rect(left - Reach, words.DesiredSize.Height + StackGap - _over, row.Width, row.Height)
            : new Rect(end - row.Width, OnTheLine(row.Height), row.Width, row.Height));

        return finalSize;
    }

    private static double Left(Control icon) => icon.IsVisible ? icon.DesiredSize.Width + IconGap : 0;

    // The room the words leave at the right, for the actions beside them and the close button.
    private double Right(double actionsWidth, Control close)
    {
        var closeRoom = close.IsVisible ? close.DesiredSize.Width - Reach : -Reach;
        if (actionsWidth > 0 && !_stacked)
            return closeRoom + actionsWidth + ActionsGap;
        return close.IsVisible ? closeRoom + Reach : 0;
    }

    private static double OnTheLine(double height) => (Line - height) / 2;
}
