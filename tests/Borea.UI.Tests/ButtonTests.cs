using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The button: Fluent's button with Borea's looks as classes. primary, secondary and danger hold words on a pill,
/// tertiary is the quiet one, icon a round button for an icon alone, plain draws nothing of its own; large is 38 high, small 24.
/// </summary>
public sealed class ButtonTests
{
    /// <summary>The theme changes the look only: the button keeps Fluent's template, so it still presses and takes focus.</summary>
    [Fact]
    public async Task TheTheme_IsBasedOnFluents()
    {
        var (theme, fluents, presenter) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Content = "Play" }, button =>
        {
            var fluent = TopLevel.GetTopLevel(button)!.Styles.OfType<BoreaTheme>().Single().OfType<FluentTheme>().Single();
            fluent.TryGetResource(typeof(Button), button.ActualThemeVariant, out var fluentTheme);
            return ((ControlTheme)button.FindResource(typeof(Button))!, fluentTheme, Presenter(button).Name);
        }));

        Assert.NotNull(fluents);
        Assert.NotSame(fluents, theme);
        Assert.Same(fluents, theme.BasedOn);
        Assert.Equal("PART_ContentPresenter", presenter);
    }

    [Theory]
    [InlineData("primary", "Brush.Accent", "Brush.OnAccent")]
    [InlineData("secondary", "Brush.Raised", "Brush.Text")]
    [InlineData("danger", "Brush.DangerFill", "Brush.Danger")]
    public async Task AButtonWithWords_TakesItsFillAndWordsFromTheTokens(string kind, string fill, string words)
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { kind }, Content = "Play" }, button =>
            (Fill: ReferenceEquals(button.Background, button.FindResource(fill)),
             Words: ReferenceEquals(button.Foreground, button.FindResource(words)),
             Pill: button.CornerRadius == (CornerRadius)button.FindResource("Radius.Pill")!,
             button.FontSize, button.FontWeight, button.Bounds.Height)));

        Assert.True(look.Fill);
        Assert.True(look.Words);
        Assert.True(look.Pill);
        Assert.Equal(14, look.FontSize);
        Assert.Equal(FontWeight.SemiBold, look.FontWeight);
        Assert.Equal(32, look.Height);
    }

    [Theory]
    [InlineData("primary")]
    [InlineData("secondary")]
    [InlineData("danger")]
    public async Task Large_Is38High_WithMoreRoomAndLargerWords(string kind)
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { kind, "large" }, Content = "Play" }, button =>
            (button.Bounds.Height, button.Padding, button.FontSize)));

        Assert.Equal(38, look.Height);
        Assert.Equal(new Thickness(22, 6), look.Padding);
        Assert.Equal(16, look.FontSize);
    }

    [Fact]
    public async Task Small_Is24High()
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { "tertiary", "small" }, Content = "3 updates" }, button =>
            (button.Bounds.Height, button.Padding)));

        Assert.Equal(24, look.Height);
        Assert.Equal(new Thickness(6, 2), look.Padding);
    }

    /// <summary>Words that do not fit end in "…" on their one line, written as Content or beside an icon.</summary>
    [Theory]
    [InlineData("primary", 32)]
    [InlineData("secondary large", 38)]
    [InlineData("danger", 32)]
    [InlineData("tertiary", 32)]
    [InlineData("tertiary small", 24)]
    [InlineData("tertiary plain", 32)]
    public async Task WordsThatDoNotFit_EndInAnEllipsis(string classes, double height)
    {
        const string sentence = "Show the install folder in the file manager";
        var looks = await HeadlessApp.RunAsync(() =>
        {
            var words = new Button { Width = 140, Content = sentence };
            var iconAndWords = new Button { Width = 140, Content = new IconText { Icon = IconKind.Plus, Text = sentence } };
            words.Classes.AddRange(classes.Split(' '));
            iconAndWords.Classes.AddRange(classes.Split(' '));
            return ThemedWindow.Read(new StackPanel { Children = { words, iconAndWords } }, _ => new[] { words, iconAndWords }
                .Select(button => (Text: button.GetVisualDescendants().OfType<TextBlock>().Single(), button.Bounds.Height))
                .Select(look => (Cut: look.Text.TextLayout.TextLines.Single().HasCollapsed, look.Height))
                .ToList());
        });

        Assert.All(looks, look =>
        {
            Assert.True(look.Cut);
            Assert.Equal(height, look.Height);
        });
    }

    /// <summary>Words that the button asks to wrap make it grow, so no line is cut off.</summary>
    [Theory]
    [InlineData("primary", false)]
    [InlineData("primary large", false)]
    [InlineData("tertiary", false)]
    [InlineData("tertiary small", false)]
    [InlineData("tertiary", true)]
    [InlineData("tertiary plain", false)]
    public async Task WordsThatWrap_MakeTheButtonGrow(string classes, bool icon)
    {
        var (room, words) = await HeadlessApp.RunAsync(() =>
        {
            const string sentence = "Show the install folder in the file manager";
            var button = new Button { Width = 140, Content = icon ? new IconText { Icon = IconKind.Plus, Text = sentence } : sentence };
            TextBlock.SetTextWrapping(button, TextWrapping.Wrap);
            button.Classes.AddRange(classes.Split(' '));
            return ThemedWindow.Read(new StackPanel { Children = { button } }, _ =>
            {
                var shown = button.GetVisualDescendants().OfType<TextBlock>().Single();
                var free = new TextBlock { Text = shown.Text, TextWrapping = TextWrapping.Wrap, FontSize = shown.FontSize, FontWeight = shown.FontWeight };
                free.Measure(new Size(140 - button.Padding.Left - button.Padding.Right - (icon ? 20 : 0), double.PositiveInfinity));
                return (button.Bounds.Height - button.Padding.Top - button.Padding.Bottom, free.DesiredSize.Height);
            });
        });

        Assert.True(words > 38, $"the words are {words} high, so they do not wrap");
        Assert.True(room >= words, $"the button has room for {room}, and its words are {words} high");
    }

    [Fact]
    public async Task TheQuietKinds_DrawNoFillAtRest()
    {
        var (tertiary, icon, plain) = await HeadlessApp.RunAsync(() =>
        {
            var tertiaryButton = new Button { Classes = { "tertiary" }, Content = "Open folder" };
            var iconButton = new Button { Classes = { "icon" }, Content = new Icon { Kind = IconKind.X } };
            var plainButton = new Button { Classes = { "plain" }, Content = "MeasureTools" };
            return ThemedWindow.Read(new StackPanel { Children = { tertiaryButton, iconButton, plainButton } }, _ =>
                ((Presenter(tertiaryButton).Background, tertiaryButton.Bounds.Height),
                 (Presenter(iconButton).Background, iconButton.Bounds.Size),
                 (Presenter(plainButton).Background, plainButton.Padding)));
        });

        Assert.Equal(Colors.Transparent, ((ISolidColorBrush)tertiary.Background!).Color);
        Assert.Equal(32, tertiary.Height);
        Assert.Equal(Colors.Transparent, ((ISolidColorBrush)icon.Background!).Color);
        Assert.Equal(new Size(32, 32), icon.Size);
        Assert.Equal(Colors.Transparent, ((ISolidColorBrush)plain.Background!).Color);
        Assert.Equal(default, plain.Padding);
    }

    /// <summary>Under the pointer these kinds lay their words' color over their fill, and the words stay as they are.</summary>
    [Theory]
    [InlineData("secondary")]
    [InlineData("danger")]
    [InlineData("tertiary")]
    [InlineData("tertiary neutral")]
    [InlineData("icon")]
    [InlineData("add")]
    [InlineData("chip")]
    [InlineData("info")]
    [InlineData("nav")]
    public async Task UnderThePointer_EachKindLaysItsWordsOverItsFill(string kind)
    {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            var look = await LayerOf(kind, theme, pressed: false);

            Assert.Equal(look.Expected, look.Shown);
            Assert.Equal(look.Words, look.ShownWords);
            Assert.Equal(1, look.Opacity);
        }
    }

    /// <summary>Pressed comes on top of under the pointer: the same layer, stronger, where Fluent would press the button grey.</summary>
    [Theory]
    [InlineData("secondary")]
    [InlineData("danger")]
    [InlineData("tertiary")]
    [InlineData("tertiary neutral")]
    [InlineData("icon")]
    [InlineData("add")]
    [InlineData("chip")]
    [InlineData("info")]
    [InlineData("nav")]
    public async Task WhilePressed_EachKindLaysItsWordsOverItsFill_Stronger(string kind)
    {
        var (hover, pressed) = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button(), button =>
            ((double)button.FindResource("Opacity.HoverLayer")!, (double)button.FindResource("Opacity.PressedLayer")!)));
        Assert.True(pressed > hover);

        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            var look = await LayerOf(kind, theme, pressed: true);

            Assert.Equal(look.Expected, look.Shown);
            Assert.Equal(look.Words, look.ShownWords);
            Assert.Equal(1, look.Opacity);
        }
    }

    /// <summary>A button filled with the accent or the positive color lays the text color over its fill, and the words stay as they are.</summary>
    [Theory]
    [InlineData("primary", false, 0.3)]
    [InlineData("primary", true, 0.5)]
    [InlineData("add installed", false, 0.3)]
    [InlineData("add installed", true, 0.5)]
    public async Task AButtonInTheAccentOrPositive_LaysTheTextColorOverItsFill(string kind, bool pressed, double share)
    {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            var look = await LookOf(kind, theme, pressed, button =>
                Over(((ISolidColorBrush)button.FindResource("Brush.Text")!).Color, share, ((ISolidColorBrush)button.Background!).Color));

            Assert.Equal(look.Expected, look.Shown);
            Assert.Equal(look.Words, look.ShownWords);
            Assert.Equal(1, look.Opacity);
        }
    }

    /// <summary>The fill of every kind fades, and with it the words and the opacity of the filled kinds. A quiet button without a box fades its words alone.</summary>
    [Theory]
    [InlineData("primary", "Background", "Foreground", "Opacity")]
    [InlineData("secondary", "Background", "Foreground", "Opacity")]
    [InlineData("danger", "Background", "Foreground", "Opacity")]
    [InlineData("tertiary", "Background")]
    [InlineData("tertiary plain", "Foreground")]
    [InlineData("icon", "Background")]
    [InlineData("plain", "Background")]
    [InlineData("add", "Background")]
    [InlineData("chip", "Background")]
    [InlineData("info", "Background")]
    [InlineData("card", "Background")]
    [InlineData("nav", "Background")]
    [InlineData("menu", "Background", "Foreground", "Opacity")]
    [InlineData("segment", "Background", "Foreground", "Opacity")]
    public async Task EachKind_FadesItsFill(string kind, params string[] properties)
    {
        var faded = await HeadlessApp.RunAsync(() =>
        {
            var button = new Button { Content = "Play" };
            button.Classes.AddRange(kind.Split(' '));
            return ThemedWindow.Read(button, _ => Presenter(button).Transitions?.OfType<TransitionBase>().Select(fade => fade.Property!.Name).ToArray());
        });

        Assert.Equal(properties, faded);
    }

    /// <summary>A button that is off keeps its own look and fades whole, instead of turning into Fluent's grey box.</summary>
    [Theory]
    [InlineData("primary", "Brush.Accent")]
    [InlineData("secondary", "Brush.Raised")]
    [InlineData("danger", "Brush.DangerFill")]
    public async Task AButtonThatIsOff_KeepsItsFill_AndFades(string kind, string fill)
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { kind }, Content = "Play", IsEnabled = false }, button =>
        {
            var presenter = Presenter(button);
            return (Fill: ReferenceEquals(presenter.Background, button.FindResource(fill)), presenter.Opacity, Off: (double)button.FindResource("Opacity.Off")!);
        }));

        Assert.True(look.Fill);
        Assert.Equal(look.Off, look.Opacity);
    }

    [Theory]
    [InlineData("tertiary")]
    [InlineData("icon")]
    public async Task AQuietButtonThatIsOff_StaysClear_AndFades(string kind)
    {
        var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { kind }, Content = "Play", IsEnabled = false }, button =>
        {
            var presenter = Presenter(button);
            return (((ISolidColorBrush)presenter.Background!).Color, presenter.Opacity, Off: (double)button.FindResource("Opacity.Off")!);
        }));

        Assert.Equal(Colors.Transparent, look.Color);
        Assert.Equal(look.Off, look.Opacity);
    }

    /// <summary>
    /// A quiet button that is plain has no box and no room at its sides, so its words line up with the text above it. It
    /// is as high as one with the box, and off it fades.
    /// </summary>
    [Fact]
    public async Task AQuietPlainButton_HasNoRoomAtItsSides_AndFadesWhileOff()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var on = new Button { Classes = { "tertiary", "plain" }, Content = "Open folder" };
            var off = new Button { Classes = { "tertiary", "plain" }, Content = "Open folder", IsEnabled = false };
            return ThemedWindow.Read(new StackPanel { Children = { on, off } }, _ =>
            {
                var words = on.GetVisualDescendants().OfType<TextBlock>().Single();
                return (on.Bounds.Height, on.Padding, Left: words.TranslatePoint(default, on)!.Value.X, Presenter(off).Opacity, Faded: (double)off.FindResource("Opacity.Off")!);
            });
        });

        Assert.Equal((32, default, 0), (look.Height, look.Padding, look.Left));
        Assert.Equal(look.Faded, look.Opacity);
    }

    /// <summary>Its words and its icon get brighter as the fill of a primary button does, and nothing is drawn behind them.</summary>
    [Theory]
    [InlineData(false, false, 0.3)]
    [InlineData(false, true, 0.5)]
    [InlineData(true, false, 0.3)]
    [InlineData(true, true, 0.5)]
    public async Task AQuietPlainButton_LaysTheTextColorOverItsWords(bool icon, bool pressed, double share)
    {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Classes = { "tertiary", "plain" }, Content = icon ? new IconText { Icon = IconKind.Plus, Text = "Add" } : "Add" }, button =>
            {
                var window = TopLevel.GetTopLevel(button)!;
                window.RequestedThemeVariant = theme;
                window.UpdateLayout();
                var words = button.GetVisualDescendants().OfType<TextBlock>().Single();
                Presenter(button).Transitions = null; // the color the state ends in, not the fade to it
                words.Transitions = null;
                window.CaptureRenderedFrame(); // the pointer finds what a frame has drawn
                var middle = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseMove(middle);
                if (pressed)
                    window.MouseDown(middle, MouseButton.Left);
                var expected = Over(((ISolidColorBrush)button.FindResource("Brush.Text")!).Color, share, ((ISolidColorBrush)button.FindResource("Brush.Accent")!).Color);
                return (Expected: expected, Words: ((ISolidColorBrush)words.Foreground!).Color,
                    Icon: button.GetVisualDescendants().OfType<Icon>().Select(shape => ((ISolidColorBrush)shape.Foreground!).Color).ToList(),
                    Fill: ((ISolidColorBrush)Presenter(button).Background!).Color);
            }));

            Assert.Equal(look.Expected, look.Words);
            Assert.All(look.Icon, color => Assert.Equal(look.Expected, color));
            Assert.Equal(Colors.Transparent, look.Fill);
        }
    }

    /// <summary>A plain button draws nothing in any state, and does not fade when it is off.</summary>
    [Fact]
    public async Task APlainButton_DrawsNothingUnderThePointer_PressedOrOff()
    {
        var (hover, pressed, off) = await HeadlessApp.RunAsync(() =>
        {
            var hoverButton = new Button { Classes = { "plain" }, Content = "MeasureTools" };
            var pressedButton = new Button { Classes = { "plain" }, Content = "MeasureTools" };
            var offButton = new Button { Classes = { "plain" }, Content = "MeasureTools", IsEnabled = false };
            ((IPseudoClasses)hoverButton.Classes).Set(":pointerover", true);
            ((IPseudoClasses)pressedButton.Classes).Set(":pointerover", true);
            ((IPseudoClasses)pressedButton.Classes).Set(":pressed", true);
            return ThemedWindow.Read(new StackPanel { Children = { hoverButton, pressedButton, offButton } }, _ =>
                (((ISolidColorBrush)Presenter(hoverButton).Background!).Color,
                 ((ISolidColorBrush)Presenter(pressedButton).Background!).Color,
                 (((ISolidColorBrush)Presenter(offButton).Background!).Color,
                  Words: ReferenceEquals(Presenter(offButton).Foreground, offButton.FindResource("Brush.Text")),
                  Presenter(offButton).Opacity)));
        });

        Assert.Equal(Colors.Transparent, hover);
        Assert.Equal(Colors.Transparent, pressed);
        Assert.Equal(Colors.Transparent, off.Color);
        Assert.True(off.Words);
        Assert.Equal(1, off.Opacity);
    }

    /// <summary>
    /// An entry of the rail is a 48 box with a medium corner around its icon. The icon of the entry that is open is in
    /// the accent, and off it stays clear and fades. A press from the keyboard shows too, where the pointer is elsewhere.
    /// </summary>
    [Fact]
    public async Task ARailEntry_Is48_WithTheOpenOnesIconInTheAccent()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            Button Entry() => new() { Classes = { "nav" }, Content = new Icon { Kind = IconKind.House, Size = 32 } };

            var rest = Entry();
            var pressed = Entry();
            var open = Entry();
            open.Classes.Add("active");
            var off = Entry();
            off.IsEnabled = false;
            return ThemedWindow.Read(new StackPanel { Children = { rest, pressed, open, off } }, _ =>
            {
                // the fill the press ends in, not the way to it
                Presenter(pressed).Transitions = null;
                pressed.Focus();
                ((Window)TopLevel.GetTopLevel(pressed)!).KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                var layer = Over(((ISolidColorBrush)rest.Foreground!).Color, (double)rest.FindResource("Opacity.PressedLayer")!, Colors.Transparent);
                return (rest.Bounds.Size, Icon: ((Icon)rest.Content!).Bounds, Corner: rest.CornerRadius == (CornerRadius)rest.FindResource("Radius.Medium")!,
                    AtRest: ((ISolidColorBrush)Presenter(rest).Background!).Color,
                    Pressed: pressed.IsPressed && !pressed.IsPointerOver && ((ISolidColorBrush)Presenter(pressed).Background!).Color == layer,
                    RestIcon: ReferenceEquals(((Icon)rest.Content!).Foreground, rest.FindResource("Brush.TextSecondary")),
                    OpenIcon: ReferenceEquals(((Icon)open.Content!).Foreground, rest.FindResource("Brush.Accent")),
                    Off: ((ISolidColorBrush)Presenter(off).Background!).Color, OffOpacity: Presenter(off).Opacity, Faded: (double)rest.FindResource("Opacity.Off")!);
            });
        });

        Assert.Equal(new Size(48, 48), look.Size);
        Assert.Equal(new Rect(8, 8, 32, 32), look.Icon);
        Assert.True(look.Corner);
        Assert.Equal(Colors.Transparent, look.AtRest);
        Assert.True(look.Pressed);
        Assert.True(look.RestIcon);
        Assert.True(look.OpenIcon);
        Assert.Equal(Colors.Transparent, look.Off);
        Assert.Equal(look.Faded, look.OffOpacity);
    }

    /// <summary>
    /// An entry of a list of sections is its words alone, at 16 in semibold: grey, in the
    /// text color under the pointer and while pressed, and in the accent for the section that is open, in every state.
    /// It draws no fill and no line, and off it fades.
    /// </summary>
    [Theory]
    [InlineData("menu", "Brush.TextSecondary", "Brush.Text")]
    [InlineData("menu active", "Brush.Accent", "Brush.Accent")]
    public async Task ASectionEntry_IsItsWordsAlone_AndTheOpenOneIsInTheAccent(string classes, string words, string underThePointer)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            Button Entry(params string[] states)
            {
                var entry = new Button { Content = "General" };
                entry.Classes.AddRange(classes.Split(' '));
                foreach (var state in states)
                    ((IPseudoClasses)entry.Classes).Set(state, true);
                return entry;
            }

            var rest = Entry();
            var hover = Entry(":pointerover");
            var pressed = Entry();
            var off = Entry();
            off.IsEnabled = false;
            return ThemedWindow.Read(new StackPanel { Children = { rest, hover, pressed, off } }, _ =>
            {
                // the look the press ends in, not the way to it
                Presenter(pressed).Transitions = null;
                pressed.Focus();
                ((Window)TopLevel.GetTopLevel(pressed)!).KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                return (rest.Padding, rest.BorderThickness, rest.FontSize, rest.FontWeight,
                    AtRest: ReferenceEquals(rest.Foreground, rest.FindResource(words)),
                    Hover: ReferenceEquals(Presenter(hover).Foreground, rest.FindResource(underThePointer)),
                    Pressed: pressed.IsPressed && !pressed.IsPointerOver && ReferenceEquals(Presenter(pressed).Foreground, rest.FindResource(underThePointer)),
                    Off: ReferenceEquals(Presenter(off).Foreground, rest.FindResource(words)),
                    Fills: new[] { rest, hover, pressed, off }.Select(entry => ((ISolidColorBrush)Presenter(entry).Background!).Color).Distinct().ToArray(),
                    OffOpacity: Presenter(off).Opacity, Faded: (double)rest.FindResource("Opacity.Off")!);
            });
        });

        Assert.Equal((new Thickness(0), new Thickness(0), 16, FontWeight.SemiBold), (look.Padding, look.BorderThickness, look.FontSize, look.FontWeight));
        Assert.True(look.AtRest);
        Assert.True(look.Hover);
        Assert.True(look.Pressed);
        Assert.True(look.Off);
        Assert.Equal([Colors.Transparent], look.Fills);
        Assert.Equal(look.Faded, look.OffOpacity);
    }

    /// <summary>
    /// The button sets its words: a large primary's are 16, a tertiary's are the accent in every state, and a neutral
    /// tertiary's the text color.
    /// </summary>
    [Theory]
    [InlineData("primary large", 16, "Brush.OnAccent")]
    [InlineData("tertiary", 14, "Brush.Accent")]
    [InlineData("tertiary neutral", 14, "Brush.Text")]
    public async Task TheButton_SetsItsWords(string classes, double size, string color)
    {
        var looks = await HeadlessApp.RunAsync(() =>
        {
            Button Make(string? state = null, bool off = false)
            {
                var button = new Button { Content = "Open folder", IsEnabled = !off };
                button.Classes.AddRange(classes.Split(' '));
                if (state is not null)
                    ((IPseudoClasses)button.Classes).Set(state, true);
                return button;
            }
            var buttons = new[] { Make(), Make(":pointerover"), Make(":pressed"), Make(off: true) };
            return ThemedWindow.Read(new StackPanel { Children = { buttons[0], buttons[1], buttons[2], buttons[3] } }, _ => buttons
                .Select(button => button.GetVisualDescendants().OfType<TextBlock>().Single())
                .Select(text => (text.FontSize, text.FontWeight, Color: ReferenceEquals(text.Foreground, text.FindResource(color))))
                .ToList());
        });

        Assert.All(looks, look =>
        {
            Assert.Equal(size, look.FontSize);
            Assert.Equal(FontWeight.SemiBold, look.FontWeight);
            Assert.True(look.Color);
        });
    }

    /// <summary>
    /// The add button is a 38 disc that colors the icon a screen puts in it: the accent on the sunken fill, and once
    /// the thing is there the color for words on the positive fill. Off, it keeps its fill and fades.
    /// </summary>
    [Theory]
    [InlineData("add", "Brush.Sunken", "Brush.Accent")]
    [InlineData("add installed", "Brush.Positive", "Brush.OnPositive")]
    public async Task AnAddButton_IsADisc_ThatColorsItsIcon(string classes, string fill, string color)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon { Kind = IconKind.Plus, Size = 16 };
            var button = new Button { Content = icon };
            button.Classes.AddRange(classes.Split(' '));
            return ThemedWindow.Read(new StackPanel { Children = { button } }, panel =>
            {
                var on = (button.Bounds.Size, Round: button.CornerRadius == (CornerRadius)button.FindResource("Radius.Pill")!,
                    Fill: ReferenceEquals(button.Background, button.FindResource(fill)), Icon: ReferenceEquals(icon.Foreground, button.FindResource(color)));
                button.IsEnabled = false;
                panel.UpdateLayout();
                var presenter = Presenter(button);
                return (On: on, OffFill: ReferenceEquals(presenter.Background, button.FindResource(fill)), presenter.Opacity, Off: (double)button.FindResource("Opacity.Off")!);
            });
        });

        Assert.Equal((new Size(38, 38), true, true, true), look.On);
        Assert.True(look.OffFill);
        Assert.Equal(look.Off, look.Opacity);
    }

    /// <summary>
    /// A chip that is clicked has a chip's box and words, in grey or, as an action, in the accent. The line stays its
    /// own under the pointer, where Fluent would swap it, and while off the chip keeps its look and fades.
    /// </summary>
    [Theory]
    [InlineData("chip", "Brush.TextSecondary")]
    [InlineData("chip action", "Brush.Accent")]
    public async Task AChipButton_IsAChipThatIsClicked(string classes, string words)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var content = new IconText { Icon = IconKind.X, Text = "Parts" };
            var button = new Button { Content = content, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            button.Classes.AddRange(classes.Split(' '));
            var chip = new Chip { Icon = IconKind.X, Text = "Parts", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            return ThemedWindow.Read(new StackPanel { Children = { button, chip } }, panel =>
            {
                var window = TopLevel.GetTopLevel(button)!;
                var presenter = Presenter(button);
                var line = button.FindResource("Brush.BorderStrong");
                var icon = content.GetVisualDescendants().OfType<Icon>().Single();
                var atRest = (AsTheChip: button.Bounds.Size == chip.Bounds.Size, button.Bounds.Height, button.FontSize,
                    Mono: Equals(button.FontFamily, button.FindResource("Font.Mono")),
                    Words: ReferenceEquals(presenter.Foreground, button.FindResource(words)) && ReferenceEquals(icon.Foreground, button.FindResource(words)),
                    Line: ReferenceEquals(presenter.BorderBrush, line));
                window.CaptureRenderedFrame();
                window.MouseMove(button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value);
                var over = button.IsPointerOver && ReferenceEquals(presenter.BorderBrush, line);
                button.IsEnabled = false;
                panel.UpdateLayout();
                return (AtRest: atRest, Over: over, Off: (ReferenceEquals(presenter.BorderBrush, line), ReferenceEquals(presenter.Foreground, button.FindResource(words)),
                    presenter.Opacity == (double)button.FindResource("Opacity.Off")!));
            });
        });

        Assert.Equal((true, 24d, 11d, true, true, true), look.AtRest);
        Assert.True(look.Over);
        Assert.Equal((true, true, true), look.Off);
    }

    /// <summary>An icon beside a tertiary's words keeps its own grey: the button colors its words, not its icons.</summary>
    [Fact]
    public async Task ATertiarysIcon_KeepsItsOwnGrey()
    {
        var same = await HeadlessApp.RunAsync(() =>
        {
            var icon = new Icon { Kind = IconKind.Plus, Size = 16 };
            var button = new Button { Classes = { "tertiary" }, Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { icon, new TextBlock { Text = "Add" } } } };
            return ThemedWindow.Read(button, _ => ReferenceEquals(icon.Foreground, icon.FindResource("Brush.TextSecondary")));
        });

        Assert.True(same);
    }

    /// <summary>A large primary's words sit in the middle of its 38.</summary>
    [Fact]
    public async Task ALargePrimary_CentersItsWords()
    {
        var (top, bottom) = await HeadlessApp.RunAsync(() =>
        {
            var button = new Button { Classes = { "primary", "large" }, Content = "Play" };
            return ThemedWindow.Read(button, b =>
            {
                var text = b.GetVisualDescendants().OfType<TextBlock>().Single();
                var y = text.TranslatePoint(default, b)!.Value.Y;
                return (y, b.Bounds.Height - y - text.Bounds.Height);
            });
        });

        Assert.Equal(top, bottom, 1);
    }

    /// <summary>The words are drawn as written: an underscore in a name stays.</summary>
    [Fact]
    public async Task AnUnderscore_IsDrawn()
    {
        var (written, plain) = await HeadlessApp.RunAsync(() =>
        {
            var button = new Button { Classes = { "secondary" }, Content = "game_min", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            var text = new TextBlock { Text = "game_min", FontSize = 14, FontWeight = FontWeight.SemiBold, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            return ThemedWindow.Read(new StackPanel { Children = { button, text } }, _ =>
                (button.GetVisualDescendants().OfType<TextBlock>().Single().Bounds.Width, text.Bounds.Width));
        });

        Assert.Equal(plain, written);
    }

    [Theory]
    [InlineData("card", 24, 24)]
    [InlineData("card row", 12, 12)]
    public async Task ACardThatIsClicked_IsTheCard_WithItsPaddingByKind_FillsItsWidth_AndKeepsItsLookWhenOff(string classes, double side, double above)
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var content = new Border { Height = 40 };
            var button = new Button { Content = content };
            button.Classes.AddRange(classes.Split(' '));
            return ThemedWindow.Read(new StackPanel { Width = 300, Children = { button } }, _ =>
            {
                var presenter = Presenter(button);
                var at = content.TranslatePoint(default, button)!.Value;
                var on = (presenter.Background, presenter.CornerRadius, presenter.ClipToBounds, button.Bounds.Width, Left: at.X, Top: at.Y, Wide: content.Bounds.Width);
                button.IsEnabled = false;
                button.UpdateLayout();
                return (On: on, Off: (presenter.Background, presenter.Opacity), Surface: button.FindResource("Brush.Surface"), Corner: button.FindResource("Radius.Large"));
            });
        });

        Assert.Same(look.Surface, look.On.Background);
        Assert.Equal(look.Corner, look.On.CornerRadius);
        // what the card holds is cut at its round corner, as in a card that is not clicked
        Assert.True(look.On.ClipToBounds);
        Assert.Equal((300, side, above, 300 - 2 * side), (look.On.Width, look.On.Left, look.On.Top, look.On.Wide));
        // a row that cannot open is still read: off, the card keeps its look
        Assert.Same(look.Surface, look.Off.Background);
        Assert.Equal(1, look.Off.Opacity);
    }

    [Fact]
    public async Task ACardThatIsClicked_RisesPartOfTheWayUnderThePointer_AndAllOfItWhilePressed()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var button = new Button { Classes = { "card", "row" }, Content = new Border { Height = 40 } };
            return ThemedWindow.Read(new StackPanel { Width = 300, Children = { button } }, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(button)!;
                var presenter = Presenter(button);
                presenter.Transitions = null; // the color the state ends in, not the fade to it
                window.CaptureRenderedFrame();
                var middle = button.TranslatePoint(new Point(150, 20), window)!.Value;
                window.MouseMove(middle);
                var over = (presenter.Background, presenter.Foreground);
                window.MouseDown(middle, MouseButton.Left);
                var pressed = (presenter.Background, presenter.Foreground);
                window.MouseUp(middle, MouseButton.Left);
                return (Over: over, Pressed: pressed, Hover: button.FindResource("Brush.SurfaceHover"), Raised: button.FindResource("Brush.Raised"), Words: button.FindResource("Brush.Text"));
            });
        });

        Assert.Same(look.Hover, look.Over.Background);
        Assert.Same(look.Raised, look.Pressed.Background);
        Assert.Same(look.Words, look.Over.Foreground);
        Assert.Same(look.Words, look.Pressed.Foreground);
    }

    [Fact]
    public async Task ACardThatIsClicked_KeepsItsSizeWhilePressed()
    {
        var transform = await HeadlessApp.RunAsync(() =>
        {
            var button = new Button { Classes = { "card", "row" }, Content = new Border { Height = 40 } };
            return ThemedWindow.Read(new StackPanel { Width = 300, Children = { button } }, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(button)!;
                window.CaptureRenderedFrame();
                // the size the press ends in, not the way to it
                button.Transitions = null;
                var middle = button.TranslatePoint(new Point(150, 20), window)!.Value;
                window.MouseMove(middle);
                window.MouseDown(middle, MouseButton.Left);
                var pressed = (button.IsPressed, Scale: button.RenderTransform?.Value ?? Matrix.Identity);
                window.MouseUp(middle, MouseButton.Left);
                return pressed;
            });
        });

        Assert.True(transform.IsPressed);
        Assert.Equal(Matrix.Identity, transform.Scale);
    }

    /// <summary>What a button of a kind shows under the pointer, or pressed, beside the layer worked out from its fill, its words and the token.</summary>
    private static Task<(Color Expected, Color Shown, Color Words, Color ShownWords, double Opacity)> LayerOf(string kind, ThemeVariant theme, bool pressed) =>
        LookOf(kind, theme, pressed, button => Over(((ISolidColorBrush)button.Foreground!).Color,
            (double)button.FindResource(pressed ? "Opacity.PressedLayer" : "Opacity.HoverLayer")!, ((ISolidColorBrush)button.Background!).Color));

    /// <summary>What a button of a kind draws in a theme under the pointer, or pressed, beside the fill that is expected.</summary>
    private static Task<(Color Expected, Color Shown, Color Words, Color ShownWords, double Opacity)> LookOf(string kind, ThemeVariant theme, bool pressed, Func<Button, Color> expected) =>
        HeadlessApp.RunAsync(() => ThemedWindow.Read(new Button { Content = "Play" }, button =>
        {
            button.Classes.AddRange(kind.Split(' '));
            var window = TopLevel.GetTopLevel(button)!;
            window.RequestedThemeVariant = theme;
            window.UpdateLayout();
            var words = ((ISolidColorBrush)button.Foreground!).Color;
            var presenter = Presenter(button);
            presenter.Transitions = null; // the color the state ends in, not the fade to it
            window.CaptureRenderedFrame(); // the pointer finds what a frame has drawn
            var middle = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseMove(middle);
            if (pressed)
                window.MouseDown(middle, MouseButton.Left);
            Assert.True(button.IsPointerOver);
            Assert.Equal(pressed, button.IsPressed);
            return (expected(button), ((ISolidColorBrush)presenter.Background!).Color, words,
                ((ISolidColorBrush)presenter.Foreground!).Color, presenter.Opacity);
        }));

    /// <summary>A share of an opaque color over a fill that is opaque or clear: mixed channel by channel, or the color see-through.</summary>
    private static Color Over(Color color, double share, Color fill)
    {
        byte Mix(byte top, byte under) => (byte)Math.Round(share * top + (1 - share) * under, MidpointRounding.ToEven);
        return fill.A == 0
            ? Color.FromArgb((byte)Math.Round(share * 255, MidpointRounding.ToEven), color.R, color.G, color.B)
            : Color.FromRgb(Mix(color.R, fill.R), Mix(color.G, fill.G), Mix(color.B, fill.B));
    }

    private static ContentPresenter Presenter(Button button) => button.GetVisualDescendants().OfType<ContentPresenter>().First();
}
