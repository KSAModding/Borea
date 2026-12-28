namespace Borea.App.Views;

/// <summary>The sizes of the blocks of a <see cref="MarkdownView"/>.</summary>
internal sealed record MarkdownMetrics(
    string LargeHeadingClass,
    string MediumHeadingClass,
    string SmallHeadingClass,
    string BodyClass,
    double BlockSpacing,
    double ListItemSpacing,
    double ListIndent)
{
    public static readonly MarkdownMetrics Regular = new("heading-lg", "heading-md", "heading-sm", "body-md", 12, 12, 20);

    public static readonly MarkdownMetrics Compact = new("heading-sm", "heading-sm", "heading-xs", "body-sm", 6, 2, 12);

    public string HeadingClass(int level) => level switch
    {
        1 => LargeHeadingClass,
        2 => MediumHeadingClass,
        _ => SmallHeadingClass,
    };
}
