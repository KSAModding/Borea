using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Borea.UI;

namespace Borea.App.Tests.Views;

/// <summary>What opens when the pointer rests on a text: the whole text where it is cut off, and a tooltip that says something else first.</summary>
[Collection(HeadlessCollection.Name)]
public sealed class CutTextTests
{
    private const string Name = "Advanced Flight Computer";

    [Theory]
    [InlineData(400, null, null)]
    [InlineData(80, null, Name)]
    [InlineData(400, Name, null)]
    [InlineData(80, Name, Name)]
    [InlineData(400, "In the folder AFC", "In the folder AFC")]
    [InlineData(80, "In the folder AFC", "In the folder AFC")]
    public async Task AText_OpensItsOwnTooltip_OrTheWholeTextWhereItIsCut(double width, string? tip, string? opens)
    {
        Assert.Equal(opens, await Opened(() => new TextBlock { Text = Name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = width }, tip));
    }

    [Fact]
    public async Task ASelectableText_OpensTheWholeTextWhereItIsCut()
    {
        Assert.Equal(Name, await Opened(() => new SelectableTextBlock { Text = Name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 80 }));
    }

    /// <summary>The words of a control stand in its template, and the tooltip a screen gives is on the control.</summary>
    [Theory]
    [InlineData(400, null, null)]
    [InlineData(80, null, Name)]
    [InlineData(400, Name, null)]
    [InlineData(80, Name, Name)]
    [InlineData(80, "Installed in Default", "Installed in Default")]
    public async Task TheWordsOfAControl_OpenTheControlsTooltip_OrTheWholeTextWhereTheyAreCut(double width, string? tip, string? opens)
    {
        Assert.Equal(opens, await Opened(() => new Chip { Text = Name, MaxWidth = width }, tip));
        Assert.Equal(opens, await Opened(() => new IconText { Classes = { "meta" }, Text = Name, MaxWidth = width }, tip));
        Assert.Equal(opens, await Opened(() => new Button { Classes = { "secondary" }, Content = Name, MaxWidth = width }, tip));
    }

    [Theory]
    [InlineData(400, null)]
    [InlineData(80, Name)]
    public async Task ATabThatTheBarCuts_OpensItsWholeWords(double width, string? opens)
    {
        Assert.Equal(opens, await Opened(() => new TabBar { Width = width, Items = { new Button { Classes = { "tab" }, Content = Name } } }));
    }

    [Theory]
    [InlineData("The download stopped: the host did not answer. Try again later.")]
    [InlineData("The file is open.\nClose it.\nTry again.")]
    public async Task ATextOfMoreLinesThanItMayShow_OpensTheWholeText(string text)
    {
        Assert.Equal(text, await Opened(() => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Width = 160 }));
    }

    /// <summary>A button in a narrow window hides its words, and its tooltip then says what it does.</summary>
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, Name)]
    public async Task ATooltipThatRepeatsAText_OpensWhileTheTextIsHidden(bool showsWords, string? opens)
    {
        Assert.Equal(opens, await Opened(() => new Button
        {
            Classes = { "secondary" },
            Content = new StackPanel { Children = { new Icon { Kind = IconKind.ArrowsOut }, new TextBlock { Text = Name, IsVisible = showsWords } } },
        }, Name));
    }

    /// <summary>The tooltip that is open after the pointer moves onto the words, or null when none is.</summary>
    private static Task<string?> Opened(Func<Control> make, string? tip = null) => HeadlessApp.RunAsync(() =>
    {
        var content = make();
        content.HorizontalAlignment = HorizontalAlignment.Left;
        if (tip is not null)
            ToolTip.SetTip(content, tip);
        var window = new Window { Width = 600, Height = 200, Content = new StackPanel { Children = { content } } };
        window.Show();
        try
        {
            window.UpdateLayout();
            var words = content as TextBlock ?? content.GetVisualDescendants().OfType<TextBlock>().Single();
            Control[] owners = [content, words];
            foreach (var owner in owners)
                ToolTip.SetShowDelay(owner, 0);
            Frame();
            var under = words.IsVisible ? words : content;
            window.MouseMove(under.TranslatePoint(new Point(10, 10), window)!.Value);
            Frame();
            return Task.FromResult(owners.Where(ToolTip.GetIsOpen).Select(ToolTip.GetTip).FirstOrDefault() as string);
        }
        finally
        {
            window.Close();
        }
    });

    private static void Frame()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
}
