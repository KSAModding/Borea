using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>The multi-select: the box of a select that opens whatever a screen writes.</summary>
public sealed class MultiSelectTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ItsBoxWordsAndCaretStandWhereASelectsDo(bool small)
    {
        var (select, multi) = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { PlaceholderText = "Exact license", Width = 200 };
            var multi = new MultiSelect { Content = "Exact license", Width = 200 };
            select.Classes.Set("small", small);
            multi.Classes.Set("small", small);
            return ThemedWindow.Read(new StackPanel { Children = { select, multi } }, _ => (
                Places(select, select.GetVisualDescendants().OfType<PathIcon>().Single()),
                Places(multi, multi.GetVisualDescendants().OfType<Icon>().Single(icon => icon.Kind == IconKind.CaretDown))));
        });

        Assert.Equal(small ? 32 : 38, select.Height);
        Assert.Equal(select, multi);
    }

    [Fact]
    public async Task WhileEmpty_ItsWordsAreAsFaintAsASelectsPlaceholder()
    {
        var (placeholder, empty, chosen) = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { PlaceholderText = "Exact license" };
            var multi = new MultiSelect { Classes = { "empty" }, Content = "Exact license" };
            return ThemedWindow.Read(new StackPanel { Children = { select, multi } }, _ =>
            {
                var words = multi.GetVisualDescendants().OfType<ContentPresenter>().Single();
                var faint = words.Opacity;
                multi.Classes.Remove("empty");
                return (select.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Exact license").Opacity, faint, words.Opacity);
            });
        });

        Assert.Equal(placeholder, empty);
        Assert.Equal(1, chosen);
    }

    /// <summary>The x runs the screen's command and leaves the flyout closed. It is gone while the box is empty.</summary>
    [Fact]
    public async Task WithAClearCommand_ItShowsAnXUnlessItIsEmpty_ThatRunsIt()
    {
        var seen = await HeadlessApp.RunAsync(() =>
        {
            var command = new Counter();
            var flyout = new Flyout { Content = new TextBlock { Text = "MIT" } };
            var multi = new MultiSelect { Content = "MIT", Width = 200, Flyout = flyout, ClearCommand = command, ClearText = "Clear the licenses" };
            return ThemedWindow.Read(new StackPanel { Children = { multi } }, _ =>
            {
                var window = (Window)TopLevel.GetTopLevel(multi)!;
                var clear = Clear(multi);
                var chosen = clear.IsEffectivelyVisible;
                var middle = clear.TranslatePoint(new Point(12, 12), window)!.Value;
                window.MouseDown(middle, MouseButton.Left);
                window.MouseUp(middle, MouseButton.Left);
                multi.Classes.Add("empty");
                return (chosen, command.Runs, flyout.IsOpen, Empty: clear.IsEffectivelyVisible, Tip: ToolTip.GetTip(clear), clear.Focusable);
            });
        });

        Assert.Equal((true, 1, false, false, "Clear the licenses", false), seen);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ItsX_StandsWhereASelectsDoes(bool small)
    {
        var (select, multi) = await HeadlessApp.RunAsync(() =>
        {
            var select = new ComboBox { ItemsSource = new[] { "MIT" }, SelectedIndex = 0, Width = 200 };
            var multi = new MultiSelect { Content = "MIT", ClearCommand = new Counter(), Width = 200 };
            ClearButton.SetText(select, "Clear");
            select.Classes.Set("small", small);
            multi.Classes.Set("small", small);
            return ThemedWindow.Read(new StackPanel { Children = { select, multi } }, _ => (
                (select.Bounds.Height, Clear(select).TranslatePoint(default, select)!.Value),
                (multi.Bounds.Height, Clear(multi).TranslatePoint(default, multi)!.Value)));
        });

        Assert.Equal(select, multi);
    }

    [Fact]
    public async Task WithoutAClearCommand_ItShowsNoX()
    {
        var shown = await HeadlessApp.RunAsync(() => ThemedWindow.Read(new MultiSelect { Content = "MIT" }, multi => Clear(multi).IsVisible));

        Assert.False(shown);
    }

    private static ClearButton Clear(Control field) => field.GetVisualDescendants().OfType<ClearButton>().Single();

    /// <summary>A command that counts how often it ran.</summary>
    private sealed class Counter : ICommand
    {
        public int Runs { get; private set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Runs++;
    }

    private static (double Height, Point Words, Point Caret) Places(Control field, Control caret)
    {
        var words = field.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Exact license");
        return (field.Bounds.Height, words.TranslatePoint(default, field)!.Value,
            caret.TranslatePoint(new Point(caret.Bounds.Width / 2, caret.Bounds.Height / 2), field)!.Value);
    }
}
