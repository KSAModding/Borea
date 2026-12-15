using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Borea.App.Views;
using CommunityToolkit.Mvvm.Input;
using Path = Avalonia.Controls.Shapes.Path;

namespace Borea.App.Tests.Views;

/// <summary>
/// The breadcrumb: an arrow back when the page is under another, the icon of the section, the links with a "/"
/// between them and the name of the page, 4 apart in a row 24 high, and what the page adds after them.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class BreadcrumbTests
{
    [Fact]
    public async Task Row_ShowsTheArrowTheIconTheLinksAndTheName_InThatOrder_4Apart()
    {
        var (height, pieces) = await RenderAsync(back: true, showsBack: true, (row, _) => (row.Bounds.Height, Pieces(row)));

        Assert.Equal(24, height);
        Assert.Equal(["arrow", "icon", "link Library", "/", "link My game", "/", "name Content"], pieces.Select(piece => piece.What));
        for (var index = 1; index < pieces.Count; index++)
            Assert.Equal(4, pieces[index].Bounds.X - pieces[index - 1].Bounds.Right, 0.5);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Row_WithoutAWayBack_StartsWithTheIcon(bool back, bool showsBack)
    {
        var pieces = await RenderAsync(back, showsBack, (row, _) => Pieces(row));

        Assert.Equal("icon", pieces[0].What);
        Assert.Equal(0, pieces[0].Bounds.X, 0.5);
    }

    /// <summary>The arrow follows its page: Steward's shows while a review is open and goes when it closes.</summary>
    [Fact]
    public async Task Arrow_ComesAndGoes_WithShowsBack()
    {
        var seen = await RenderAsync(back: true, showsBack: false, (row, _) =>
        {
            var first = new List<string> { Pieces(row)[0].What };
            row.ShowsBack = true;
            row.UpdateLayout();
            first.Add(Pieces(row)[0].What);
            row.ShowsBack = false;
            row.UpdateLayout();
            first.Add(Pieces(row)[0].What);
            return first;
        });

        Assert.Equal(["icon", "arrow", "icon"], seen);
    }

    /// <summary>The keys work as they did on the hand-built rows: Tab stops on the arrow and every link, Enter runs one, and the arrow keys move the focus nowhere.</summary>
    [Fact]
    public async Task Tab_StopsOnTheArrowAndEveryLink_EnterRunsIt_AndTheArrowKeysMoveNothing()
    {
        var (stops, afterArrows, ran) = await RenderAsync(back: true, showsBack: true, (row, log) =>
        {
            var window = (Window)TopLevel.GetTopLevel(row)!;
            string Focused() => window.FocusManager?.GetFocusedElement() switch
            {
                Button { Name: "PART_Back" } => "arrow",
                Button { Name: "PART_Link" } link => link.FindAncestorOfType<Crumb>()!.Text ?? "",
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
                Press(PhysicalKey.ArrowRight);
                Press(PhysicalKey.ArrowLeft);
                afterArrows.Add(Focused());
            }

            Press(PhysicalKey.Enter);
            return (stops, afterArrows, log.ToList());
        });

        Assert.Equal(["arrow", "Library", "My game"], stops);
        Assert.Equal(["arrow", "Library", "My game"], afterArrows);
        Assert.Equal(["My game"], ran);
    }

    [Fact]
    public async Task Links_RunTheirCommands_AndTheArrowRunsTheWayBack()
    {
        var ran = await RenderAsync(back: true, showsBack: true, (row, log) =>
        {
            foreach (var button in row.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible))
                Click(button);
            return log.ToList();
        });

        Assert.Equal(["back", "Library", "My game"], ran);
    }

    [Fact]
    public async Task End_TakesTheDataOfTheRow_AndFollowsTheCrumbs()
    {
        var (words, endX, lastRight) = await RenderAsync(back: false, showsBack: true, (row, _) =>
        {
            var end = (TextBlock)row.End!;
            var last = Pieces(row)[^1];
            return (end.Text, end.TranslatePoint(default, row)!.Value.X, last.Bounds.Right);
        });

        Assert.Equal("from the data", words);
        Assert.True(endX >= lastRight, $"The end starts at {endX}, before the last crumb ends at {lastRight}.");
    }

    /// <summary>Library / My game / Content, with a hidden crumb between the last two, and a text at the end bound to the data of the row.</summary>
    private static Task<T> RenderAsync<T>(bool back, bool showsBack, Func<Breadcrumb, List<string>, T> read) =>
        HeadlessApp.RunAsync(() =>
        {
            var log = new List<string>();
            var end = new TextBlock();
            end.Bind(TextBlock.TextProperty, new Binding("."));
            var row = new Breadcrumb
            {
                BackCommand = back ? new RelayCommand(() => log.Add("back")) : null,
                BackText = "Back",
                ShowsBack = showsBack,
                End = end,
                DataContext = "from the data",
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            };
            row.Items.Add(new Crumb { Icon = Geometry.Parse("M 0 0 L 24 24"), Text = "Library", Command = new RelayCommand(() => log.Add("Library")) });
            row.Items.Add(new Crumb { Text = "My game", Command = new RelayCommand(() => log.Add("My game")) });
            row.Items.Add(new Crumb { Text = "Hidden", IsVisible = false });
            row.Items.Add(new Crumb { Text = "Content" });

            var window = new Window { Width = 800, Height = 200, Content = new StackPanel { Children = { row } } };
            window.Show();
            try
            {
                window.UpdateLayout();
                return Task.FromResult(read(row, log));
            }
            finally
            {
                window.Close();
            }
        });

    /// <summary>The visible pieces of the crumbs and the arrow, from the left, with their bounds in the row.</summary>
    private static List<(string What, Rect Bounds)> Pieces(Breadcrumb row)
    {
        var pieces = new List<(string, Rect)>();
        foreach (var control in row.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible))
        {
            var what = control switch
            {
                Button { Name: "PART_Back" } => "arrow",
                Path { Name: "PART_Icon" } => "icon",
                Button { Name: "PART_Link" } link => $"link {link.FindAncestorOfType<Crumb>()!.Text}",
                TextBlock { Name: "PART_Separator" } => "/",
                TextBlock { Name: "PART_Name" } name => $"name {name.Text}",
                _ => null,
            };
            if (what is not null)
                pieces.Add((what, new Rect(control.TranslatePoint(default, row)!.Value, control.Bounds.Size)));
        }

        return pieces.OrderBy(piece => piece.Item2.X).ToList();
    }

    private static void Click(Control control)
    {
        var root = TopLevel.GetTopLevel(control)!;
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), root)!.Value;
        root.MouseDown(center, MouseButton.Left);
        root.MouseUp(center, MouseButton.Left);
    }
}
