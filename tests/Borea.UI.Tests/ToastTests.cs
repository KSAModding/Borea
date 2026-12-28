using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The toast: a card that floats over the window with an icon in the color of its status, a title, a message, a close
/// button and the buttons a screen writes.
/// </summary>
public sealed class ToastTests
{
    [Fact]
    public async Task ItIsACardThatFloats_TheCardsColorAndCorner_AThinLine_AndTheSmallShadow()
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Toast { Classes = { "positive" }, Title = "Added to Main" }, toast =>
        {
            var box = Box(toast);
            toast.TryFindResource("Shadow.Small", toast.ActualThemeVariant, out var shadow);
            return (box.Background, box.BorderBrush, box.BorderThickness, box.CornerRadius, box.BoxShadow, Clips: box.ClipToBounds || toast.ClipToBounds,
                Surface: toast.FindResource("Brush.Surface"), Line: toast.FindResource("Brush.BorderStrong"), Large: toast.FindResource("Radius.Large"),
                Shadow: shadow, Icon: In(Part<Icon>(toast, "PART_Icon"), toast), Title: In(Part<TextBlock>(toast, "PART_Title"), toast),
                Part<TextBlock>(toast, "PART_Title").FontWeight, Message: Part<TextBlock>(toast, "PART_Message").IsVisible);
        }));

        Assert.Same(look.Surface, look.Background);
        Assert.Same(look.Line, look.BorderBrush);
        Assert.Equal(new Thickness(1), look.BorderThickness);
        Assert.Equal(look.Large, look.CornerRadius);
        // a clip would cut the shadow off
        Assert.Equal(look.Shadow, look.BoxShadow);
        Assert.Equal(1, look.BoxShadow.Count);
        Assert.False(look.Clips);
        // 16 from the left and 12 from the top, inside the line
        Assert.Equal(new Point(17, 13), look.Icon.TopLeft);
        Assert.Equal(12, look.Title.Left - look.Icon.Right);
        Assert.InRange(look.Title.Center.Y - look.Icon.Center.Y, -1, 1);
        Assert.Equal(FontWeight.SemiBold, look.FontWeight);
        Assert.False(look.Message);
    }

    /// <summary>The status colors the icon and sets which one it is; the words stay in the text colors.</summary>
    [Theory]
    [InlineData("positive", "Brush.Positive", IconKind.CheckCircle)]
    [InlineData("warning", "Brush.Warning", IconKind.Warning)]
    [InlineData("danger", "Brush.Danger", IconKind.Warning)]
    public async Task AStatus_ColorsTheIcon_AndSetsWhichOne(string status, string color, IconKind kind)
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Toast { Classes = { status }, Title = "Install stopped", Message = "2 of 5 mods installed" }, toast =>
        {
            var icon = Part<Icon>(toast, "PART_Icon");
            Color Of(object? brush) => ((ISolidColorBrush)brush!).Color;
            return (icon.Kind, icon.Foreground, Expected: toast.FindResource(color), Title: Of(Part<TextBlock>(toast, "PART_Title").Foreground),
                Message: Part<TextBlock>(toast, "PART_Message").Foreground, Text: Of(toast.FindResource("Brush.Text")), Grey: toast.FindResource("Brush.TextSecondary"));
        }));

        Assert.Equal(kind, look.Kind);
        Assert.Same(look.Expected, look.Foreground);
        Assert.Equal(look.Text, look.Title);
        Assert.Same(look.Grey, look.Message);
    }

    [Fact]
    public async Task AnIconAScreenWrites_TakesThePlaceOfTheStatuss_InItsColor()
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Toast { Classes = { "warning" }, Icon = IconKind.StopCircle, Title = "Install stopped" }, toast =>
            (Part<Icon>(toast, "PART_Icon").Kind, Part<Icon>(toast, "PART_Icon").Foreground, Warning: toast.FindResource("Brush.Warning"))));

        Assert.Equal(IconKind.StopCircle, look.Kind);
        Assert.Same(look.Warning, look.Foreground);
    }

    [Fact]
    public async Task TheMessage_StandsUnderTheTitle_AndEndsAfterThreeLines()
    {
        var words = string.Join(' ', Enumerable.Repeat("The download stopped: the host did not answer.", 8));
        var look = await HeadlessApp.RunAsync(() => Show(new Toast { Classes = { "danger" }, Title = "Could not install KittenTools", Message = words }, toast =>
        {
            var message = Part<TextBlock>(toast, "PART_Message");
            return (message.IsVisible, Lines: message.TextLayout.TextLines.Count, message.TextTrimming, message.FontSize,
                Gap: In(message, toast).Top - In(Part<TextBlock>(toast, "PART_Title"), toast).Bottom);
        }));

        Assert.True(look.IsVisible);
        Assert.Equal(3, look.Lines);
        Assert.Equal(TextTrimming.CharacterEllipsis, look.TextTrimming);
        Assert.Equal(12, look.FontSize);
        Assert.Equal(4, look.Gap);
    }

    [Fact]
    public async Task TheButtons_StandUnderTheWords_8Apart_AndTheirRowTakesNoRoomWhileNoneShows()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var details = new Button { Classes = { "secondary" }, Content = "Details", IsVisible = false };
            var open = new Button { Classes = { "secondary" }, Content = "Open", IsVisible = false };
            var toast = new Toast { Classes = { "danger" }, Title = "Could not install KittenTools", Actions = { details, open } };
            return Show(toast, _ =>
            {
                var title = Part<TextBlock>(toast, "PART_Title");
                var without = toast.Bounds.Height;
                details.IsVisible = true;
                open.IsVisible = true;
                toast.UpdateLayout();
                var with = (toast.Bounds.Height, Details: In(details, toast), Open: In(open, toast), Title: In(title, toast));
                open.IsVisible = false;
                details.IsVisible = false;
                toast.UpdateLayout();
                return (Without: without, With: with, Again: toast.Bounds.Height);
            });
        });

        Assert.Equal(look.Without, look.Again);
        Assert.Equal(look.Without + 12 + look.With.Details.Height, look.With.Height);
        Assert.Equal(look.With.Title.Left, look.With.Details.Left);
        Assert.Equal(8, look.With.Open.Left - look.With.Details.Right);
        Assert.Equal(look.With.Details.Top, look.With.Open.Top);
        // 12 under the buttons, inside the line
        Assert.Equal(13, look.With.Height - look.With.Details.Bottom);
    }

    [Fact]
    public async Task ButtonsThatShowByTheScreensData_ReadIt_WhileTheirRowIsHidden()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var state = new State();
            var details = new Button { Classes = { "secondary" }, Content = "Show details", [!Visual.IsVisibleProperty] = new Binding(nameof(State.Shows)) };
            var toast = new Toast { Classes = { "danger" }, Title = "Could not install", Actions = { details } };
            return ThemedWindow.Read(new StackPanel { Width = 360, DataContext = state, Children = { toast } }, _ =>
            {
                var hidden = (details.IsVisible, Row: toast.Classes.Contains(":actions"), toast.Bounds.Height, Parent: details.Parent?.Parent == toast);
                state.Shows = true;
                toast.UpdateLayout();
                return (Hidden: hidden, Shown: (details.IsEffectivelyVisible, Row: toast.Classes.Contains(":actions"), toast.Bounds.Height));
            });
        });

        Assert.True(look.Hidden.Parent);
        Assert.Equal((false, false), (look.Hidden.IsVisible, look.Hidden.Row));
        Assert.Equal((true, true), (look.Shown.IsEffectivelyVisible, look.Shown.Row));
        Assert.True(look.Shown.Height > look.Hidden.Height);
    }

    [Fact]
    public async Task WithNoStatus_TheToastHasNoIcon_AndItsWordsStartAtItsEdge()
    {
        var look = await HeadlessApp.RunAsync(() => Show(new Toast { Title = "Copied" }, toast =>
            (Part<Icon>(toast, "PART_Icon").IsVisible, In(Part<TextBlock>(toast, "PART_Title"), toast).Left)));

        Assert.False(look.IsVisible);
        Assert.Equal(17, look.Left);
    }

    [Fact]
    public async Task TheCloseButton_StandsAtTheEnd_WithItsX16FromTheEdge_AndRunsItsCommand()
    {
        var look = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            return Show(new Toast { Classes = { "positive" }, Title = "MeasureTools added to Main", CloseCommand = command, CloseText = "Close" }, toast =>
            {
                var close = Part<Button>(toast, "PART_CloseButton");
                var x = close.GetVisualDescendants().OfType<Icon>().Single();
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(close)).Invoke();
                return (Look: close.Classes.Contains("icon"), Name: AutomationProperties.GetName(close), x.Kind, X: In(x, toast), toast.Bounds.Width,
                    Icon: In(Part<Icon>(toast, "PART_Icon"), toast), command.Runs);
            });
        });

        Assert.True(look.Look);
        Assert.Equal(("Close", IconKind.X), (look.Name, look.Kind));
        Assert.Equal(17, look.Width - look.X.Right);
        Assert.InRange(look.X.Center.Y - look.Icon.Center.Y, -1, 1);
        Assert.Equal(1, look.Runs);
    }

    /// <summary>Shows the toast 360 wide, as the app's stack of toasts is.</summary>
    private static T Show<T>(Toast toast, Func<Toast, T> read) =>
        ThemedWindow.Read(new StackPanel { Width = 360, Children = { toast } }, _ => read(toast));

    private static Rect In(Visual visual, Visual toast) => new(visual.TranslatePoint(default, toast)!.Value, visual.Bounds.Size);

    private static Border Box(Toast toast) => toast.GetVisualDescendants().OfType<Border>().First();

    private static T Part<T>(Toast toast, string name)
        where T : Control => toast.GetVisualDescendants().OfType<T>().Single(part => part.Name == name);

    private sealed class State : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _shows;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public bool Shows
        {
            get => _shows;
            set
            {
                _shows = value;
                PropertyChanged?.Invoke(this, new(nameof(Shows)));
            }
        }
    }

    private sealed class Counter : ICommand
    {
        public int Runs { get; private set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Runs++;
    }
}
