using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The code block: a well with the text of a file or a log in the mono font.</summary>
public sealed class CodeBlockTests
{
    private const string Text = "{\n  \"id\": \"MeasureTools\"\n}";

    [Fact]
    public async Task AText_CanBeSelected_InTheMonoFont_12InsideAWell()
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new CodeBlock { Content = Text }, block =>
        {
            var box = block.GetVisualDescendants().OfType<ContentPresenter>().First();
            var words = block.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
            return (words.Text, words.FontSize,
                Mono: Equals(words.FontFamily, (FontFamily)block.FindResource("Font.Mono")!),
                Start: words.TranslatePoint(default, block)!.Value,
                Well: ReferenceEquals(box.Background, block.FindResource("Brush.Well")));
        }));

        Assert.Equal((Text, 12, true, new Point(12, 12), true), look);
    }

    [Fact]
    public async Task LinesThatAScreenGives_TakeTheMonoFont_AndKeepTheirColor()
    {
        var (mono, size, danger) = await HeadlessApp.RunAsync(() =>
        {
            var line = new TextBlock { Text = "- removed", Classes = { "danger" } };
            return ThemedWindow.Read(new CodeBlock { Content = new StackPanel { Children = { line } } }, block =>
                (Equals(line.FontFamily, (FontFamily)block.FindResource("Font.Mono")!), line.FontSize, ReferenceEquals(line.Foreground, block.FindResource("Brush.Danger"))));
        });

        Assert.True(mono);
        Assert.Equal(12, size);
        Assert.True(danger);
    }

    [Fact]
    public async Task InlineCode_HasTheFontAndTheFillOfTheBlock_AndTheColorOfItsSentence()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var code = new Run("mod.toml") { Classes = { "inline-code" } };
            return ThemedWindow.Read(new TextBlock { Classes = { "body-md", "secondary" }, Inlines = [new Run("A mod has a "), code] }, text =>
                (Mono: Equals(code.FontFamily, (FontFamily)text.FindResource("Font.Mono")!), code.FontSize,
                    Well: ReferenceEquals(code.Background, text.FindResource("Brush.Well")), SameColor: ReferenceEquals(code.Foreground, text.Foreground)));
        });

        Assert.Equal((true, 12, true, true), look);
    }
}
