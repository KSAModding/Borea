using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Borea.UI;

namespace Borea.App.Views.Gallery;

public partial class GalleryWindow : Window
{
    // the pages in groups by what a component is for, in the order of the navigation; a page is made when it is first shown
    private static readonly (string Group, (string Name, Func<Control> Make)[] Pages)[] Groups =
    [
        ("Foundations",
        [
            ("Colors", () => new ColorsSection()),
            ("Text", () => new TextSection()),
            ("Icon", () => new IconSection()),
        ]),
        ("Actions",
        [
            ("Button", () => new ButtonSection()),
            ("SplitButton", () => new SplitButtonSection()),
            ("DropDownButton", () => new DropDownButtonSection()),
            ("MenuFlyout", () => new MenuFlyoutSection()),
            ("ButtonGroup", () => new ButtonGroupSection()),
        ]),
        ("Forms",
        [
            ("Field", () => new FieldSection()),
            ("TextBox", () => new TextBoxSection()),
            ("SearchBox", () => new SearchBoxSection()),
            ("ComboBox", () => new ComboBoxSection()),
            ("MultiSelect", () => new MultiSelectSection()),
            ("SegmentedInput", () => new SegmentedInputSection()),
            ("ToggleSwitch", () => new ToggleSwitchSection()),
            ("CheckBox", () => new CheckBoxSection()),
            ("RadioButton", () => new RadioButtonSection()),
        ]),
        ("Messages",
        [
            ("Banner", () => new BannerSection()),
            ("Toast", () => new ToastSection()),
            ("Dialog", () => new DialogSection()),
            ("ConfirmationFlyout", () => new ConfirmationFlyoutSection()),
            ("InfoButton", () => new InfoButtonSection()),
            ("ProgressBar", () => new ProgressBarSection()),
            ("ProgressRing", () => new ProgressRingSection()),
            ("BusyIndicator", () => new BusyIndicatorSection()),
        ]),
        ("Navigation",
        [
            ("TabBar", () => new TabBarSection()),
            ("Breadcrumb", () => new BreadcrumbSection()),
        ]),
        ("Content",
        [
            ("Card", () => new CardSection()),
            ("Table", () => new TableSection()),
            ("ActionList", () => new ActionListSection()),
            ("Expander", () => new ExpanderSection()),
            ("Thumbnail", () => new ThumbnailSection()),
            ("Chip", () => new ChipSection()),
            ("TagChipRow", () => new TagChipRowSection()),
            ("IconText", () => new IconTextSection()),
            ("CodeBlock", () => new CodeBlockSection()),
            ("Separator", () => new SeparatorSection()),
        ]),
        ("Layout",
        [
            ("PageBodyPanel", () => new PageBodyPanelSection()),
            ("ContentHeaderPanel", () => new ContentHeaderPanelSection()),
            ("TileRowPanel", () => new TileRowPanelSection()),
            ("TileGrid", () => new TileGridSection()),
        ]),
    ];

    private readonly (string Name, Func<Control> Make)[] _pages = Groups.SelectMany(group => group.Pages).ToArray();
    private readonly List<ActionRow> _rows = [];
    private readonly Dictionary<int, Control> _made = [];

    public GalleryWindow()
    {
        InitializeComponent();
        foreach (var (group, pages) in Groups)
        {
            var list = new ActionList { Header = group };
            foreach (var (name, _) in pages)
            {
                var index = _rows.Count;
                var row = new ActionRow { Text = name };
                row.Click += (_, _) => ShowPage(index);
                _rows.Add(row);
                list.Items.Add(row);
            }

            Navigation.Children.Add(list);
        }

        ShowPage(0);
        ShowTheme();
        ActualThemeVariantChanged += (_, _) => ShowTheme();
    }

    /// <summary>The names of the pages, in the order of the navigation.</summary>
    public IReadOnlyList<string> PageNames => _pages.Select(page => page.Name).ToArray();

    /// <summary>Shows one page, as choosing it in the navigation does.</summary>
    public void ShowPage(int index)
    {
        if (!_made.TryGetValue(index, out var page))
            _made[index] = page = _pages[index].Make();
        PageHost.Content = page;
        PageScroller.Offset = default;

        for (var row = 0; row < _rows.Count; row++)
            _rows[row].IsSelected = row == index;
        _rows[index].BringIntoView();
    }

    private void OnDark(object? sender, RoutedEventArgs e) => Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;

    private void OnLight(object? sender, RoutedEventArgs e) => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    // also when Settings changes the theme while the gallery is open
    private void ShowTheme()
    {
        var light = ActualThemeVariant == ThemeVariant.Light;
        DarkButton.Classes.Set("active", !light);
        LightButton.Classes.Set("active", light);
    }
}
