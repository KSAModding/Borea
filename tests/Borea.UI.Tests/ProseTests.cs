using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Borea.UI.Tests;

/// <summary>The text styles of a text to read: its lines, a link in it and a quote. CodeBlockTests has the code in it.</summary>
public sealed class ProseTests
{
    [Theory]
    [InlineData("body-md", 14, 22)]
    [InlineData("body-sm", 12, 18)]
    public async Task Prose_GivesTheLinesOfABodyStyleMoreRoom(string body, double size, double lineHeight)
    {
        var look = await HeadlessApp.RunAsync(() =>
            ThemedWindow.Read(new SelectableTextBlock { Classes = { body, "prose" }, Text = "Words" }, text => (text.FontSize, text.LineHeight)));

        Assert.Equal((size, lineHeight), look);
    }

    [Fact]
    public async Task InlineLink_IsUnderlined_InTheAccentColor_AndCanBeCodeToo()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var link = new Run("mod.toml") { Classes = { "inline-link", "inline-code" } };
            return ThemedWindow.Read(new TextBlock { Classes = { "body-md" }, Inlines = [new Run("Read "), link] }, text =>
                (Accent: ReferenceEquals(link.Foreground, text.FindResource("Brush.Accent")), Underlined: link.TextDecorations == TextDecorations.Underline,
                    Well: ReferenceEquals(link.Background, text.FindResource("Brush.Well"))));
        });

        Assert.Equal((true, true, true), look);
    }

    [Fact]
    public async Task Quote_HasABarOf3AtItsLeft_And16BeforeItsWords()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var words = new TextBlock { Text = "Words" };
            return ThemedWindow.Read(new Border { Classes = { "quote" }, Child = words }, quote =>
                (quote.BorderThickness, Bar: ReferenceEquals(quote.BorderBrush, quote.FindResource("Brush.BorderStrong")), words.Bounds.X));
        });

        Assert.Equal((new Thickness(3, 0, 0, 0), true, 19d), look);
    }
}
