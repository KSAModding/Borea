using System.Xml;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;

namespace Borea.App.Tests.Views;

[Collection(HeadlessCollection.Name)]
public sealed class ButtonStyleTests
{
    private static readonly string[] ButtonClasses =
        ["nav", "secondary", "primary", "danger", "add", "tab", "chip-button", "plain", "tertiary", "dropdown", "icon", "section", "splitButton", "info"];

    [Fact]
    public async Task EveryButtonAndSwitch_ShowsTheHand_AndTheArrowWhileOff()
    {
        var cursors = await HeadlessApp.RunAsync(() =>
        {
            var controls = ButtonClasses.Select(name => (Control)new Button { Classes = { name }, Content = name }).ToList();
            controls.Add(new ToggleSwitch { Classes = { "switch" } });
            controls.Add(new ComboBox());
            controls.Add(new Button { Classes = { "plain" }, Content = "off", IsEnabled = false });
            controls.Add(new ToggleSwitch { Classes = { "switch" }, IsEnabled = false });
            var panel = new StackPanel();
            panel.Children.AddRange(controls);
            var window = new Window { Width = 400, Height = 1200, Content = panel };
            window.Show();
            var result = controls.Select(control => control.Cursor?.ToString()).ToArray();
            window.Close();
            return Task.FromResult(result);
        });

        Assert.All(cursors[..^2], cursor => Assert.Equal("Hand", cursor));
        Assert.All(cursors[^2..], cursor => Assert.Equal("Arrow", cursor));
    }

    /// <summary>
    /// The rule for a button that is off: its own look at 40%, and not the grey
    /// box and the faded text of the Fluent theme, in both themes. A plain button
    /// is left out, because it only wraps content that carries its own look.
    /// </summary>
    [Theory]
    [MemberData(nameof(ButtonsThatCanBeOff))]
    public async Task ButtonThatIsOff_KeepsItsOwnLookAt40Percent(string classes, bool light)
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
            Button Make(bool enabled)
            {
                var button = new Button { Content = "Save", IsEnabled = enabled };
                button.Classes.AddRange(classes.Split(' '));
                return button;
            }

