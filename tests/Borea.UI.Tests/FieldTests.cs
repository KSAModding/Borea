using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The field row: a label, a hint under it, the field, and under it one line with the error and the count.
/// </summary>
public sealed class FieldTests
{
    /// <summary>The parts stand 6 apart, a part left out takes no room, and a screen reader finds the hint.</summary>
    [Fact]
    public async Task TheLabel_TheHint_AndTheField_StandSixApart_AndAPartLeftOutTakesNoRoom()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var whole = new Field { Header = "Name", Description = "Shown on the mod's page.", Content = new TextBox() };
            var bare = new Field { Content = new TextBox() };
            return ThemedWindow.Read(new StackPanel { Children = { whole, bare } }, _ =>
            {
                var words = whole.GetVisualDescendants().OfType<TextBlock>().Where(text => text.TemplatedParent == whole && text.IsVisible).ToArray();
                var box = (TextBox)whole.Content!;
                double Top(Visual visual) => visual.TranslatePoint(default, whole)!.Value.Y;
                return (Label: words[0].Classes.Contains("heading-sm"), Hint: words[1].Classes.Contains("body-sm") && words[1].Classes.Contains("secondary"),
                    LabelToHint: Top(words[1]) - words[0].Bounds.Bottom, HintToField: Top(box) - (Top(words[1]) + words[1].Bounds.Height),
                    Bare: bare.Bounds.Height, Box: box.Bounds.Height,
                    HintIsRead: ControlAutomationPeer.CreatePeerForElement(words[1]).IsControlElement());
            });
        });

        Assert.True(seen.Label);
        Assert.True(seen.Hint);
        Assert.Equal(6, seen.LabelToHint);
        Assert.Equal(6, seen.HintToField);
        Assert.Equal(seen.Box, seen.Bare);
        Assert.True(seen.HintIsRead);
    }

    /// <summary>The label is also the name a screen reader says, and changes with it. A field without a label keeps the name its screen gives.</summary>
    [Fact]
    public async Task TheLabel_NamesTheField()
    {
        var names = await HeadlessApp.RunAsync(() =>
        {
            var labelled = new Field { Header = "Name", Content = new TextBox() };
            var bare = new Field { Content = new TextBox { [AutomationProperties.NameProperty] = "Reason" } };
            string? Name(Field field) => ControlAutomationPeer.CreatePeerForElement((TextBox)field.Content!).GetName();
            var first = Name(labelled);
            labelled.Header = "Spielname";
            return (first, Name(labelled), Name(bare));
        });

        Assert.Equal(("Name", "Spielname", "Reason"), names);
    }

    /// <summary>The count stands under the field at the right, the error takes the rest of its line, and a screen reader finds the count.</summary>
    [Fact]
    public async Task TheCount_StandsUnderTheField_AndSharesItsLineWithTheError()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var field = new Field { Header = "In one sentence", Count = "74 of 280", Content = new TextBox(), Width = 300 };
            return ThemedWindow.Read(new StackPanel { Children = { field } }, panel =>
            {
                Rect Place(Visual visual) => new(visual.TranslatePoint(default, field)!.Value, visual.Bounds.Size);
                TextBlock Words(string text) => field.GetVisualDescendants().OfType<TextBlock>().Single(words => words.IsVisible && words.Text == text);
                var count = Words("74 of 280");
                var alone = Place(count);
                field.Error = "One sentence can have at most 280 characters, and this one has more.";
                panel.UpdateLayout();
                var error = Place(Words(field.Error));
                return (Under: alone.Y - Place((TextBox)field.Content!).Bottom, AtTheEnd: alone.Right, Stays: Place(count).Position == alone.Position,
                    SameLine: error.Y == alone.Y, Apart: error.Right <= alone.X - 16, Read: ControlAutomationPeer.CreatePeerForElement(count).IsControlElement());
            });
        });

        Assert.Equal((6d, 300d, true, true, true, true), seen);
    }

    /// <summary>The error turns the line of a text field and of a select red, and its words stand under the box in the danger color. A screen reader reads them with the box.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnError_GivesTheFieldARedLine_AndRedWordsUnderIt_AndGoesAgain(bool select)
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            Control box = select ? new ComboBox { ItemsSource = new[] { "English" }, SelectedIndex = 0 } : new TextBox { Text = "Orbital/tools" };
            var field = new Field { Header = "Name", Content = box, Error = "A name cannot hold a slash." };
            return ThemedWindow.Read(new StackPanel { Children = { field } }, panel =>
            {
                var danger = ((ISolidColorBrush)field.FindResource("Brush.Danger")!).Color;
                Color Line() => ((ISolidColorBrush)box.GetVisualDescendants().OfType<Border>().First(border => border.Name is "PART_BorderElement" or "Background").BorderBrush!).Color;
                var words = field.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == "A name cannot hold a slash.");
                var with = (Red: Line() == danger, Body: words.Classes.Contains("body-md"), Words: ((ISolidColorBrush)words.Foreground!).Color == danger,
                    Under: words.TranslatePoint(default, box)!.Value.Y, Read: ControlAutomationPeer.CreatePeerForElement(box).GetHelpText());
                // an open select draws its line of focus over the red one
                if (box is ComboBox opened)
                {
                    opened.IsDropDownOpen = true;
                    panel.UpdateLayout();
                    var focusLine = opened.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "HighlightBackground");
                    with.Red &= focusLine.IsVisible && ((ISolidColorBrush)focusLine.BorderBrush!).Color == danger;
                    opened.IsDropDownOpen = false;
                }

                field.Error = null;
                panel.UpdateLayout();
                return (With: with, After: Line() == danger, HasErrors: DataValidationErrors.GetHasErrors(box), Height: box.Bounds.Height);
            });
        });

        // the words start 6 under a box of 38
        Assert.Equal((true, true, true, 44d, "A name cannot hold a slash."), seen.With);
        Assert.False(seen.After);
        Assert.False(seen.HasErrors);
        Assert.Equal(38, seen.Height);
    }

    [Fact]
    public async Task TheError_CanBeSelected_AndIsNoStopForTab()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var field = new Field { Error = "A name cannot hold a slash.", Content = new TextBox() };
            return ThemedWindow.Read(field, _ =>
            {
                var error = field.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
                error.SelectAll();
                return (error.SelectedText, error.Focusable, error.IsTabStop);
            });
        });

        Assert.Equal(("A name cannot hold a slash.", true, false), seen);
    }

    /// <summary>The field's own binding says that its first value is fine, which clears an error that was there before.</summary>
    [Fact]
    public async Task AnErrorThatIsThereBeforeTheField_ShowsWithIt()
    {
        var shows = await HeadlessApp.RunAsync(() =>
        {
            var box = new TextBox { [!TextBox.TextProperty] = new Binding("Header") };
            var field = new Field { Error = "A name cannot hold a slash.", Content = box };
            return ThemedWindow.Read(new StackPanel { Children = { field }, DataContext = new Field { Header = "Orbital/tools" } }, _ =>
            {
                Dispatcher.UIThread.RunJobs();
                return (box.Text, HasErrors: DataValidationErrors.GetHasErrors(box));
            });
        });

        Assert.Equal(("Orbital/tools", true), shows);
    }
}
