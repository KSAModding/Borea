using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Borea.UI.Tests;

/// <summary>
/// The table: a box with a line around it, cut at its corners, and a strip at its top that holds the header. The
/// rows under the strip are what a screen writes.
/// </summary>
public sealed class TableTests
{
    /// <summary>The box has the strong line and a corner of 16, the strip is see-through with 16 and 12 inside and a line under it, edge to edge, and 4 stay free under the rows.</summary>
    [Fact]
    public async Task ATable_HasALineAround_ACornerOf16_AndAStripAtItsTop()
    {
        var look = await ShowAsync(() => new Table { Header = "Mods", Content = Rows() }, table =>
        {
            var box = Box(table);
            var strip = Strip(table);
            var rows = (Control)table.Content!;
            return (Line: ReferenceEquals(box.BorderBrush, table.FindResource("Brush.BorderStrong")), box.BorderThickness, box.CornerRadius,
                Cut: rows.GetVisualAncestors().TakeWhile(visual => visual != table).Any(visual => visual.Clip is not null),
                Filled: ReferenceEquals(strip.Background, table.FindResource("Brush.Strip")), strip.Padding,
                Divider: ReferenceEquals(strip.BorderBrush, table.FindResource("Brush.Divider")), Under: strip.BorderThickness,
                StripAt: Place(strip, table), RowsAt: Place(rows, table), table.Bounds.Size);
        });

        Assert.True(look.Line);
        Assert.Equal((new Thickness(1), new CornerRadius(16)), (look.BorderThickness, look.CornerRadius));
        Assert.True(look.Cut);
        Assert.True(look.Filled);
        Assert.Equal(new Thickness(16, 12), look.Padding);
        Assert.Equal((true, new Thickness(0, 0, 0, 1)), (look.Divider, look.Under));
        // the strip and the rows reach the line at both sides, and the row's place for a line above it is cut off
        Assert.Equal(new Rect(1, 1, 298, look.StripAt.Height), look.StripAt);
        Assert.Equal(new Rect(1, look.StripAt.Bottom - 1, 298, 40), look.RowsAt);
        Assert.Equal(new Size(300, look.RowsAt.Bottom + 4 + 1), look.Size);
    }

    /// <summary>A header that is words shows as body text, grey, with 16 at its sides and 12 above and below, and on a second line when the table is narrow.</summary>
    [Fact]
    public async Task AHeaderOfWords_IsGreyBodyText_ThatWraps()
    {
        var look = await ShowAsync(() => new Table { Header = "The mods this update changes, newest first", Content = Rows() }, table =>
        {
            var strip = Strip(table);
            var words = Texts(strip).Single();
            return (words.Text, words.FontSize, Grey: ReferenceEquals(words.Foreground, table.FindResource("Brush.TextSecondary")), Lines: words.TextLayout.TextLines.Count,
                At: Place(words, table), Strip: Place(strip, table));
        }, width: 200);

        Assert.Equal(("The mods this update changes, newest first", 14, true), (look.Text, look.FontSize, look.Grey));
        Assert.True(look.Lines > 1, $"the header is on {look.Lines} line");
        Assert.Equal(look.Strip.Deflate(StripRoom), look.At);
    }

    /// <summary>
    /// Tables whose strips are alike share a template for the header: the strip shows what the template builds, with
    /// the header as its data, in place of the grey words.
    /// </summary>
    [Fact]
    public async Task AHeaderTemplate_BuildsTheStrip_FromTheHeader()
    {
        var look = await ShowAsync(() => new Table
        {
            Header = "Vehicles",
            HeaderTemplate = new FuncDataTemplate<string>((_, _) => new Grid { Name = "Columns", Children = { new TextBlock { [!TextBlock.TextProperty] = new Avalonia.Data.Binding() } } }),
            Content = Rows(),
        }, table =>
        {
            var strip = Strip(table);
            var columns = strip.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "Columns");
            return (strip.IsVisible, Words: Texts(strip).Select(words => (words.Text, Grey: words.Classes.Contains("secondary"))).ToList(),
                At: Place(columns, table), Strip: Place(strip, table));
        });

