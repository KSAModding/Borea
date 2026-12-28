using System.Xml;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Borea.UI;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class ActionListTests
{
    private static T Part<T>(Visual owner, string name) where T : Control =>
        owner.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static Point Center(Visual target, Window window) =>
        target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;

    private static double Left(Visual target, Window window) => target.TranslatePoint(default, window)!.Value.X;

    private static double Top(Visual target, Window window) => target.TranslatePoint(default, window)!.Value.Y;

    private static void Click(Visual target, Window window)
    {
        window.UpdateLayout();
        window.MouseDown(Center(target, window), MouseButton.Left);
        window.MouseUp(Center(target, window), MouseButton.Left);
    }

    /// <summary>The layer a button lays over no fill: its words' color, see-through by the share of the state.</summary>
    private static Color Layer(ActionRow row, string words, string share)
    {
        var color = ((ISolidColorBrush)row.FindResource(words)!).Color;
        return Color.FromArgb((byte)Math.Round((double)row.FindResource(share)! * 255, MidpointRounding.ToEven), color.R, color.G, color.B);
    }

    private static ActionRow[] Rows(Visual owner) => owner.GetVisualDescendants().OfType<ActionRow>().ToArray();

    /// <summary>A row for each string of a list, with the string as its words.</summary>
    private static FuncDataTemplate<string> RowPerString() => new((_, _) =>
    {
        var row = new ActionRow();
        row.Bind(ActionRow.TextProperty, new Binding());
        return row;
    });

    [Fact]
    public async Task Row_ShowsTheIconAndTheTrailingText_OnlyWhenTheyAreSet()
    {
        var parts = await HeadlessApp.RunAsync(() =>
        {
            var window = new Window { Width = 300, Height = 300 };
            var bare = new ActionRow { Text = "Source code" };
            var full = new ActionRow { Icon = IconKind.Copy, Text = "Copy link", TrailingText = "12" };
            window.Content = new ActionList { Items = { bare, full } };
            window.Show();
            window.UpdateLayout();

            (bool Icon, bool Trailing) Shown(ActionRow row) =>
                (Part<Icon>(row, "PART_Icon").IsVisible, Part<TextBlock>(row, "PART_TrailingText").IsVisible);

            var result = (Bare: Shown(bare), Full: Shown(full));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal((false, false), parts.Bare);
        Assert.Equal((true, true), parts.Full);
    }

    [Fact]
    public async Task Row_LightsUpAsAButtonUnderThePointerAndWhilePressed_AndKeepsItsColours()
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var window = new Window { Width = 300, Height = 300 };
            var row = new ActionRow { Icon = IconKind.Copy, Text = "Copy link" };
            var other = new ActionRow { Text = "Share" };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { new ActionList { Items = { row, other } } } };
            window.Show();
            window.UpdateLayout();
            var border = Part<Border>(row, "PART_Row");
            var text = Part<TextBlock>(row, "PART_Text");
            var icon = Part<Icon>(row, "PART_Icon");

            var layer = Layer(row, "Brush.Text", "Opacity.HoverLayer");
            var rest = (border.Background, text.Foreground, Icon: icon.Foreground);
            // in the part of the row that reaches past the list
            window.MouseMove(row.TranslatePoint(new Point(4, row.Bounds.Height / 2), window)!.Value);
            await HeadlessApp.FramesUntilAsync(() => border.Background is ISolidColorBrush brush && brush.Color == layer);
            var over = (border.Background, text.Foreground, Icon: icon.Foreground);
            var middle = Center(row, window);
            var pressedLayer = Layer(row, "Brush.Text", "Opacity.PressedLayer");
            window.MouseDown(middle, MouseButton.Left);
            await HeadlessApp.FramesUntilAsync(() => border.Background is ISolidColorBrush brush && brush.Color == pressedLayer);
            var pressed = (border.Background, text.Foreground, Icon: icon.Foreground);
            window.MouseUp(middle, MouseButton.Left);
            window.MouseMove(Center(other, window));
            await HeadlessApp.FramesUntilAsync(() => border.Background is ISolidColorBrush { Color.A: 0 });
            var after = (border.Background, text.Foreground, Icon: icon.Foreground);

            var result = (AtRest: rest, Over: over, Pressed: pressed, PressedLayer: pressedLayer, After: after,
                Text: window.FindResource("Brush.Text"), Secondary: window.FindResource("Brush.TextSecondary"), Layer: layer);
            window.Close();
            return result;
        });

        Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(seen.AtRest.Background).Color);
        Assert.Same(seen.Text, seen.AtRest.Foreground);
        Assert.Same(seen.Secondary, seen.AtRest.Icon);
        Assert.Equal(seen.Layer, Assert.IsAssignableFrom<ISolidColorBrush>(seen.Over.Background).Color);
        Assert.Same(seen.Text, seen.Over.Foreground);
        Assert.Same(seen.Secondary, seen.Over.Icon);
        Assert.Equal(seen.PressedLayer, Assert.IsAssignableFrom<ISolidColorBrush>(seen.Pressed.Background).Color);
        Assert.Same(seen.Text, seen.Pressed.Foreground);
        Assert.Same(seen.Secondary, seen.Pressed.Icon);
        Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(seen.After.Background).Color.A);
    }

    /// <summary>
    /// The trailing text is the one part that keeps its colour, and a selected
    /// row under the pointer shows both states at once.
    /// </summary>
    [Fact]
    public async Task SelectedRow_TurnsItsWordsAndIconToTheAccent_AndKeepsThemUnderThePointer()
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var window = new Window { Width = 300, Height = 300 };
            var row = new ActionRow { Icon = IconKind.Copy, Text = "Parts", TrailingText = "12", IsSelected = true };
            window.Content = new ActionList { Items = { row } };
            window.Show();
            window.UpdateLayout();
            var border = Part<Border>(row, "PART_Row");
            var text = Part<TextBlock>(row, "PART_Text");
            var icon = Part<Icon>(row, "PART_Icon");
            var trailing = Part<TextBlock>(row, "PART_TrailingText");

            var layer = Layer(row, "Brush.Accent", "Opacity.HoverLayer");
            var words = window.FindResource("Brush.Text");
            var selected = (text.Foreground, Icon: icon.Foreground, Trailing: trailing.Foreground);
            window.MouseMove(Center(row, window));
            await HeadlessApp.FramesUntilAsync(() => border.Background is ISolidColorBrush brush && brush.Color == layer);
            var over = (border.Background, text.Foreground, Icon: icon.Foreground, Trailing: trailing.Foreground);
            row.IsSelected = false;
            await HeadlessApp.FramesUntilAsync(() => text.Foreground == words);
            var cleared = (text.Foreground, Icon: icon.Foreground);

            var result = (Selected: selected, Over: over, Cleared: cleared,
                Accent: window.FindResource("Brush.Accent"), Text: words,
                Secondary: window.FindResource("Brush.TextSecondary"), Layer: layer);
            window.Close();
            return result;
        });

        Assert.Same(seen.Accent, seen.Selected.Foreground);
        Assert.Same(seen.Accent, seen.Selected.Icon);
        Assert.Same(seen.Secondary, seen.Selected.Trailing);
        Assert.Equal(seen.Layer, Assert.IsAssignableFrom<ISolidColorBrush>(seen.Over.Background).Color);
        Assert.Same(seen.Accent, seen.Over.Foreground);
        Assert.Same(seen.Accent, seen.Over.Icon);
        Assert.Same(seen.Secondary, seen.Over.Trailing);
        Assert.Same(seen.Text, seen.Cleared.Foreground);
        Assert.Same(seen.Secondary, seen.Cleared.Icon);
    }

    [Fact]
    public async Task Click_RunsTheCommandWithItsParameter_AndARowThatIsOffDoesNot()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var clicked = new List<string>();
            var command = new RelayCommand<string>(value => clicked.Add(value!));
            var window = new Window { Width = 300, Height = 300 };
            var row = new ActionRow { Text = "Forum", Command = command, CommandParameter = "forum" };
            var off = new ActionRow { Text = "Wiki", Command = command, CommandParameter = "wiki", IsEnabled = false };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { new ActionList { Items = { row, off } } } };
            window.Show();
            window.UpdateLayout();

            // far to the right of the words, in the part that reaches past the list, because the whole row takes the click
            var point = row.TranslatePoint(new Point(row.Bounds.Width - 4, row.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Click(off, window);

            var result = clicked.ToArray();
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal(["forum"], seen);
    }

    [Fact]
    public async Task Row_HasAHandCursorAndItsWordsAsItsName_AndARowThatIsOffFadesUnderAnArrow()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var window = new Window { Width = 300, Height = 300 };
            var row = new ActionRow { Text = "Forum" };
            var named = new ActionRow { Text = "Forum" };
            AutomationProperties.SetName(named, "Forum of the mod");
            var off = new ActionRow { Text = "Wiki", IsEnabled = false };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { new ActionList { Items = { row, named, off } } } };
            window.Show();
            window.UpdateLayout();
            named.Text = "Thread";

            var result = (Cursor: row.Cursor?.ToString(), OffCursor: off.Cursor?.ToString(), OffOpacity: off.Opacity,
                Name: AutomationProperties.GetName(row), OwnName: AutomationProperties.GetName(named));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal("Hand", seen.Cursor);
        Assert.Equal("Arrow", seen.OffCursor);
        Assert.Equal(0.4, seen.OffOpacity);
        Assert.Equal("Forum", seen.Name);
        // a name given to the row stays when its words change
        Assert.Equal("Forum of the mod", seen.OwnName);
    }

    /// <summary>
    /// The keys work as they did on the hand-built lists: Tab stops on every
    /// row, Enter runs it, and the arrow keys move the focus nowhere.
    /// </summary>
    [Fact]
    public async Task Tab_StopsOnEveryRow_EnterRunsIt_AndTheArrowKeysMoveNothing()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var ran = new List<string>();
            var command = new RelayCommand<string>(value => ran.Add(value!));
            var window = new Window { Width = 300, Height = 300 };
            var template = new FuncDataTemplate<string>((_, _) =>
            {
                var row = new ActionRow { Command = command };
                row.Bind(ActionRow.TextProperty, new Binding());
                row.Bind(Button.CommandParameterProperty, new Binding());
                return row;
            });
            var nested = new ItemsControl { ItemsSource = new[] { "Forum", "Repository" }, ItemTemplate = template };
            var list = new ActionList { Items = { nested, new ActionRow { Text = "Copy link", Command = command, CommandParameter = "Copy link" } } };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { list, new Button { Content = "After the list" } } };
            window.Show();
            window.UpdateLayout();

            string Focused() => window.FocusManager?.GetFocusedElement() switch
            {
                ActionRow row => row.Text ?? "",
                Button button => button.Content as string ?? "",
                _ => "",
            };
            void Press(PhysicalKey key)
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }

            var stops = new List<string>();
            var afterArrows = new List<string>();
            for (var step = 0; step < 3; step++)
            {
                Press(PhysicalKey.Tab);
                stops.Add(Focused());
                Press(PhysicalKey.ArrowDown);
                Press(PhysicalKey.ArrowUp);
                afterArrows.Add(Focused());
            }

            Press(PhysicalKey.Enter);
            // the next Tab leaves the list
            Press(PhysicalKey.Tab);
            stops.Add(Focused());
            var result = (Stops: stops.ToArray(), Ran: ran.ToArray(), AfterArrows: afterArrows.ToArray());
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal(["Forum", "Repository", "Copy link", "After the list"], seen.Stops);
        Assert.Equal(["Copy link"], seen.Ran);
        // on the rows of the item template as on the row given by itself
        Assert.Equal(["Forum", "Repository", "Copy link"], seen.AfterArrows);
    }

    [Fact]
    public async Task List_ShowsTheHeadingAndTheDescription_OnlyWhenTheyAreSet()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var bare = new ActionList { Items = { new ActionRow { Text = "Icon source" } } };
            var full = new ActionList { Header = "Links", Description = "Shared on a host.", Items = { new ActionRow { Text = "Forum" } } };
            var window = new Window { Width = 300, Height = 300, Content = new StackPanel { Children = { bare, full } } };
            window.Show();
            window.UpdateLayout();

            (bool Header, bool Description) Shown(ActionList list) =>
                (Part<TextBlock>(list, "PART_Header").IsVisible, Part<TextBlock>(list, "PART_Description").IsVisible);

            var result = (Bare: Shown(bare), Full: Shown(full));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal((false, false), seen.Bare);
        Assert.Equal((true, true), seen.Full);
    }

    /// <summary>
    /// The three ways to give rows: one by one, from an item template, and in an
    /// items control placed among them. They all make one even stack.
    /// </summary>
    [Fact]
    public async Task Rows_LineUpWithTheHeading_AndStackEvenlyHoweverTheyAreGiven()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var window = new Window { Width = 300, Height = 400 };
            var template = RowPerString();
            var nested = new ItemsControl { ItemsSource = new[] { "Forum", "Repository" }, ItemTemplate = template };
            var mixed = new ActionList { Header = "Links", Items = { nested, new ActionRow { Icon = IconKind.Copy, Text = "Copy link" } } };
            var bound = new ActionList { Header = "Operating system", ItemsSource = new[] { "Linux", "Windows" }, ItemTemplate = template };
            window.Content = new StackPanel { Margin = new Thickness(20), Spacing = 20, Children = { mixed, bound } };
            window.Show();
            window.UpdateLayout();

            double[] Tops(ActionList list) => Rows(list).Select(row => Top(row, window)).ToArray();
            var header = Part<TextBlock>(mixed, "PART_Header");
            var rows = Rows(mixed);
            var result = (
                Header: Left(header, window),
                Texts: rows.Select(row => Left(Part<TextBlock>(row, "PART_Text"), window)).ToArray(),
                IconLeft: Left(Part<Icon>(rows[2], "PART_Icon"), window),
                HeaderBottom: Top(header, window) + header.Bounds.Height,
                FirstTextTop: Top(rows[0], window) + 3,
                Mixed: Tops(mixed),
                Bound: Tops(bound),
                Width: rows[0].Bounds.Width,
                ListWidth: mixed.Bounds.Width);
            window.Close();
            return Task.FromResult(result);
        });

        // the words of a row without an icon, and the icon of a row with one, start where the heading starts
        Assert.Equal(seen.Header, seen.Texts[0]);
        Assert.Equal(seen.Header, seen.Texts[1]);
        Assert.Equal(seen.Header, seen.IconLeft, 0.01);
        Assert.Equal(seen.Header + 16 + 8, seen.Texts[2]);
        // the rows start 10px under the heading, as the hand-built lists did
        Assert.Equal(seen.HeaderBottom + 10, seen.FirstTextTop);
        // every row is 22px from the next: 16px of content and 3px of padding above and below
        Assert.Equal([22, 22], seen.Mixed.Zip(seen.Mixed.Skip(1), (first, second) => second - first));
        Assert.Equal([22], seen.Bound.Zip(seen.Bound.Skip(1), (first, second) => second - first));
        // the highlight reaches 8px past the list on both sides
        Assert.Equal(seen.ListWidth + 16, seen.Width);
    }

    [Fact]
    public async Task ListThatWraps_LaysItsRowsSideBySide_AndGoesOnToTheNextLine()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var window = new Window { Width = 400, Height = 300 };
            var list = new ActionList { Header = "Tags", Wraps = true, Width = 200, ItemsSource = new[] { "Parts", "Audio", "Celestial bodies", "Gameplay", "User interface", "Visual" }, ItemTemplate = RowPerString() };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { list } };
            window.Show();
            window.UpdateLayout();

            var rows = Rows(list);
            var header = Part<TextBlock>(list, "PART_Header");
            var result = (
                Header: Left(header, window),
                FirstText: Left(Part<TextBlock>(rows[0], "PART_Text"), window),
                Tops: rows.Select(row => Top(row, window)).ToArray(),
                // from the end of the first row's words to the start of the second's
                Gap: Left(Part<TextBlock>(rows[1], "PART_Text"), window) - Left(Part<TextBlock>(rows[0], "PART_Text"), window) - Part<TextBlock>(rows[0], "PART_Text").Bounds.Width,
                Rights: rows.Select(row => Left(row, window) + row.Bounds.Width).ToArray(),
                ListRight: Left(list, window) + list.Bounds.Width);
            window.Close();
            return Task.FromResult(result);
        });

        // the first words of the list start at the edge of the heading
        Assert.Equal(seen.Header, seen.FirstText);
        // the first two rows share a line, and the list goes on below it, 22px a line as in a list that does not wrap
        Assert.Equal(seen.Tops[0], seen.Tops[1]);
        Assert.True(seen.Tops[^1] > seen.Tops[0]);
        Assert.All(seen.Tops.Zip(seen.Tops.Skip(1), (first, second) => second - first), step => Assert.Contains(step, new[] { 0d, 22d }));
        // the padding of two rows keeps their words 16px apart
        Assert.Equal(16, seen.Gap, 0.5);
        // no row ends past the 8px the rows reach beyond the list
        Assert.All(seen.Rights, right => Assert.True(right <= seen.ListRight + 8));
    }

    /// <summary>
    /// The lists of the app keep what is selected in their view models, so a
    /// click must leave the rows as they are.
    /// </summary>
    [Fact]
    public async Task Click_LeavesWhatIsSelectedToWhoeverMadeTheRows()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var window = new Window { Width = 300, Height = 300 };
            var on = new ActionRow { Text = "Parts", IsSelected = true };
            var off = new ActionRow { Text = "Science" };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { new ActionList { Items = { on, off } } } };
            window.Show();
            Click(on, window);
            Click(off, window);

            var result = (On: on.IsSelected, Off: off.IsSelected);
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal((true, false), seen);
    }

    [Fact]
    public async Task LinkRow_IsALinkToAScreenReader_AndOtherRowsAreNot()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var window = new Window { Width = 300, Height = 300 };
            var link = new ActionRow { Text = "Forum", IsLink = true };
            var row = new ActionRow { Text = "Copy link" };
            window.Content = new StackPanel { Margin = new Thickness(20), Children = { new ActionList { Items = { link, row } } } };
            window.Show();
            window.UpdateLayout();

            var result = (Link: ControlAutomationPeer.CreatePeerForElement(link).GetAutomationControlType(),
                Row: ControlAutomationPeer.CreatePeerForElement(row).GetAutomationControlType());
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal(AutomationControlType.Hyperlink, seen.Link);
        Assert.Equal(AutomationControlType.Button, seen.Row);
    }

    /// <summary>
    /// A row whose command opens a web page says so with IsLink, and no row
    /// sets the type for a screen reader by hand. A new command that opens a
    /// web page joins <see cref="WebPageCommands"/>.
    /// </summary>
    [Fact]
    public void EveryRowThatOpensAWebPage_IsALink_AndNoOtherRowIs()
    {
        var app = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var rows = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !System.IO.Path.GetRelativePath(app, path).Split(System.IO.Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName == "ActionRow")
                .Select(row => (Where: $"{System.IO.Path.GetFileName(path)} line {((IXmlLineInfo)row).LineNumber}", Row: row)))
            .ToList();

        Assert.Contains(rows, row => OpensAWebPage(row.Row));
        Assert.All(rows, row =>
        {
            Assert.True(OpensAWebPage(row.Row) == ((string?)row.Row.Attribute("IsLink") == "True"), row.Where);
            Assert.Null(row.Row.Attribute("AutomationProperties.ControlTypeOverride"));
        });
    }

    /// <summary>The commands of the rows that open a page in the browser.</summary>
    private static readonly string[] WebPageCommands =
        ["OpenLinkCommand", "OpenPackLinkCommand", "OpenContentManagePageCommand", "OpenSourceCommand", "OpenAboutLinkCommand"];

    private static bool OpensAWebPage(XElement row)
    {
        // the last name of the path in "{Binding path, ...}"
        var path = ((string?)row.Attribute("Command") ?? "").TrimStart('{').TrimEnd('}').Split(',')[0].Replace("Binding", "").Trim();
        return WebPageCommands.Contains(path.Split('.', ')').Last());
    }
}
