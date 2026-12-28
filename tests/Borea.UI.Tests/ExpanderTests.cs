using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The expander: a quiet button without the box, with its words and a caret after them, which shows and hides what a
/// screen writes under it. The caret turns up while it is open.
/// </summary>
public sealed class ExpanderTests
{
    /// <summary>
    /// The header is the plain quiet button a screen would write by hand: the same size, its words at the expander's edge
    /// and in the accent, and a caret of 16 in their color that follows them by 6.
    /// </summary>
    [Fact]
    public async Task TheHeader_IsThePlainQuietButton_WithItsWordsAndACaretInTheirColorAfterThem()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var expander = new Expander { Header = "More options", Content = new Border { Height = 40 } };
            var byHand = new Button
            {
                Classes = { "tertiary", "plain" },
                HorizontalAlignment = HorizontalAlignment.Left,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = { new TextBlock { Text = "More options", VerticalAlignment = VerticalAlignment.Center }, new Icon { Kind = IconKind.CaretDown, Size = 16, VerticalAlignment = VerticalAlignment.Center } },
                },
            };
            var panel = new StackPanel { Margin = new Thickness(40), Children = { expander, byHand } };
            return ThemedWindow.Read(panel, _ =>
            {
                var header = Header(expander);
                var words = header.GetVisualDescendants().OfType<TextBlock>().Single();
                var caret = Caret(expander);
                var handWords = byHand.GetVisualDescendants().OfType<TextBlock>().Single();
                return (Size: header.Bounds.Size, ByHand: byHand.Bounds.Size, Left: Left(header, expander), WordsLeft: Left(words, expander),
                    Words: (words.Text, words.FontSize, words.FontWeight, Accent: ReferenceEquals(words.Foreground, expander.FindResource("Brush.Accent"))),
                    HandWords: (handWords.Text, handWords.FontSize, handWords.FontWeight, Accent: ReferenceEquals(handWords.Foreground, expander.FindResource("Brush.Accent"))),
                    Caret: (caret.Kind, caret.Bounds.Size, Accent: ReferenceEquals(caret.Foreground, expander.FindResource("Brush.Accent")), After: Left(caret, expander) - Left(words, expander) - words.Bounds.Width),
                    Name: AutomationProperties.GetName(header), expander.Bounds.Height, Hand: header.Cursor?.ToString());
            });
        });

        Assert.Equal(look.ByHand, look.Size);
        Assert.Equal((0, 0), (look.Left, look.WordsLeft));
        Assert.Equal(look.HandWords, look.Words);
        Assert.True(look.Words.Accent);
        Assert.Equal((IconKind.CaretDown, new Size(16, 16), true, 6), look.Caret);
        Assert.Equal(("More options", "Hand"), (look.Name, look.Hand));
        // closed, the expander is as high as its header
        Assert.Equal(look.Size.Height, look.Height);
    }

    /// <summary>A click on the header opens it: the content shows 8 under the header and the caret turns up. A second click closes it.</summary>
    [Fact]
    public async Task AClick_OpensIt_WithTheContent8UnderTheHeader_AndTheCaretTurned()
    {
        var look = await ShowAsync((expander, content) =>
        {
            var header = Header(expander);
            var presenter = header.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First();
            presenter.Transitions = null; // the color at rest, not the fade back to it
            var states = new List<(bool Open, bool Shown, double Gap, bool Turned, bool Quiet)>();
            for (var click = 0; click < 3; click++)
            {
                if (click > 0)
                {
                    Click(header);
                    ((Window)TopLevel.GetTopLevel(header)!).MouseMove(default);
                }

                states.Add((expander.IsExpanded, Shows(content),
                    Shows(content) ? Top(content, expander) - header.Bounds.Height : 0,
                    Turned(expander),
                    ReferenceEquals(presenter.Foreground, expander.FindResource("Brush.Accent"))));
            }

            return states;
        });

        // open, the header keeps the quiet button's words in the accent, and not the look of a switch that is on
        Assert.Equal([(false, false, 0, false, true), (true, true, 8, true, true), (false, false, 0, false, true)], look);
    }

    /// <summary>
    /// The screen's value opens and closes it, and a click writes the new state back to that value. After a click
    /// the expander still follows the screen, which opens it again by itself when a field inside needs attention.
    /// The caret follows each time.
    /// </summary>
    [Fact]
    public async Task IsExpanded_FollowsTheScreensValue_AndAClickWritesItBack()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var screen = new Screen { IsOpen = true };
            var content = new Border { Height = 40 };
            var expander = new Expander { DataContext = screen, Header = "Details", Content = content, [!Expander.IsExpandedProperty] = new Binding(nameof(Screen.IsOpen)) };
            return ThemedWindow.Read(expander, _ =>
            {
                var opened = (expander.IsExpanded, Shows(content), Turned(expander));
                Click(Header(expander));
                var afterClick = (screen.IsOpen, Shows(content), Turned(expander));
                screen.IsOpen = true;
                ((Window)TopLevel.GetTopLevel(expander)!).UpdateLayout();
                return (Opened: opened, AfterClick: afterClick, OpenedAgain: (expander.IsExpanded, Shows(content), Turned(expander)));
            });
        });

        Assert.Equal((true, true, true), look.Opened);
        Assert.Equal((false, false, false), look.AfterClick);
        Assert.Equal((true, true, true), look.OpenedAgain);
    }

    /// <summary>Tab stops on the header and Space opens it, as on any button.</summary>
    [Fact]
    public async Task Tab_StopsOnTheHeader_AndSpaceOpensIt()
    {
        var look = await ShowAsync((expander, content) =>
        {
            var window = (Window)TopLevel.GetTopLevel(expander)!;
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            var onHeader = ReferenceEquals(window.FocusManager?.GetFocusedElement(), Header(expander));
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.UpdateLayout();
            return (onHeader, expander.IsExpanded, Shows(content));
        });

        Assert.Equal((true, true, true), look);
    }

    private sealed class Screen : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _isOpen;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                _isOpen = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsOpen)));
            }
        }
    }

    private static Task<T> ShowAsync<T>(Func<Expander, Border, T> read) =>
        HeadlessApp.RunAsync(() =>
        {
            var content = new Border { Height = 40 };
            var expander = new Expander { Header = "More options", Content = content, Margin = new Thickness(40) };
            return ThemedWindow.Read(expander, _ => read(expander, content));
        });

    /// <summary>Content that was never shown is not built yet, and has no parent to hide it.</summary>
    private static bool Shows(Visual content) => content.IsAttachedToVisualTree() && content.IsEffectivelyVisible;

    private static ToggleButton Header(Expander expander) => expander.GetVisualDescendants().OfType<ToggleButton>().Single(button => button.Name == "PART_Header");

    private static Icon Caret(Expander expander) => expander.GetVisualDescendants().OfType<Icon>().Single(icon => icon.Name == "PART_Caret");

    private static bool Turned(Expander expander) => Caret(expander).RenderTransform is { } turn && turn.Value == Matrix.CreateRotation(Math.PI);

    private static void Click(Button button)
    {
        var window = (Window)TopLevel.GetTopLevel(button)!;
        window.UpdateLayout();
        var middle = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        window.UpdateLayout();
    }

    private static double Left(Visual control, Visual owner) => control.TranslatePoint(default, owner)!.Value.X;

    private static double Top(Visual control, Visual owner) => control.TranslatePoint(default, owner)!.Value.Y;
}
