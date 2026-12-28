using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Borea.App.ViewModels;
using Borea.Core.Listings;
using Borea.UI;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using CodeBlock = Markdig.Syntax.CodeBlock;
using Table = Markdig.Extensions.Tables.Table;
using TableRow = Markdig.Extensions.Tables.TableRow;

namespace Borea.App.Views;

/// <summary>
/// Shows a description, release notes or a post. <see cref="MarkdownSyntax"/> parses the text,
/// this control turns its blocks into controls, and <see cref="MarkdownText"/> writes the text of each block.
/// </summary>
public sealed class MarkdownView : StackPanel
{
    public static readonly StyledProperty<string?> MarkdownProperty =
        AvaloniaProperty.Register<MarkdownView, string?>(nameof(Markdown));

    public static readonly StyledProperty<DescriptionImages?> ImagesProperty =
        AvaloniaProperty.Register<MarkdownView, DescriptionImages?>(nameof(Images));

    public static readonly StyledProperty<bool> IsCompactProperty =
        AvaloniaProperty.Register<MarkdownView, bool>(nameof(IsCompact));

    private const string Bullet = "\u2022";

    /// <summary>The source of each shown top level block and the number of children it made, in the order of the children.</summary>
    private List<(string? Source, int Count)> _shown = [];

    /// <summary>The link reference definitions of the shown text.</summary>
    private string _definitions = string.Empty;

