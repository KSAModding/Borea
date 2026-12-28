using System.Xml;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Shape = Avalonia.Controls.Shapes.Shape;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Borea.App.Tests.Views;

/// <summary>
/// A text field, a select and the select button share one look: a corner of 8 and the page color inside,
/// 38 high, or 32 when compact.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class FieldStyleTests
{
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ASelectAndTheSelectButton_LookLikeATextField_AtRestAndUnderThePointer(string theme)
    {
        var seen = await InThemeAsync(theme, async window =>
        {
            var fields = Fields();
            window.Content = Column(fields);
            await HeadlessApp.FramesAsync(2);
            var atRest = fields.Select(Look).ToArray();
            var over = new List<(CornerRadius Corner, Color Fill)>();
            foreach (var field in fields.Skip(1))
            {
                window.MouseMove(Center(field, window));
                await HeadlessApp.FramesAsync(20);
                over.Add(Look(field));
            }

            window.MouseMove(new Point(1, 1));
            return (Window: ColorOf(window, "Color.Window"), AtRest: atRest, Over: over);
        });

        Assert.All(seen.AtRest.Concat(seen.Over), look =>
        {
            Assert.Equal(new CornerRadius(8), look.Corner);
            Assert.Equal(seen.Window, look.Fill);
        });
    }

    /// <summary>
    /// A field shows no line at rest, a grey line under the pointer, and the line of the accent in focus:
    /// a text field while it has the focus, a select while it is open, while the keyboard is on it and
    /// while words are typed into it, and the select button while its flyout is open or the keyboard is on it.
    /// </summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task AField_ShowsNoLineAtRest_AGreyLineUnderThePointer_AndTheAccentsLineInFocus(string theme)
    {
        var seen = await InThemeAsync(theme, async window =>
        {
            var fields = Fields();
            var editable = new ComboBox { ItemsSource = new[] { "0.7.7" }, IsEditable = true, Width = 200 };
            ((Button)fields[2]).Flyout = new Flyout { Content = new TextBlock { Text = "MIT" } };
            window.Content = Column([.. fields, editable, new Button { Classes = { "secondary" }, Content = "Away" }]);
            await HeadlessApp.FramesAsync(2);
            var atRest = fields.Append(editable).Select(Line).ToArray();

            var over = new List<Color>();
            foreach (var field in fields)
            {
                window.MouseMove(Center(field, window));
                await HeadlessApp.FramesAsync(20);
                over.Add(Line(field).Color);
            }

            window.MouseMove(new Point(1, 1));
            await HeadlessApp.FramesAsync(20);
            var focused = new List<(Color, double)>();
            fields[0].Focus();
            await HeadlessApp.FramesAsync(2);
            focused.Add(Line(fields[0]));
            var select = (ComboBox)fields[1];
            select.IsDropDownOpen = true;
            await HeadlessApp.FramesAsync(2);
            focused.Add(Line(select));
            select.IsDropDownOpen = false;
            select.Focus(NavigationMethod.Tab);
            await HeadlessApp.FramesAsync(2);
            focused.Add(Line(select));
            editable.GetVisualDescendants().OfType<TextBox>().Single().Focus();
            await HeadlessApp.FramesAsync(2);
            focused.Add(Line(editable));
            ((Button)fields[2]).Flyout!.ShowAt(fields[2]);
            // the line of the select button fades in, like its line under the pointer
            await HeadlessApp.FramesAsync(20);
            focused.Add(Line(fields[2]));
            ((Button)fields[2]).Flyout!.Hide();
            fields[2].Focus(NavigationMethod.Tab);
            await HeadlessApp.FramesAsync(20);
            focused.Add(Line(fields[2]));
            return (Window: ColorOf(window, "Color.Window"), Grey: ColorOf(window, "Color.BorderStrong"), Accent: ColorOf(window, "SystemAccentColor"),
                AtRest: atRest, Over: over, Focused: focused);
        });

        Assert.All(seen.AtRest, line => Assert.Equal(seen.Window, line.Color));
        Assert.All(seen.Over, line => Assert.Equal(seen.Grey, line));
        Assert.All(seen.Focused, line => Assert.Equal((seen.Accent, 2d), line));
    }

    /// <summary>
    /// A field, a select, the select button and the track of a switch share one fill, the page color. On the
    /// page color itself they take the color of the header strip, at rest, under the pointer and in focus, and
    /// show no line at rest there either.
    /// </summary>
    [Theory]
    [InlineData("Dark", false)]
    [InlineData("Dark", true)]
    [InlineData("Light", false)]
    [InlineData("Light", true)]
    public async Task AField_TakesThePageColor_OrTheHeaderStripColorOnThePage_InEveryState(string theme, bool onPage)
    {
        var seen = await InThemeAsync(theme, async window =>
        {
            var fields = Fields().Append(new ToggleSwitch { Classes = { "switch" } }).ToArray();
            if (onPage)
                foreach (var field in fields)
                    field.Classes.Add("on-page");
            window.Content = Column(fields);
            await HeadlessApp.FramesAsync(2);
            var atRest = fields.Select(field => (Fill(field), Line(field).Color)).ToList();
            var over = new List<Color>();
            foreach (var field in fields)
            {
                window.MouseMove(Center(field, window));
                await HeadlessApp.FramesAsync(20);
                over.Add(Fill(field));
            }

            window.MouseMove(new Point(1, 1));
            fields[0].Focus();
            ((ComboBox)fields[1]).IsDropDownOpen = true;
            await HeadlessApp.FramesAsync(20);
            var focused = new[] { Fill(fields[0]), Fill(fields[1]) };
            ((ComboBox)fields[1]).IsDropDownOpen = false;
            return (Expected: ColorOf(window, onPage ? "Color.SurfaceHeader" : "Color.Window"), AtRest: atRest, Over: over, Focused: focused);
        });

        Assert.All(seen.AtRest, look => Assert.Equal((seen.Expected, seen.Expected), look));
        Assert.All(seen.Over, fill => Assert.Equal(seen.Expected, fill));
        Assert.All(seen.Focused, fill => Assert.Equal(seen.Expected, fill));
    }

    /// <summary>
    /// On a screen in the old look, a field that sits on the page color itself, with nothing painted between it
    /// and the page or inside a box in the page color, carries on-page; no other field does. A field in a view that a page hosts, such as a
    /// tab of Settings, takes the background of its host and is left out. The test reads backgrounds from the
    /// views and from the classes that paint one (card, modal, side panel, mark); a container painted by another
    /// class would read as the page color, and the count of 15 would show it.
    /// </summary>
    [Fact]
    public void EveryFieldOnThePageColor_IsOnPage_AndNoOtherIs()
    {
        string[] painted = ["card", "modal", "side-panel", "mark"];
        static bool InTheOldLook(XElement field) => field.Document!.Descendants().Any(element => ((string?)element.Attribute("Source"))?.EndsWith("LegacyStyles.axaml", StringComparison.Ordinal) == true);
        static string? BackgroundOf(XElement element) => (string?)element.Attribute("Background") is { } background && !background.Contains("Transparent") ? background : null;

        var fields = FieldsInTheViews(withSwitches: true).Where(found => InTheOldLook(found.Field)).Select(found =>
        {
            var nearest = found.Field.Ancestors()
                .Select(ancestor => BackgroundOf(ancestor) ?? (ClassesOf(ancestor).Any(painted.Contains) ? "surface" : null))
                .FirstOrDefault(background => background is not null);
            var onThePage = nearest?.Contains("Brush.Window") ?? found.InAPage;
            return (found.Where, OnThePage: onThePage, OnPage: ClassesOf(found.Field).Contains("on-page"));
        }).ToList();

        // the Listing page has 12 in its page-colored boxes; the Steward page 2 switches, the instance page a select
        Assert.Equal(15, fields.Count(field => field.OnThePage));
        Assert.All(fields, field => Assert.True(field.OnThePage == field.OnPage, field.Where));
    }

    /// <summary>
    /// A form control that is off keeps its own look at 40%, and not the grey box and the faded parts of the
    /// Fluent theme: every color it draws is the color it draws when on.
    /// </summary>
    [Theory]
    [MemberData(nameof(ControlsThatCanBeOff))]
    public async Task AFormControlThatIsOff_KeepsItsOwnLookAt40Percent(string kind, bool onPage, string theme)
    {
        var seen = await InThemeAsync(theme, async window =>
        {
            var on = Make(kind, onPage);
            var off = Make(kind, onPage);
            off.IsEnabled = false;
            window.Content = Column([on, off]);
            await HeadlessApp.FramesAsync(2);
            // the select button fades the part that draws it, like the buttons; the others fade as a whole
            var opacity = off.Classes.Contains("select") ? Box(off).Opacity : off.Opacity;
            return (Opacity: opacity, On: Colours(on), Off: Colours(off));
        });

        Assert.Equal(0.4, seen.Opacity);
        Assert.Equal(seen.On, seen.Off);
    }

    public static TheoryData<string, bool, string> ControlsThatCanBeOff
    {
        get
        {
            var rows = new TheoryData<string, bool, string>();
            foreach (var theme in new[] { "Dark", "Light" })
            {
                foreach (var kind in new[] { "field", "field placeholder", "select", "select placeholder", "select editable", "select button", "switch", "switch checked", "checkbox", "checkbox checked", "radio", "radio checked" })
                    rows.Add(kind, false, theme);
                foreach (var kind in new[] { "field", "select", "select button", "switch" })
                    rows.Add(kind, true, theme);
            }

            return rows;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFieldWithAnError_ShowsARedLine_AlsoInFocusAndWhenReadOnly(bool readOnly)
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var field = new TextBox { Classes = { "field", "invalid" }, Text = "Orbital", IsReadOnly = readOnly, Width = 200 };
            var window = new OldScreenWindow { Width = 400, Height = 200, Content = Column([field]) };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(2);
                var atRest = Line(field).Color;
                field.Focus();
                await HeadlessApp.FramesAsync(2);
                return (Danger: ColorOf(window, "Color.Danger"), AtRest: atRest, Focused: Line(field).Color);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((seen.Danger, seen.Danger), (seen.AtRest, seen.Focused));
    }

    /// <summary>
    /// A read-only field keeps its box, shows its words in the secondary grey and in italic, and shows no line under
    /// the pointer or in focus. Its words can still be selected.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AReadOnlyField_KeepsItsBox_ShowsGreyItalicWords_AndNoLine_AndCanBeSelected(bool onPage)
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var field = new TextBox { Classes = { "field" }, Text = "orbital-tools", IsReadOnly = true, Width = 200 };
            if (onPage)
                field.Classes.Add("on-page");
            var window = new OldScreenWindow { Width = 400, Height = 200, Content = Column([field]) };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(2);
                window.MouseMove(Center(field, window));
                await HeadlessApp.FramesAsync(20);
                var over = Line(field);
                field.Focus();
                field.SelectAll();
                await HeadlessApp.FramesAsync(2);
                return (Fill: ColorOf(window, onPage ? "Color.SurfaceHeader" : "Color.Window"), Secondary: ColorOf(window, "Color.TextSecondary"),
                    Box: Fill(field), Words: Colour(field.Foreground), field.FontStyle, Over: over, Focused: Line(field), field.SelectedText);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(seen.Fill, seen.Box);
        Assert.Equal(seen.Secondary, seen.Words);
        Assert.Equal(FontStyle.Italic, seen.FontStyle);
        Assert.Equal((seen.Fill, 1d), seen.Over);
        Assert.Equal((seen.Fill, 1d), seen.Focused);
        Assert.Equal("orbital-tools", seen.SelectedText);
    }

    private static Control Make(string kind, bool onPage)
    {
        var words = kind.Split(' ');
        Control control = words[0] switch
        {
            "field" => new TextBox { Classes = { "field" }, Text = words.Contains("placeholder") ? null : "Orbital", PlaceholderText = "Name", Width = 200 },
            "select" when words.Contains("button") => new Button { Classes = { "select" }, Content = "Any", Width = 200 },
            "select" when words.Contains("editable") => new ComboBox { ItemsSource = new[] { "0.7.7" }, IsEditable = true, Text = "0.7", Width = 200 },
            "select" => new ComboBox { ItemsSource = new[] { "English" }, SelectedIndex = words.Contains("placeholder") ? -1 : 0, PlaceholderText = "Choose", Width = 200 },
            "switch" => new ToggleSwitch { Classes = { "switch" }, IsChecked = words.Contains("checked") },
            "checkbox" => new CheckBox { Content = "Keep", IsChecked = words.Contains("checked") },
            "radio" => new RadioButton { Content = "All", GroupName = Guid.NewGuid().ToString(), IsChecked = words.Contains("checked") },
            _ => throw new ArgumentException(kind),
        };
        if (onPage)
            control.Classes.Add("on-page");
        return control;
    }

    /// <summary>Every color the parts of a control draw, in the order of its visual tree.</summary>
    private static string[] Colours(Control control) => control.GetVisualDescendants().Select(visual =>
    {
        IBrush?[] brushes = visual switch
        {
            Border border => [border.Background, border.BorderBrush],
            ContentPresenter presenter => [presenter.Background, presenter.BorderBrush, presenter.Foreground],
            TemplatedControl templated => [templated.Background, templated.BorderBrush, templated.Foreground],
            TextBlock text => [text.Foreground],
            Shape shape => [shape.Fill, shape.Stroke],
            _ => [],
        };
        var name = visual is StyledElement { Name: { Length: > 0 } named } ? named : visual.GetType().Name;
        return $"{name} " + string.Join(' ', brushes.Select(brush => brush is ISolidColorBrush solid ? $"{solid.Color}@{solid.Opacity:0.##}" : brush?.GetType().Name ?? "-"));
    }).ToArray();

    /// <summary>
    /// A field is 38 high, like a large button, and 32 when compact, like a regular button. A side panel
    /// makes its fields compact, and words on several lines still make a field grow.
    /// </summary>
    [Fact]
    public async Task AField_Is38High_Or32WhenCompactOrInASidePanel()
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var regular = Fields();
            var compact = Fields();
            foreach (var field in compact)
                field.Classes.Add("compact");
            var inPanel = Fields();
            var panel = new Border { Classes = { "side-panel" }, Child = Column(inPanel) };
            var lines = new TextBox { Classes = { "field" }, Text = "One\nTwo\nThree", AcceptsReturn = true, Width = 200 };
            var window = new OldScreenWindow { Width = 800, Height = 600, Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { Column([.. regular, lines]), Column(compact), panel } } };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(2);
                double[] Heights(Control[] fields) => fields.Select(field => field.Bounds.Height).ToArray();
                return (Regular: Heights(regular), Compact: Heights(compact), InPanel: Heights(inPanel), Lines: lines.Bounds.Height);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.All(seen.Regular, height => Assert.Equal(38, height));
        Assert.All(seen.Compact, height => Assert.Equal(32, height));
        Assert.All(seen.InPanel, height => Assert.Equal(32, height));
        Assert.True(seen.Lines > 38, $"three lines are {seen.Lines} high");
    }

    /// <summary>A field takes its height and its padding from its size. No view types them on the field.</summary>
    [Fact]
    public void NoField_SetsItsOwnHeightOrPadding()
    {
        string[] own = ["Height", "MinHeight", "MaxHeight", "Padding"];
        var fields = FieldsInTheViews()
            // a field for several lines sets how many it shows at first
            .Where(found => (string?)found.Field.Attribute("AcceptsReturn") != "True")
            .ToList();

        Assert.NotEmpty(fields);
        Assert.All(fields, found => Assert.False(found.Field.Attributes().Any(attribute => own.Contains(attribute.Name.LocalName)), found.Where));
    }

    /// <summary>
    /// A field on a line with a regular button is compact, or small on a screen of Borea.UI, so the line
    /// has one height. The line is the parent of the field, and a row of a grid is a line of its own; a
    /// field stacked over its buttons keeps the default size.
    /// </summary>
    [Fact]
    public void EveryFieldOnTheLineOfARegularButton_IsCompact()
    {
        static bool IsStacked(XElement panel) => panel.Name.LocalName == "StackPanel" && (string?)panel.Attribute("Orientation") != "Horizontal";
        static string RowOf(XElement element) => (string?)element.Attribute("Grid.Row") ?? "0";
        static IEnumerable<XElement> ButtonsOn(XElement line) => line.Elements().SelectMany(element =>
            element.Name.LocalName == "Button" ? [element] : IsStacked(element) || element.Name.LocalName.Contains('.') ? [] : ButtonsOn(element));
        static bool IsRegular(XElement button) =>
            ClassesOf(button).Any(name => name is "primary" or "secondary" or "danger") && !ClassesOf(button).Contains("large");

        var onALine = FieldsInTheViews()
            .Where(found => found.Field.Parent is { } line && !IsStacked(line)
                && line.Elements().Any(sibling => sibling != found.Field && RowOf(sibling) == RowOf(found.Field)
                    && (sibling.Name.LocalName == "Button" ? IsRegular(sibling) : ButtonsOn(sibling).Any(IsRegular))))
            .ToList();

        // Settings, Game: the game folder and the two selects of another loader; the Listing page: the source,
        // the search of listed mods and of members; the search for a dependency
        Assert.Equal(7, onALine.Count);
        Assert.All(onALine, found => Assert.True(ClassesOf(found.Field).Any(name => name is "compact" or "small"), found.Where));
    }

    /// <summary>The fields, selects, select buttons and switches of every view, and whether the view is a page.</summary>
    private static IEnumerable<(string Where, XElement Field, bool InAPage)> FieldsInTheViews(bool withSwitches = false)
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        return Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "Gallery"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName is "TextBox" or "ComboBox" or "SearchBox"
                    || (element.Name.LocalName == "Button" && ClassesOf(element).Contains("select"))
                    || (withSwitches && element.Name.LocalName == "ToggleSwitch"))
                .Select(field => (
                    Where: $"{Path.GetFileName(path)} line {((IXmlLineInfo)field).LineNumber}",
                    Field: field,
                    InAPage: Path.GetFileName(Path.GetDirectoryName(path)) == "Pages")));
    }

    private static string[] ClassesOf(XElement element)
        => ((string?)element.Attribute("Classes") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static Control[] Fields() =>
    [
        new TextBox { Classes = { "field" }, Text = "Orbital", Width = 200 },
        new ComboBox { ItemsSource = new[] { "English" }, SelectedIndex = 0, Width = 200 },
        new Button { Classes = { "select" }, Content = "Any", Width = 200 },
    ];

    private static StackPanel Column(IEnumerable<Control> controls)
    {
        var column = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        column.Children.AddRange(controls);
        return column;
    }

    /// <summary>The part of the template that draws the box of the field, or the track of a switch.</summary>
    private static Visual Box(Control field) => field switch
    {
        ToggleSwitch => field.GetVisualDescendants().OfType<Border>().First(border => border.Name == "OuterBorder"),
        TextBox => field.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_BorderElement"),
        ComboBox => field.GetVisualDescendants().OfType<Border>().First(border => border.Name == "Background"),
        Button => field.GetVisualDescendants().OfType<ContentPresenter>().First(),
        _ => throw new ArgumentException($"{field.GetType().Name} is not a field"),
    };

    private static (CornerRadius Corner, Color Fill) Look(Control field) => Box(field) switch
    {
        Border border => (border.CornerRadius, Colour(border.Background)),
        ContentPresenter presenter => (presenter.CornerRadius, Colour(presenter.Background)),
        _ => default,
    };

    private static Color Fill(Control field) => Look(field).Fill;

    /// <summary>The line around a field as drawn: Fluent draws the focus line of a select on a part of its own, over the box.</summary>
    private static (Color Color, double Width) Line(Control field)
    {
        if (field is ComboBox && field.GetVisualDescendants().OfType<Border>().FirstOrDefault(border => border.Name == "HighlightBackground") is { IsVisible: true } focus)
            return (Colour(focus.BorderBrush), focus.BorderThickness.Top);
        return Box(field) switch
        {
            Border border => (Colour(border.BorderBrush), border.BorderThickness.Top),
            ContentPresenter presenter => (Colour(presenter.BorderBrush), presenter.BorderThickness.Top),
            _ => default,
        };
    }

    private static Color Colour(IBrush? brush) => brush is ISolidColorBrush solid ? solid.Color : default;

    private static Point Center(Visual target, Window window) =>
        target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;

    private static Color ColorOf(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out var value), $"{key} is not a resource");
        return value switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => throw new InvalidOperationException($"{key} is a {value?.GetType().Name}, not a colour"),
        };
    }

    private static async Task<T> InThemeAsync<T>(string theme, Func<Window, Task<T>> read)
    {
        return await HeadlessApp.RunAsync(async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var window = new OldScreenWindow { Width = 400, Height = 400 };
            window.Show();
            try
            {
                return await read(window);
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });
    }
}