            var on = Make(true);
            var off = Make(false);
            var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { on, off } } };
            window.Show();
            try
            {
                window.UpdateLayout();
                ContentPresenter Presenter(Button button) => button.GetVisualDescendants().OfType<ContentPresenter>().First();
                return Task.FromResult((
                    Opacity: Presenter(off).Opacity,
                    On: (Colour(Presenter(on).Background), Colour(Presenter(on).BorderBrush), Colour(Presenter(on).Foreground)),
                    Off: (Colour(Presenter(off).Background), Colour(Presenter(off).BorderBrush), Colour(Presenter(off).Foreground))));
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });

        Assert.Equal(0.4, seen.Opacity);
        Assert.Equal(seen.On, seen.Off);
    }

    public static TheoryData<string, bool> ButtonsThatCanBeOff
    {
        get
        {
            string[] kinds =
            [
                "secondary", "secondary large", "primary", "danger", "danger large", "primary large", "add", "add installed", "nav", "tab", "tab active", "to-top",
                "chip-button", "chip-button chip-action", "section", "section active", "tertiary", "dropdown", "icon", "info", "splitButton",
            ];
            var rows = new TheoryData<string, bool>();
            foreach (var kind in kinds)
            {
                rows.Add(kind, false);
                rows.Add(kind, true);
            }

            return rows;
        }
    }

    /// <summary>
    /// Buttons with words have two heights, 32 and 38. An icon beside the words
    /// does not change the height, a button left with only its icon keeps it,
    /// and words on two lines make the button grow.
    /// </summary>
    [Fact]
    public async Task ButtonWithWords_Is32High_Or38WhenLarge()
    {
        var heights = await HeadlessApp.RunAsync(() =>
        {
            Button Make(string classes, object content)
            {
                var button = new Button { Content = content, HorizontalAlignment = HorizontalAlignment.Left };
                button.Classes.AddRange(classes.Split(' '));
                return button;
            }

            var window = new Window { Width = 400, Height = 400 };
            var icon = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Avalonia.Controls.Shapes.Path { Classes = { "icon", "size-16" } }, new TextBlock { Text = "Open" } } };
            Button[] buttons =
            [
                Make("secondary", "Cancel"), Make("primary", "Install"), Make("danger", "Delete"), Make("secondary", icon),
                Make("secondary", new Avalonia.Controls.Shapes.Path { Classes = { "icon", "size-16" } }),
                Make("secondary large", "Cancel"), Make("danger large", "Delete"), Make("secondary", new TextBlock { Text = "First line\nSecond line" }),
            ];
            var panel = new StackPanel();
            panel.Children.AddRange(buttons);
            window.Content = panel;
            window.Show();
            window.UpdateLayout();
            var result = buttons.Select(button => button.Bounds.Height).ToArray();
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal([32, 32, 32, 32, 32, 38, 38], heights[..7]);
        Assert.True(heights[7] > 38);
    }

    /// <summary>
    /// A lone icon in the invisible button has no look of its own: grey at
    /// rest and accent under the pointer, with no circle behind it.
    /// </summary>
    [Fact]
    public async Task PlainIcon_IsGreyAtRest_AndTurnsToTheAccentUnderThePointer_WithNothingBehindIt()
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var icon = new Avalonia.Controls.Shapes.Path { Classes = { "icon" } };
            var back = new Button { Classes = { "plain" }, Content = icon, HorizontalAlignment = HorizontalAlignment.Left };
            var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Margin = new Thickness(40), Children = { back } } };
            window.Show();
            window.UpdateLayout();
            var presenter = back.GetVisualDescendants().OfType<ContentPresenter>().First();

            var rest = icon.Stroke;
            window.MouseMove(Center(back, window));
            await HeadlessApp.FramesAsync();
            var result = (AtRest: rest, Over: icon.Stroke, Behind: Colour(presenter.Background), Size: back.Bounds.Size,
                Accent: window.FindResource("Brush.Accent"), Secondary: window.FindResource("Brush.TextSecondary"));
            window.Close();
            return result;
        });

        Assert.Same(seen.Secondary, seen.AtRest);
        Assert.Same(seen.Accent, seen.Over);
        Assert.Equal(Colors.Transparent, seen.Behind);
        // the 24px box of the icon, which the breadcrumb row is built around
        Assert.Equal(new Size(24, 24), seen.Size);
    }

    [Fact]
    public async Task PlainTitle_TurnsToTheAccentUnderThePointer_AndARowKeepsTheHoverOfItsCard()
    {
        var hover = await HeadlessApp.RunAsync(async () =>
        {
            var title = new TextBlock { Classes = { "label-lg" }, Text = "Library" };
            var plain = new Button { Classes = { "plain" }, Content = title };
            var rowTitle = new TextBlock { Text = "Alpha" };
            var card = new Border { Classes = { "card" }, Width = 200, Height = 40, Child = rowTitle };
            var row = new Button { Classes = { "plain", "card-button" }, Content = card };
            var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { plain, row } } };
            window.Show();
            window.UpdateLayout();

            window.MouseMove(Center(plain, window));
            await HeadlessApp.FramesAsync();
            var titleOver = title.Foreground;
            window.MouseMove(Center(row, window));
            await HeadlessApp.FramesAsync();
            var result = (TitleOver: titleOver, TitleAfter: title.Foreground, RowTitleOver: rowTitle.Foreground, CardOver: card.Background,
                Accent: window.FindResource("Brush.Accent"), Raised: window.FindResource("Brush.SurfaceRaised"));
            window.Close();
            return (result);
        });

        Assert.Same(hover.Accent, hover.TitleOver);
        Assert.NotSame(hover.Accent, hover.TitleAfter);
        Assert.NotSame(hover.Accent, hover.RowTitleOver);
        Assert.Same(hover.Raised, hover.CardOver);
    }

    [Fact]
    public async Task AHover_FadesIntoItsColour_AndNotSwitchesToItAtOnce()
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var title = new TextBlock { Classes = { "label-lg" }, Text = "Library" };
            var plain = new Button { Classes = { "plain" }, Content = title, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var window = new Window { Width = 400, Height = 300, Content = plain };
            window.Show();
            window.UpdateLayout();

            window.MouseMove(new Point(390, 290));
            var accent = Colour(window.FindResource("Brush.Accent"));
            await HeadlessApp.FramesUntilAsync(() => Colour(title.Foreground) != accent);
            var before = Colour(title.Foreground);

            window.MouseMove(Center(plain, window));
            var onArrival = Colour(title.Foreground);
            await HeadlessApp.FramesUntilAsync(() => Colour(title.Foreground) == accent);
            var settled = Colour(title.Foreground);
            window.Close();
            // the frames of the fade run on real time, so a slow runner can pass the middle between two of them; the blend itself shows it
            var halfWay = Colour(BrushFade.Blend(0.5, new SolidColorBrush(before), new SolidColorBrush(accent)));
            return (before, onArrival, halfWay, settled, accent);
        });

        Assert.NotEqual(seen.accent, seen.before);
        Assert.NotEqual(seen.accent, seen.onArrival);
        Assert.NotEqual(seen.before, seen.halfWay);
        Assert.NotEqual(seen.accent, seen.halfWay);
        Assert.Equal(seen.accent, seen.settled);
    }
    [Fact]
    public async Task AFadeInFromNothing_KeepsTheColourItIsFadingTo_AndOnlyCountsTheTransparencyUp()
    {
        var seen = await HeadlessApp.RunAsync(async () =>
        {
            var button = new Button { Classes = { "icon" }, Content = "Library", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var window = new Window { Width = 400, Height = 300, Content = button };
            window.Show();
            window.UpdateLayout();
            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>().Single();
            var raised = Colour(window.FindResource("Brush.SurfaceRaised"));

            window.MouseMove(new Point(390, 290));
            await HeadlessApp.FramesAsync();
            window.MouseMove(button.TranslatePoint(new Point(5, 5), window)!.Value);
            var steps = new List<Color>();
            for (var frame = 0; frame < 12; frame++)
            {
                await HeadlessApp.FramesAsync(1);
                steps.Add(Colour(presenter.Background));
            }

            window.Close();
            return (Steps: steps, Raised: raised);
        });

        Assert.All(seen.Steps, colour =>
            Assert.True(Near(colour.R, seen.Raised.R) && Near(colour.G, seen.Raised.G) && Near(colour.B, seen.Raised.B),
                $"The fade passed through {colour} instead of fading {seen.Raised} in from nothing."));
        Assert.Equal(seen.Steps.Select(step => step.A).Order(), seen.Steps.Select(step => step.A));
        Assert.Equal(byte.MaxValue, seen.Steps[^1].A);
    }

    private static Color Colour(object? brush) => brush is ISolidColorBrush solid ? solid.Color : default;
    private static bool Near(byte mixed, byte target) => Math.Abs(mixed - target) <= 1;

    [Fact]
    public async Task Switch_TakesTheSizeOfItsTrackOnly_AndMovesItsKnobWhenOn()
    {
        var (size, knobOff, knobOn) = await HeadlessApp.RunAsync(() =>
        {
            var toggle = new ToggleSwitch { Classes = { "switch" } };
            var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { toggle } } };
            window.Show();
            window.UpdateLayout();
            var knobs = toggle.GetVisualDescendants().OfType<Control>().Single(control => control.Name == "PART_MovingKnobs");
            var off = Canvas.GetLeft(knobs);
            toggle.IsChecked = true;
            window.UpdateLayout();
            var result = (toggle.Bounds.Size, off, Canvas.GetLeft(knobs));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal(new Size(40, 20), size);
        Assert.Equal(0, knobOff);
        Assert.Equal(20, knobOn);
    }

    [Theory]
    [InlineData(typeof(LoaderPromptModal))]
    [InlineData(typeof(RuntimePromptModal))]
    [InlineData(typeof(FoundGameModal))]
    [InlineData(typeof(CloseNowModal))]
    [InlineData(typeof(GitHubSignInModal))]
    [InlineData(typeof(LaunchFailureModal))]
    public async Task ButtonBesideALargePrimary_TakesItsHeight(Type modalType)
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var (primaryHeight, heights) = await HeadlessApp.RunAsync(harness, () =>
        {
            var modal = (Control)Activator.CreateInstance(modalType)!;
            var window = new Window { Width = 1280, Height = 832, DataContext = harness.ViewModel, Content = modal };
            window.Show();
            window.UpdateLayout();
            var primaries = modal.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("primary") && button.Classes.Contains("large")).ToList();
            var besides = primaries
                .SelectMany(primary => primary.GetVisualParent()!.GetVisualChildren().OfType<Button>())
                .Distinct()
                .Where(button => !primaries.Contains(button) && button.Classes.Any(name => name is "secondary" or "primary" or "danger") && button.IsEffectivelyVisible)
                .Select(button => button.Bounds.Height)
                .ToList();
            var primaryHeight = primaries[0].Height;
            window.Close();
            return Task.FromResult((primaryHeight, besides));
        });

        Assert.NotEmpty(heights);
        Assert.All(heights, height => Assert.Equal(primaryHeight, height));
    }

    [Fact]
    public async Task LargePrimaryWithOnlyWords_CentersThem()
    {
        var (left, right) = await HeadlessApp.RunAsync(() =>
        {
            var text = new TextBlock { Classes = { "action-lg" }, Text = "Use it" };
            var button = new Button { Classes = { "primary", "large" }, Content = text, HorizontalAlignment = HorizontalAlignment.Left };
            var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { button } } };
            window.Show();
            window.UpdateLayout();
            var start = text.TranslatePoint(new Point(0, 0), button)!.Value.X;
            var result = (start, button.Bounds.Width - start - text.Bounds.Width);
            window.Close();
            return Task.FromResult(result);
        });

        Assert.InRange(right - left, -1, 1);
    }

    /// <summary>
    /// The Play button of the notice after an install is a follow-up and
    /// not the main action of its page, so it is the regular primary
    /// button, 32 high like the Dismiss beside it. Its words are a text
    /// of their own beside the icon, and keep the colour of the button.
    /// </summary>
    [Fact]
    public async Task PlayOfTheInstallNotice_IsTheRegularPrimaryButton()
    {
        var (classes, height, words, button) = await HeadlessApp.RunAsync(() =>
        {
            var template = (Avalonia.Controls.Templates.IDataTemplate)Application.Current!.FindResource("InstalledPlayButton")!;
            var host = new ContentControl { Content = template.Build(null) };
            var window = new Window { Width = 400, Height = 300, Content = host };
            window.Show();
            window.UpdateLayout();
            var play = host.GetVisualDescendants().OfType<Button>().Single();
            var result = (
                play.Classes.Where(name => !name.StartsWith(':')).ToArray(),
                play.Bounds.Height,
                Colour(play.GetVisualDescendants().OfType<TextBlock>().Single().Foreground),
                Colour(play.Foreground));
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal(["primary"], classes);
        Assert.Equal(32, height);
        Assert.Equal(button, words);
    }

    [Fact]
    public async Task LargePrimaryWithAnIcon_KeepsLessRoomOnTheLeft()
    {
        var padding = await HeadlessApp.RunAsync(() =>
        {
            var button = new Button { Classes = { "primary", "large", "with-icon" }, Content = "Play" };
            var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { button } } };
            window.Show();
            window.UpdateLayout();
            var result = button.Padding;
            window.Close();
            return Task.FromResult(result);
        });

        Assert.Equal(new Thickness(20, 0, 24, 0), padding);
    }

    [Fact]
    public void EveryLargePrimaryThatStartsWithAnIcon_CarriesWithIcon_AndNoOtherDoes()
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var primaries = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName == "Button" && ClassesOf(element).Contains("primary") && ClassesOf(element).Contains("large"))
                .Select(button => (Where: $"{Path.GetFileName(path)} line {((IXmlLineInfo)button).LineNumber}", Button: button)))
            .ToList();

        Assert.NotEmpty(primaries);
        Assert.All(primaries, primary => Assert.True(StartsWithAnIcon(primary.Button) == ClassesOf(primary.Button).Contains("with-icon"), primary.Where));
    }

    /// <summary>
    /// A secondary or danger button on the line of a large primary button
    /// is large too, also in a panel nested in that line, so the line has
    /// one height in every state. A button stacked under the primary one
    /// keeps its own size. The line is the parent of the primary button,
    /// so a primary button that a template or a wrapper puts on a line is
    /// not seen here.
    /// </summary>
    [Fact]
    public void EverySecondaryOrDangerButtonOnTheLineOfALargePrimary_IsLargeToo()
    {
        static bool IsStacked(XElement panel) => panel.Name.LocalName == "StackPanel" && (string?)panel.Attribute("Orientation") != "Horizontal";
        static IEnumerable<XElement> ButtonsOn(XElement line) => line.Elements().SelectMany(element =>
            element.Name.LocalName == "Button" ? [element] : IsStacked(element) ? [] : ButtonsOn(element));

        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var onTheLine = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName == "Button" && ClassesOf(element).Contains("primary") && ClassesOf(element).Contains("large"))
                .Select(primary => primary.Parent!)
                .Distinct()
                .Where(line => !IsStacked(line))
                .SelectMany(ButtonsOn)
                .Where(button => ClassesOf(button).Any(name => name is "secondary" or "danger"))
                .Select(button => (Where: $"{Path.GetFileName(path)} line {((IXmlLineInfo)button).LineNumber}", Button: button)))
            .ToList();

        Assert.NotEmpty(onTheLine);
        Assert.All(onTheLine, found => Assert.True(ClassesOf(found.Button).Contains("large"), found.Where));
    }

    /// <summary>
    /// A primary, secondary or danger button takes its height and its
    /// padding from its kind and its size. No view types them on the button.
    /// </summary>
    [Fact]
    public void NoButtonWithWords_SetsItsOwnHeightOrPadding()
    {
        string[] own = ["Height", "MinHeight", "MaxHeight", "Padding"];
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var buttons = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName == "Button" && ClassesOf(element).Any(name => name is "primary" or "secondary" or "danger"))
                .Select(button => (Where: $"{Path.GetFileName(path)} line {((IXmlLineInfo)button).LineNumber}", Button: button)))
            .ToList();

        Assert.NotEmpty(buttons);
        Assert.All(buttons, found => Assert.False(found.Button.Attributes().Any(attribute => own.Contains(attribute.Name.LocalName)), found.Where));
    }

    /// <summary>
    /// The back arrow is drawn once, by the breadcrumb: the invisible button
    /// around a lone icon, with no class of its own. Every breadcrumb that has
    /// a way back gives the arrow its tip and its name.
    /// </summary>
    [Fact]
    public void EveryBackArrow_IsTheBreadcrumbs_WithItsCommandItsTipAndItsName()
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var files = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Select(path => (Name: Path.GetFileName(path), Document: XDocument.Load(path, LoadOptions.SetLineInfo)))
            .ToList();
        var arrows = files
            .SelectMany(file => file.Document.Descendants()
                .Where(element => element.Name.LocalName == "Button" && ((string?)FirstContent(element)?.Attribute("Data"))?.Contains("Icon.ArrowLeft") == true)
                .Select(button => (file.Name, Button: button)))
            .ToList();
        var ways = files
            .SelectMany(file => file.Document.Descendants()
                .Where(element => element.Name.LocalName == "Breadcrumb" && element.Attribute("BackCommand") is not null)
                .Select(row => (Where: $"{file.Name} line {((IXmlLineInfo)row).LineNumber}", Row: row)))
            .ToList();

        var arrow = Assert.Single(arrows);
        Assert.Equal("Breadcrumb.axaml", arrow.Name);
        Assert.True(ClassesOf(arrow.Button) is ["plain"]);
        Assert.Equal("{TemplateBinding BackCommand}", (string?)arrow.Button.Attribute("Command"));
        Assert.Equal("{TemplateBinding BackText}", (string?)arrow.Button.Attribute("ToolTip.Tip"));
        Assert.Equal("{TemplateBinding BackText}", (string?)arrow.Button.Attribute("AutomationProperties.Name"));

        // the Instance, Listing, Steward and Pack pages, and two on the page of a mod
        Assert.Equal(6, ways.Count);
        Assert.All(ways, way => Assert.True(((string?)way.Row.Attribute("BackText"))?.Contains("NavigationBack") == true, way.Where));
    }

    private static string[] ClassesOf(XElement element)
        => ((string?)element.Attribute("Classes") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static XElement? FirstContent(XElement element)
        => element.Elements().FirstOrDefault(child => !child.Name.LocalName.Contains('.'));

    private static bool StartsWithAnIcon(XElement button)
    {
        var content = FirstContent(button);
        if (content?.Name.LocalName is "StackPanel" or "DockPanel")
            content = FirstContent(content);
        return content?.Name.LocalName is "Path" or "PathIcon";
    }

    public static TheoryData<string, string, bool> AppAccentKeys
    {
        get
        {
            (string Key, string Color)[] keys =
            [
                ("ComboBoxItemBackgroundSelected", "Color.AccentSoft"),
                ("ComboBoxItemBackgroundSelectedPointerOver", "Color.AccentSoft"),
                ("ComboBoxItemBackgroundSelectedPressed", "Color.AccentSoft"),
                ("ComboBoxItemForegroundSelected", "Color.Text"),
                ("ComboBoxItemForegroundSelectedPointerOver", "Color.Text"),
                ("ComboBoxItemForegroundSelectedPressed", "Color.Text"),
                ("RadioButtonOuterEllipseCheckedFill", "Color.Accent"),
                ("RadioButtonOuterEllipseCheckedFillPointerOver", "Color.Accent"),
                ("RadioButtonOuterEllipseCheckedFillPressed", "Color.Accent"),
                ("RadioButtonOuterEllipseCheckedStroke", "Color.Accent"),
                ("RadioButtonOuterEllipseCheckedStrokePointerOver", "Color.Accent"),
                ("RadioButtonOuterEllipseCheckedStrokePressed", "Color.Accent"),
                ("RadioButtonCheckGlyphFill", "Color.SurfaceHeader"),
                ("RadioButtonCheckGlyphFillPointerOver", "Color.SurfaceHeader"),
                ("RadioButtonCheckGlyphFillPressed", "Color.SurfaceHeader"),
            ];
            var rows = new TheoryData<string, string, bool>();
            foreach (var (key, color) in keys)
            {
                rows.Add(key, color, false);
                rows.Add(key, color, true);
            }

            return rows;
        }
    }

    [Theory]
    [MemberData(nameof(AppAccentKeys))]
    public async Task SelectedComboBoxItemAndCheckedRadioButton_TakeTheAppAccent_InBothThemes(string key, string colorKey, bool light)
    {
        var (actual, expected) = await HeadlessApp.RunAsync(async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
            var window = new Window { Width = 200, Height = 100 };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(2);
                var brushFound = window.TryFindResource(key, window.ActualThemeVariant, out var brush);
                var colorFound = window.TryFindResource(colorKey, window.ActualThemeVariant, out var color);
                Assert.True(brushFound, $"{key} is not set");
                Assert.True(colorFound, $"{colorKey} is not set");
                return (((ISolidColorBrush)brush!).Color, (Color)color!);
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });

        Assert.True(expected == actual, $"{key} is {actual} and not {colorKey} ({expected})");
    }

    private static Point Center(Visual target, Window window)
        => target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
}