    public string? Markdown
    {
        get => GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    /// <summary>The images the description can show. Null shows every image as its alternative text, which fits a changelog.</summary>
    public DescriptionImages? Images
    {
        get => GetValue(ImagesProperty);
        set => SetValue(ImagesProperty, value);
    }

    /// <summary>Small sizes for a text that is one part of a list, such as a changelog, where the heading of an author must not outgrow the name of the mod.</summary>
    public bool IsCompact
    {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    private MarkdownMetrics Metrics => IsCompact ? MarkdownMetrics.Compact : MarkdownMetrics.Regular;

    public MarkdownView()
    {
        Spacing = MarkdownMetrics.Regular.BlockSpacing;
        new MarkdownSelection(this);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsCompactProperty)
            Spacing = Metrics.BlockSpacing;

        if (change.Property == ImagesProperty || change.Property == IsCompactProperty)
            Clear();

        if (change.Property == MarkdownProperty || change.Property == ImagesProperty || change.Property == IsCompactProperty)
            Rebuild();
    }

    private void Clear()
    {
        Children.Clear();
        _shown = [];
    }

    /// <summary>
    /// Keeps the children of the unchanged top level blocks at the start and at the end, so typing rebuilds only the edited blocks,
    /// and an image next to them stays loaded instead of loading again on every key. A block is unchanged when its source is,
    /// and a change of the link reference definitions rebuilds every block, because any block can use them.
    /// </summary>
    private void Rebuild()
    {
        var document = string.IsNullOrWhiteSpace(Markdown) ? null : MarkdownSyntax.Parse(Markdown);
        var blocks = document?.Where(block => block is not LinkReferenceDefinitionGroup).ToList() ?? [];
        var definitions = document is null ? string.Empty : Definitions(document);
        if (definitions != _definitions)
        {
            Clear();
            _definitions = definitions;
        }

        var sources = blocks.Select((block, index) => Source(Markdown!, block, index == blocks.Count - 1)).ToList();
        var start = 0;
        while (start < sources.Count && start < _shown.Count && Same(sources[start], _shown[start].Source))
            start++;

        var end = 0;
        while (end < sources.Count - start && end < _shown.Count - start && Same(sources[^(end + 1)], _shown[^(end + 1)].Source))
            end++;

        var first = _shown.Take(start).Sum(block => block.Count);
        Children.RemoveRange(first, _shown.Skip(start).Take(_shown.Count - start - end).Sum(block => block.Count));

        var built = new Controls();
        var shown = _shown.Take(start).ToList();
        for (var index = start; index < blocks.Count - end; index++)
        {
            var count = built.Count;
            AddBlocks(built, [blocks[index]], Images, Metrics);
            shown.Add((sources[index], built.Count - count));
        }

        Children.InsertRange(first, built);
        shown.AddRange(_shown.Skip(_shown.Count - end));
        _shown = shown;
    }

    /// <summary>
    /// The text that decides what a block draws, or null when the block has no span inside the text. The span starts after the indent
    /// of the first line, but that indent moves the columns of a code block or a list item, so the text starts at the start of the line.
    /// The last block runs to the end of the text, because a code block without a closing fence holds blank lines after its span.
    /// </summary>
    private static string? Source(string markdown, Block block, bool last)
    {
        if (block.Span.Start < 0 || block.Span.Length <= 0 || block.Span.End >= markdown.Length)
            return null;

        var line = block.Span.Start == 0 ? 0 : markdown.LastIndexOf('\n', block.Span.Start - 1) + 1;
        return last ? markdown[line..] : markdown[line..(block.Span.End + 1)];
    }

    /// <summary>A block without a source is never the same as a shown block, so it is always built again.</summary>
    private static bool Same(string? source, string? shown) => source is not null && source == shown;

    /// <summary>
    /// The link reference definitions that the links of the text resolve against. They are read from the registry of the document,
    /// because Markdig keeps each run of definitions in a group of its own at its place in the text, inside a quote or a list too.
    /// A text without definitions gets an empty registry that stays outside the blocks.
    /// </summary>
    private static string Definitions(MarkdownDocument document) =>
        string.Join('\n', document.GetLinkReferenceDefinitions(addGroup: false).Links
            .OrderBy(link => link.Key, StringComparer.Ordinal)
            .Select(link => $"{link.Key}\n{link.Value.Url}\n{link.Value.Title}"));

    /// <summary>A link reference definition, and any block that CommonMark has but this view does not draw, shows nothing.</summary>
    private static void AddBlocks(Controls target, IEnumerable<Block> blocks, DescriptionImages? images, MarkdownMetrics metrics)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case HeadingBlock heading:
                    MarkdownText.Write(target, heading.Inline, metrics.HeadingClass(heading.Level), images, metrics);
                    break;
                case ParagraphBlock paragraph:
                    MarkdownText.Write(target, paragraph.Inline, textClass: null, images, metrics);
                    break;
                case CodeBlock code:
                    target.Add(new Borea.UI.CodeBlock { Content = code.Lines.ToString() });
                    break;
                case HtmlBlock html when MarkdownText.HtmlBlockText(html) is { Length: > 0 } text:
                    var body = MarkdownText.Body(metrics);
                    body.Inlines!.Add(new Run(text));
                    target.Add(body);
                    break;
                case ThematicBreakBlock:
                    target.Add(new Separator());
                    break;
                case ListBlock list:
                    target.Add(List(list, images, metrics));
                    break;
                case QuoteBlock quote:
                    target.Add(new Border
                    {
                        Classes = { "quote" },
                        Child = Blocks(quote, images, metrics),
                    });
                    break;
                case Table table:
                    target.Add(Table(table, images, metrics));
                    break;
            }
        }
    }

    private static StackPanel Blocks(ContainerBlock container, DescriptionImages? images, MarkdownMetrics metrics)
    {
        var panel = new StackPanel { Spacing = metrics.BlockSpacing };
        AddBlocks(panel.Children, container, images, metrics);
        return panel;
    }

    /// <summary>Each item is a row of its marker and its blocks, so a nested list sits one indent deeper than the item that holds it.</summary>
    private static StackPanel List(ListBlock list, DescriptionImages? images, MarkdownMetrics metrics)
    {
        var panel = new StackPanel { Spacing = metrics.ListItemSpacing, Margin = new Thickness(metrics.ListIndent, 0, 0, 0) };
        var number = list.IsOrdered && int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var start) ? start : 1;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var marker = list.IsOrdered ? (number++).ToString(CultureInfo.InvariantCulture) + list.OrderedDelimiter : Bullet;
            var content = Blocks(item, images, metrics);
            Grid.SetColumn(content, 1);
            panel.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                Children =
                {
                    new TextBlock { Text = marker + "  ", Classes = { metrics.BodyClass, "prose" } },
                    content,
                },
            });
        }

        return panel;
    }

    /// <summary>
    /// The header row decides the number of columns, as GFM does. Each column gets a share of the width by the
    /// longest cell in it, so the cells wrap inside the view instead of pushing it wider.
    /// </summary>
    private static Borea.UI.Table Table(Table table, DescriptionImages? images, MarkdownMetrics metrics)
    {
        var rows = table.OfType<TableRow>().ToList();
        var columns = rows.Count > 0 ? rows[0].Count : 0;
        var shares = Enumerable.Range(0, columns)
            .Select(column => Math.Clamp(rows.Max(row => column < row.Count ? row[column].Span.Length : 0), 4, 40))
            .ToList();

        var shown = new Borea.UI.Table();
        var body = new StackPanel();
        foreach (var row in rows)
        {
            var cells = new Grid { ColumnSpacing = 16 };
            for (var column = 0; column < columns; column++)
            {
                cells.ColumnDefinitions.Add(new ColumnDefinition(shares[column], GridUnitType.Star));
                if (column >= row.Count)
                    continue;

                var cell = Blocks((TableCell)row[column], images, metrics);
                Grid.SetColumn(cell, column);
                cells.Children.Add(cell);
            }

            if (row.IsHeader)
            {
                foreach (var text in cells.Children.OfType<StackPanel>().SelectMany(cell => cell.Children.OfType<TextBlock>()))
                    text.Classes.Add("secondary");
                shown.Header = cells;
            }
            else
            {
                body.Children.Add(new Borea.UI.TableRow { Children = { cells } });
            }
        }

        shown.Content = body;
        return shown;
    }

    internal static Control Figure(ListingImage image, string alternativeText)
    {
        var view = new ListingImageView
        {
            Image = image,
            LayoutFromRecord = true,
            Child = new Icon { Kind = IconKind.Image },
        };
        AutomationProperties.SetName(view, alternativeText);

        var frame = new Border { Classes = { "thumbnail" }, HorizontalAlignment = HorizontalAlignment.Left, Child = view };
        if (alternativeText.Length > 0)
            ToolTip.SetTip(frame, alternativeText);

        if (!image.HasCredit)
            return frame;

        var figure = new StackPanel { Spacing = 4, Children = { frame } };
        if (image.Attribution is { } attribution)
            figure.Children.Add(new TextBlock { Text = attribution, Classes = { "body-sm", "secondary" }, TextWrapping = TextWrapping.Wrap });

        if (image.Source is { } source)
        {
            var link = new Button
            {
                Classes = { "tertiary" },
                HorizontalAlignment = HorizontalAlignment.Left,
                Command = image.OpenSourceCommand,
                Content = new Uri(source).Host,
            };
            ToolTip.SetTip(link, source);
            AutomationProperties.SetName(link, source);
            figure.Children.Add(link);
        }

        return figure;
    }

    internal static Border MissingImage(string alternativeText)
    {
        var glyph = new Icon { Kind = IconKind.Image, Size = 24, Margin = new Thickness(0, 0, 8, 0) };
        DockPanel.SetDock(glyph, Dock.Left);
        var row = new DockPanel { Children = { glyph } };
        if (alternativeText.Length > 0)
            row.Children.Add(new TextBlock { Text = alternativeText, Classes = { "body-sm", "secondary" }, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });

        var placeholder = new Border { Classes = { "thumbnail" }, Padding = new Thickness(12, 8), HorizontalAlignment = HorizontalAlignment.Left, Child = row };
        AutomationProperties.SetName(placeholder, alternativeText);
        return placeholder;
    }
}