        Assert.True(look.IsVisible);
        Assert.Equal([("Vehicles", false)], look.Words);
        Assert.Equal(look.Strip.Deflate(StripRoom), look.At);
    }

    /// <summary>A header a screen writes shows in the strip as it is, and reads the screen's data as the table's own child.</summary>
    [Fact]
    public async Task AHeaderAScreenWrites_ShowsInTheStrip_AndReadsTheScreensData()
    {
        var look = await ShowAsync(() =>
        {
            var name = new TextBlock();
            name.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding());
            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { name, new Button { [Grid.ColumnProperty] = 1, Content = "Show all" } } };
            return new Table { DataContext = "Screenshots", Header = header, Content = Rows() };
        }, table =>
        {
            var header = (Grid)table.Header!;
            var strip = Strip(table);
            return (Owned: ReferenceEquals(header.GetLogicalParent(), table), ((TextBlock)header.Children[0]).Text,
                Inside: header.GetVisualAncestors().Contains(strip), At: Place(header, table), Strip: Place(strip, table));
        });

        Assert.Equal((true, "Screenshots"), (look.Owned, look.Text));
        Assert.True(look.Inside);
        Assert.Equal(look.Strip.Deflate(StripRoom), look.At);
    }

    /// <summary>
    /// The table cuts off the line above its first row, whether that row is alone, in a list or in a list that picks
    /// one: the strip has its own line, and without a strip the row stands at the table's edge. The next row keeps its line.
    /// </summary>
    [Theory]
    [InlineData("Mods")]
    [InlineData(null)]
    public async Task TheLineAboveTheFirstRow_IsCutOff(string? header)
    {
        static TableRow Row() => new() { Children = { new TextBlock { Text = "Alpha" } } };
        foreach (var content in new Func<Control>[]
        {
            () => new StackPanel { Children = { Row(), Row() } },
            () => new ItemsControl { ItemsSource = new[] { "Alpha", "Beta" }, ItemTemplate = new FuncDataTemplate<string>((_, _) => Row()) },
            () => new ListBox { Classes = { "radio-rows" }, ItemsSource = new[] { "Alpha", "Beta" } },
        })
        {
            var (shown, first, second, line) = await ShowAsync(() => new Table { Header = header, Content = content() }, table =>
            {
                var rows = table.GetVisualDescendants().OfType<Border>().Where(border => border is TableRow || border.Classes.Contains("table-row")).ToList();
                var cut = rows[0].GetVisualAncestors().OfType<Border>().Single(border => border.Name == "PART_Rows");
                return (Place(cut.Child!, table).Y + cut.Child!.Clip!.Bounds.Y, Place(rows[0], table).Y, Place(rows[1], table).Y, rows[1].BorderThickness.Top);
            });

            Assert.Equal(shown - 1, first);
            Assert.True(second > shown);
            Assert.Equal(1, line);
        }
    }

    /// <summary>A table without a header has no strip: its rows start at the line, which stands in for the one above the first row.</summary>
    [Fact]
    public async Task WithoutAHeader_ThereIsNoStrip()
    {
        var look = await ShowAsync(() => new Table { Content = Rows() }, table => (Strip(table).IsVisible, RowsAt: Place((Control)table.Content!, table), table.Bounds.Size));

        Assert.False(look.IsVisible);
        Assert.Equal(new Rect(1, 0, 298, 40), look.RowsAt);
        Assert.Equal(new Size(300, look.RowsAt.Bottom + 4 + 1), look.Size);
    }

    /// <summary>The table's padding is room inside its line, around the strip and the rows together.</summary>
    [Fact]
    public async Task Padding_IsRoomInsideTheLine_AroundTheStripAndTheRows()
    {
        var look = await ShowAsync(() => new Table { Padding = new Thickness(8, 2, 6, 10), Header = "Mods", Content = Rows() },
            table => (StripAt: Place(Strip(table), table), RowsAt: Place((Control)table.Content!, table), table.Bounds.Height));

        Assert.Equal((new Point(9, 3), 300 - 2 - 8 - 6), (look.StripAt.TopLeft, look.StripAt.Width));
        Assert.Equal((9, look.StripAt.Bottom - 1, look.StripAt.Width), (look.RowsAt.X, look.RowsAt.Y, look.RowsAt.Width));
        Assert.Equal(look.RowsAt.Bottom + 10 + 1, look.Height);
    }

    /// <summary>A row has the divider above it, with 16 at the sides and 8 above and below, and so has a Border with the class table-row.</summary>
    [Fact]
    public async Task ARow_HasTheDividerAbove_AndItsPadding()
    {
        foreach (var create in new Func<Border>[] { () => new TableRow(), () => new Border { Classes = { "table-row" } } })
        {
            var look = await HeadlessApp.RunAsync(() => ThemedWindow.Read(create(), row =>
                (Divider: ReferenceEquals(row.BorderBrush, row.FindResource("Brush.Divider")), row.BorderThickness, row.Padding)));

            Assert.Equal((true, new Thickness(0, 1, 0, 0), new Thickness(16, 8)), look);
        }
    }

    /// <summary>The names of the columns are the strip, and each name starts where the cells of its column start, in every row.</summary>
    [Fact]
    public async Task Columns_LineUpTheirNamesWithTheCellsOfEveryRow()
    {
        var look = await ShowAsync(() => Columned(new StackPanel { Children = { Row("1.0", "stable", "Add"), Row("12.0.4", "testing release", "Replace") } }), table =>
        {
            var strip = Strip(table);
            return (strip.IsVisible, Names: Shown(strip), Rows: Rows(table).Select(Shown).ToList(), First: Place(Texts(strip)[0], table).TopLeft,
                Grey: Texts(strip).All(name => ReferenceEquals(name.Foreground, table.FindResource("Brush.TextSecondary"))));
        });

        Assert.True(look.IsVisible);
        Assert.True(look.Grey);
        Assert.Equal(["Version", "Channel", null], look.Names.Select(name => name.Text));
        Assert.Equal(new Point(17, 13), look.First);
        // 60 for the first column and 16 before the next cell, the widest of all rows for the last, and the room that is left for the one between
        Assert.All(look.Rows, row => Assert.Equal(look.Names.Select(name => name.X), row.Select(cell => cell.X)));
        Assert.Equal([17, 93], look.Names.Take(2).Select(name => name.X));
        Assert.Equal(["1.0", "stable", "Add"], look.Rows[0].Select(cell => cell.Text));
    }

    /// <summary>A hidden column hides its name and its cells, its width goes to the column that takes the room that is left, and has all of it back when it shows again.</summary>
    [Fact]
    public async Task AHiddenColumn_TakesItsCellsWithIt_AndBringsThemBack()
    {
        var look = await ShowAsync(() => Columned(new StackPanel { Children = { Row("1.0", "stable", "Add") } }), table =>
        {
            List<string?> Cells() => [.. Texts(Strip(table)).Concat(Texts(Rows(table)[0])).Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
            double Channel() => Place(Texts(Rows(table)[0])[1], table).X;
            table.Columns[0].IsVisible = false;
            table.UpdateLayout();
            var hidden = (Cells(), Channel());
            // a row that leaves the table and comes back meanwhile
            var rows = (StackPanel)table.Content!;
            var row = rows.Children[0];
            rows.Children.Clear();
            rows.Children.Add(row);
            table.Columns[0].IsVisible = true;
            table.UpdateLayout();
            return (Hidden: hidden, Back: (Cells(), Channel()));
        });

        Assert.Equal(["Channel", null, "stable", "Add"], look.Hidden.Item1);
        Assert.Equal(17, look.Hidden.Item2);
        Assert.Equal(["Version", "Channel", null, "1.0", "stable", "Add"], look.Back.Item1);
        Assert.Equal(93, look.Back.Item2);
    }

    /// <summary>A hidden column that takes the room that is left still takes it, so the columns after it stay where they are.</summary>
    [Fact]
    public async Task AHiddenColumnThatTakesTheRest_KeepsItsRoom()
    {
        var (before, hidden, isShown) = await ShowAsync(() => Columned(new StackPanel { Children = { Row("1.0", "stable", "Add") } }), table =>
        {
            var cells = Texts(Rows(table)[0]);
            var at = Place(cells[2], table).X;
            table.Columns[1].IsVisible = false;
            table.UpdateLayout();
            return (at, Place(cells[2], table).X, cells[1].IsVisible);
        });

        Assert.False(isShown);
        Assert.True(before > 200);
        Assert.Equal(before, hidden);
    }

    /// <summary>A column that is taken away while it is hidden leaves the others in line.</summary>
    [Fact]
    public async Task ARemovedColumn_LeavesTheOthersInLine()
    {
        var names = await ShowAsync(() =>
        {
            var table = Columned(new StackPanel { Children = { Row("1.0", "stable", "Add") } });
            table.Styles.Add(new Avalonia.Styling.Style(selector => Avalonia.Styling.Selectors.Class(Avalonia.Styling.Selectors.OfType<TableColumn>(selector), "hidden")) { Setters = { new Avalonia.Styling.Setter(TableColumn.IsVisibleProperty, false) } });
            table.Columns[2].Classes.Add("hidden");
            return table;
        }, table =>
        {
            table.Columns.RemoveAt(2);
            table.UpdateLayout();
            return Texts(Strip(table)).Concat(Texts(Rows(table)[0])).Where(text => text.IsEffectivelyVisible).Select(text => (text.Text, Place(text, table).X)).ToList();
        });

        Assert.Equal([("Version", 17), ("Channel", 93), ("1.0", 17), ("stable", 93)], names);
    }

    /// <summary>A cell that the screen hides stays hidden while its column shows.</summary>
    [Fact]
    public async Task ACellTheScreenHides_StaysHidden_WhenItsColumnComesBack()
    {
        var shown = await ShowAsync(() =>
        {
            var row = Row("1.0", "stable", "Add");
            row.Children[1].IsVisible = false;
            return Columned(new StackPanel { Children = { row } });
        }, table =>
        {
            table.Columns[1].IsVisible = false;
            table.Columns[1].IsVisible = true;
            return Texts(Rows(table)[0])[1].IsVisible;
        });

        Assert.False(shown);
    }

    /// <summary>Columns without a name leave the strip to the header.</summary>
    [Fact]
    public async Task ColumnsWithoutNames_KeepTheHeader()
    {
        var words = await ShowAsync(() =>
        {
            var table = new Table { Header = "Backups", Content = Row("Orbit", "2 MB") };
            table.Columns.AddRange([new TableColumn { Width = GridLength.Star }, new TableColumn { Width = GridLength.Auto }]);
            return table;
        }, table => Texts(Strip(table)).Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList());

        Assert.Equal(["Backups"], words);
    }

    /// <summary>A row is at least 40 high with its cells in the middle, and what it says below them takes the whole width, each part 8 below the one before it.</summary>
    [Fact]
    public async Task ATableRow_CentersItsCells_AndShowsItsDetailsBelowThem()
    {
        var look = await ShowAsync(() =>
        {
            var row = Row("1.0", "stable", "Add");
            row.Children.RemoveAt(2);
            row.Children.Add(new Border { Height = 32, Width = 20 });
            row.Details.AddRange([new Border { Height = 20 }, new Border { Height = 30, IsVisible = false }, new Border { Height = 10 }]);
            return Columned(new StackPanel { Children = { row, Row("1.1", "stable", "Add") } });
        }, table =>
        {
            var rows = Rows(table);
            var cell = Texts(rows[0])[0];
            return (Middle: Place(cell, rows[0]).Center.Y, Details: Place(rows[0].Details[0], rows[0]), Last: Place(rows[0].Details[2], rows[0]), rows[0].Padding, rows[0].BorderThickness, Second: rows[1].Bounds.Height);
        });

        Assert.Equal((new Thickness(16, 8), new Thickness(0, 1, 0, 0)), (look.Padding, look.BorderThickness));
        Assert.Equal(1 + 8 + 16, look.Middle, 0.51);
        Assert.Equal(new Rect(16, 1 + 8 + 32 + 8, 298 - 32, 20), look.Details);
        Assert.Equal(new Rect(16, look.Details.Bottom + 8, 298 - 32, 10), look.Last);
        Assert.Equal(40, look.Second);
    }

    /// <summary>A cell stands 16 after the one before it, and a column whose cells do not show takes no room.</summary>
    [Fact]
    public async Task AnEmptyColumn_TakesNoRoom()
    {
        var look = await ShowAsync(() =>
        {
            var table = new Table { Header = "Mods", Content = new StackPanel { Children = { Row("Alpha", "Detached", "1 MB"), Row("Beta", "Detached", "2 MB") } } };
            table.Columns.AddRange([new TableColumn { Width = GridLength.Star }, new TableColumn { Width = GridLength.Auto }, new TableColumn { Width = GridLength.Auto }]);
            return table;
        }, table =>
        {
            var cells = Rows(table).Select(row => row.Children).ToList();
            double Name() => Place(cells[0][0], table).Right;
            var between = Place(cells[0][2], table).X - Place(cells[0][1], table).Right;
            var before = Name();
            foreach (var row in cells)
                row[1].IsVisible = false;
            table.UpdateLayout();
            return (Between: between, Before: before, After: Name(), Size: Place(cells[0][2], table).X);
        });

        Assert.Equal(16, look.Between);
        Assert.True(look.After > look.Before);
        Assert.Equal(look.Size - 16, look.After);
    }

    /// <summary>A row with a single cell gives it the whole width, in a table with columns, while one of them is hidden, and in a table without.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARowWithOneCell_GivesItTheWholeWidth(bool hasColumns)
    {
        var look = await ShowAsync(() =>
        {
            var row = new TableRow { Children = { new Border { Height = 32 } } };
            var rows = new StackPanel { Children = { row } };
            if (!hasColumns)
                return new Table { Header = "Mods", Content = rows };
            rows.Children.Add(Row("1.0", "stable", "Add"));
            var table = Columned(rows);
            table.Columns[0].IsVisible = false;
            return table;
        }, table => (Cell: Place(Rows(table)[0].Children[0], Rows(table)[0]), Rows(table)[0].Bounds.Height));

        Assert.Equal((new Rect(16, 1 + 8, 298 - 32, 32), 1 + 8 + 32 + 8), (look.Cell, look.Height));
    }

    /// <summary>What a row says below its cells starts after the picture, where the name does.</summary>
    [Fact]
    public async Task Details_StartAfterThePicture()
    {
        var look = await ShowAsync(() =>
        {
            var row = new TableRow { Children = { new Border { Width = 48, Height = 48 }, new TextBlock { Text = "Alpha" } }, Details = { new Border { Height = 20 } } };
            var table = new Table { Header = "Mods", Content = row };
            table.Columns.AddRange([new TableColumn { IsPicture = true }, new TableColumn { Width = GridLength.Star }]);
            return table;
        }, table =>
        {
            var row = Rows(table)[0];
            return (Name: Place(row.Children[1], row).X, Details: Place(row.Details[0], row));
        });

        Assert.Equal(16 + 48 + 16, look.Name);
        Assert.Equal(new Rect(look.Name, 1 + 8 + 48 + 8, 298 - 16 - look.Name, 20), look.Details);
    }

    /// <summary>
    /// A folded table keeps the picture and the main column on the first line, puts the other cells on a second one that
    /// lines up in every row, and names the main column alone. It takes back one line with all of its names.
    /// </summary>
    [Fact]
    public async Task AFoldedTable_PutsTheOtherCellsBelowTheMainOne_InLine()
    {
        var look = await ShowAsync(() =>
        {
            TableRow Pictured(params string[] cells)
            {
                var row = Row(cells);
                row.Children.Insert(0, new Border { Width = 48, Height = 48 });
                return row;
            }

            // folded before it has columns, as on a page that is built while the window is narrow
            var table = new Table { IsFolded = true, Content = new StackPanel { Children = { Pictured("Alpha", "1.0", "Installed"), Pictured("A mod with quite a long name", "12.0.4", "Use 13") } } };
            table.Columns.AddRange([new TableColumn { IsPicture = true }, new TableColumn { Header = "Mod", Width = GridLength.Star }, new TableColumn { Header = "Version", Width = GridLength.Auto }, new TableColumn { Header = "State", Width = GridLength.Auto }]);
            table.IsFolded = false;
            return table;
        }, table =>
        {
            (List<string?> Names, List<List<Rect>> Rows) Read() => ([.. Texts(Strip(table)).Where(text => text.IsEffectivelyVisible && text.Text is not null).Select(text => text.Text)],
                [.. Rows(table).Select(row => Texts(row).Select(text => Place(text, row)).ToList())]);
            var flat = Read();
            table.IsFolded = true;
            table.UpdateLayout();
            var folded = Read();
            table.IsFolded = false;
            // a shared column takes its width after the pass that measured its cells
            table.UpdateLayout();
            table.UpdateLayout();
            return (Flat: flat, Folded: folded, Back: Read());
        }, width: 400);

        Assert.Equal(["Mod", "Version", "State"], look.Flat.Names);
        Assert.Equal(["Mod"], look.Folded.Names);
        Assert.All(look.Folded.Rows, row =>
        {
            Assert.Equal((80, 80), (row[0].X, row[1].X));
            Assert.Equal(398 - 16, row[0].Right);
            Assert.True(row[1].Y >= row[0].Bottom + 8);
        });
        Assert.Equal(look.Folded.Rows[0][2].X, look.Folded.Rows[1][2].X);
        Assert.Equal(look.Folded.Rows[1][1].Right + 16, look.Folded.Rows[1][2].X, 1.0);
        Assert.Equal(look.Flat.Names, look.Back.Names);
        Assert.Equal(look.Flat.Rows, look.Back.Rows);
    }

    /// <summary>Without its picture, both lines of a folded row and what it says below them start at the left of the row.</summary>
    [Fact]
    public async Task AFoldedTable_WithoutItsPicture_StartsAtTheLeft()
    {
        var starts = await ShowAsync(() =>
        {
            var row = Row("Alpha", "1.0");
            row.Children.Insert(0, new Border { Width = 48, Height = 48 });
            row.Details.Add(new TextBlock { Text = "Message" });
            var table = new Table { IsFolded = true, Content = row };
            table.Columns.AddRange([new TableColumn { IsPicture = true }, new TableColumn { Width = GridLength.Star }, new TableColumn()]);
            table.Columns[0].IsVisible = false;
            return table;
        }, table => Texts(Rows(table)[0]).Select(text => Place(text, Rows(table)[0]).X).ToList(), width: 400);

        Assert.Equal([16, 16, 16], starts);
    }

    /// <summary>The last cell of a folded row ends with the row, however much it says.</summary>
    [Fact]
    public async Task AFoldedTable_KeepsItsLastCellInsideTheRow()
    {
        var cells = await ShowAsync(() =>
        {
            var table = new Table { IsFolded = true, Content = Row("Alpha", "1.0", "A state that says far more than fits on the second line of this row") };
            table.Columns.AddRange([new TableColumn { Width = GridLength.Star }, new TableColumn(), new TableColumn()]);
            return table;
        }, table => Texts(Rows(table)[0]).Select(text => Place(text, Rows(table)[0])).ToList(), width: 300);

        Assert.Equal(cells[1].Right + 16, cells[2].X, 1.0);
        Assert.Equal(298 - 16, cells[2].Right, 1.0);
    }

    /// <summary>Tables with the same column group line up with each other, and other tables beside them do not.</summary>
    [Fact]
    public async Task TablesWithAColumnGroup_LineUpWithEachOther()
    {
        var starts = await HeadlessApp.RunAsync(() =>
        {
            Table Grouped(string? group, string version)
            {
                var table = new Table { ColumnGroup = group, Content = Row("Alpha", version) };
                table.Columns.AddRange([new TableColumn { Width = GridLength.Star }, new TableColumn { Width = GridLength.Auto }]);
                return table;
            }

            var page = new StackPanel { Width = 300, Children = { Grouped("Mods", "1"), Grouped("Mods", "a long version"), Grouped("Saves", "22"), Grouped(null, "333") } };
            Grid.SetIsSharedSizeScope(page, true);
            return ThemedWindow.Read(page, _ =>
            {
                page.UpdateLayout();
                return page.Children.Cast<Table>().Select(table => Place(Rows(table)[0].Children[1], table)).ToList();
            });
        });

        Assert.Equal(starts[0].X, starts[1].X);
        Assert.Equal(starts[0].Width, starts[1].Width);
        Assert.Equal(4, starts.Count);
        Assert.Equal(3, starts.Select(start => start.X).Distinct().Count());
    }

    /// <summary>The strip holds a title, a small line under it, and the actions at its end, 8 apart. A hidden action takes no room.</summary>
    [Fact]
    public async Task AStrip_HasADescriptionAndActions()
    {
        var look = await ShowAsync(() => new Table
        {
            DataContext = "Change",
            Header = "Mod loader",
            Description = "Starts the game with the mods",
            Actions = { new Button { Width = 40, Height = 32, [!ContentControl.ContentProperty] = new Avalonia.Data.Binding() }, new Button { Width = 90, IsVisible = false }, new Button { Width = 24, Height = 24 } },
            Content = Rows(),
        }, table =>
        {
            var strip = Place(Strip(table), table).Deflate(StripRoom);
            var words = Texts(Strip(table)).Take(2).ToList();
            return (Strip: strip, Title: Place(words[0], table), Description: Place(words[1], table), Small: words[1].FontSize,
                First: Place(table.Actions[0], table), Last: Place(table.Actions[2], table), Content: ((Button)table.Actions[0]).Content);
        });

        Assert.Equal("Change", look.Content);
        Assert.Equal((look.Strip.Right, look.Last.X - 8), (look.Last.Right, look.First.Right));
        Assert.Equal(look.Strip.Center.Y, look.First.Center.Y, 0.51);
        Assert.Equal(look.Strip.Center.Y, look.Last.Center.Y, 0.51);
        Assert.Equal((look.Strip.X, look.Title.Bottom + 2, 12), (look.Description.X, look.Description.Y, look.Small));
    }

    /// <summary>A name can be a control of the screen, such as an icon with words, that reads the data of the table.</summary>
    [Fact]
    public async Task AColumnsName_CanBeAControl()
    {
        var look = await ShowAsync(() =>
        {
            var name = new TextBlock { [!TextBlock.TextProperty] = new Avalonia.Data.Binding() };
            var table = new Table { DataContext = "In Starter", Content = Row("Alpha", "Installed") };
            table.Columns.AddRange([new TableColumn { Header = "Mod", Width = GridLength.Star }, new TableColumn { Header = name }]);
            return table;
        }, table => (Names: Shown(Strip(table)), Row: Shown(Rows(table)[0])));

        Assert.Equal(["Mod", "In Starter"], look.Names.Select(name => name.Text));
        Assert.Equal(look.Row.Select(cell => cell.X), look.Names.Select(name => name.X));
    }

    /// <summary>A marked row has the accent line under it and stays as high.</summary>
    [Fact]
    public async Task AMarkedRow_HasTheAccentLine_AndKeepsItsHeight()
    {
        var look = await ShowAsync(() =>
        {
            TableRow Marked(bool isMarked)
            {
                var row = new TableRow { Children = { new Border { Height = 48 } } };
                row.Classes.Set("marked", isMarked);
                return row;
            }

            return new Table { Content = new StackPanel { Children = { Marked(false), Marked(true) } } };
        }, table => (Heights: Rows(table).Select(row => row.Bounds.Height).ToList(), Rows(table)[1].BorderThickness, Accent: ReferenceEquals(Rows(table)[1].BorderBrush, table.FindResource("Brush.Accent"))));

        Assert.Equal(look.Heights[0], look.Heights[1]);
        Assert.Equal((new Thickness(0, 1, 0, 1), true), (look.BorderThickness, look.Accent));
    }

    private static Table Columned(Control rows)
    {
        var table = new Table { Content = rows };
        table.Columns.AddRange([new TableColumn { Header = "Version", Width = new GridLength(60) }, new TableColumn { Header = "Channel", Width = GridLength.Star }, new TableColumn { Width = GridLength.Auto }]);
        return table;
    }

    private static TableRow Row(params string[] cells)
    {
        var row = new TableRow();
        row.Children.AddRange(cells.Select(cell => new TextBlock { Text = cell }));
        return row;
    }

    private static List<TableRow> Rows(Table table) => table.GetVisualDescendants().OfType<TableRow>().ToList();

    private static List<TextBlock> Texts(Visual part) => part.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Name != "PART_Description" || text.IsVisible).ToList();

    private static List<(string? Text, double X)> Shown(Visual part) =>
        Texts(part).Select(text => (text.Text, text.TranslatePoint(default, part.FindAncestorOfType<Table>()!)!.Value.X)).ToList();

    /// <summary>
    /// A list with the class radio-rows is rows of the table with a radio in each: a click at the far end of a row
    /// picks it, the arrow keys move the pick, and the radios show it.
    /// </summary>
    [Fact]
    public async Task RadioRows_AreRowsOfTheTable_AndARadioShowsThePick()
    {
        var look = await ShowAsync(() => new Table { Content = new ListBox { Classes = { "radio-rows" }, ItemsSource = new[] { "KSA", "KSA Copy", "KSA Steam" } } }, table =>
        {
            var rows = table.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("table-row")).ToList();
            var radios = rows.Select(row => row.GetVisualDescendants().OfType<RadioButton>().Single()).ToList();
            List<bool?> Picked() => radios.Select(radio => radio.IsChecked).ToList();
            var before = Picked();
            ClickAtTheEnd(rows[1]);
            var clicked = Picked();
            ((Window)TopLevel.GetTopLevel(table)!).KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            return (rows[1].Padding, Widths: rows.Select(row => row.Bounds.Width).ToList(),
                Before: before, Clicked: clicked, Moved: Picked(), ((ListBox)table.Content!).SelectedIndex);
        });

        Assert.Equal(new Thickness(16, 8), look.Padding);
        Assert.Equal([298, 298, 298], look.Widths);
        Assert.Equal([false, false, false], look.Before);
        Assert.Equal([false, true, false], look.Clicked);
        Assert.Equal([false, false, true], look.Moved);
        Assert.Equal(2, look.SelectedIndex);
    }

    /// <summary>A list that is off fades as a button does: the radio, the words and a button in a row are each at 40%, and nothing fades twice.</summary>
    [Fact]
    public async Task RadioRows_ThatAreOff_FadeAsAButtonDoes()
    {
        var look = await ShowAsync(() => new Table { Content = new ListBox { Classes = { "radio-rows" }, ItemsSource = new[] { "KSA" }, ItemTemplate = new FuncDataTemplate<string>((name, _) => new StackPanel { Children = { new TextBlock { Text = name }, new Button { Classes = { "tertiary" }, Content = "Rules" } } }), IsEnabled = false } }, table =>
        {
            double Shown(Visual part) => part.GetSelfAndVisualAncestors().Aggregate(1.0, (shown, visual) => shown * visual.Opacity);
            var row = table.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("table-row"));
            return (Radio: Shown(row.GetVisualDescendants().OfType<RadioButton>().Single()), Words: Shown(row.GetVisualDescendants().OfType<TextBlock>().Single(words => words.Text == "KSA")), Button: Shown(row.GetVisualDescendants().OfType<TextBlock>().Single(words => words.Text == "Rules")));
        });

        Assert.Equal((0.4, 0.4, 0.4), look);
    }

    /// <summary>
    /// A row with a header has a strip above it, with the same 16 and 12 inside as the table's own and a line above it.
    /// A click on the strip picks nothing, and the arrow keys pass it.
    /// </summary>
    [Fact]
    public async Task ARadioRowWithAHeader_HasAStripAboveIt_ThatIsNoPartOfTheRow()
    {
        var look = await ShowAsync(() =>
        {
            ListBoxItem Item(string name, string? group)
            {
                var item = new ListBoxItem { Content = name };
                RadioRow.SetHeader(item, group);
                return item;
            }

            return new Table { Content = new ListBox { Classes = { "radio-rows" }, Items = { Item("Shuttle", "Career"), Item("Lander", null), Item("Rover", "Test flights") } } };
        }, table =>
        {
            var list = (ListBox)table.Content!;
            var strips = list.GetVisualDescendants().OfType<Border>().Where(border => border.Name == "PART_Strip").ToList();
            var rows = list.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("table-row")).ToList();
            ClickAtTheEnd(strips[2]);
            var clicked = list.SelectedIndex;
            ClickAtTheEnd(rows[1]);
            ((Window)TopLevel.GetTopLevel(table)!).KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            return (Shown: strips.Select(strip => strip.IsVisible).ToList(), strips[0].Padding, Filled: ReferenceEquals(strips[0].Background, table.FindResource("Brush.Strip")),
                Words: strips.Where(strip => strip.IsVisible).Select(strip => strip.GetVisualDescendants().OfType<TextBlock>().Single()).Select(words => (words.Text, words.FontSize)).ToList(),
                StripLines: new[] { strips[0].BorderThickness, strips[2].BorderThickness }, RowLines: rows.Select(row => row.BorderThickness).Distinct().ToList(),
                Clicked: clicked, Moved: list.SelectedIndex);
        });

        Assert.Equal([true, false, true], look.Shown);
        Assert.Equal((new Thickness(16, 12), true), (look.Padding, look.Filled));
        Assert.Equal([("Career", 14), ("Test flights", 14)], look.Words);
        Assert.Equal([new Thickness(0, 1, 0, 0), new Thickness(0, 1, 0, 0)], look.StripLines);
        Assert.Equal([new Thickness(0, 1, 0, 0)], look.RowLines);
        Assert.Equal(-1, look.Clicked);
        Assert.Equal(2, look.Moved);
    }

    /// <summary>A click near the right edge, because the drawing of these tests finds nothing further inside a rounded clip.</summary>
    private static void ClickAtTheEnd(Border border)
    {
        var window = (Window)TopLevel.GetTopLevel(border)!;
        var end = border.TranslatePoint(new Point(border.Bounds.Width - 4, 4), window)!.Value;
        window.MouseDown(end, MouseButton.Left);
        window.MouseUp(end, MouseButton.Left);
    }

    /// <summary>The strip's padding, and the line under it.</summary>
    private static readonly Thickness StripRoom = new(16, 12, 16, 13);

    private static Border Rows() => new() { Height = 40 };

    private static Task<T> ShowAsync<T>(Func<Table> create, Func<Table, T> read, double width = 300) =>
        HeadlessApp.RunAsync(() =>
        {
            var table = create();
            table.Width = width;
            table.HorizontalAlignment = HorizontalAlignment.Left;
            table.VerticalAlignment = VerticalAlignment.Top;
            return ThemedWindow.Read(table, read);
        });

    private static Border Box(Table table) => (Border)table.GetVisualChildren().Single();

    private static Border Strip(Table table) => table.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Strip");

    private static Rect Place(Visual control, Visual table) => new(control.TranslatePoint(default, table)!.Value, control.Bounds.Size);
}
