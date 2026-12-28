using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;

namespace Borea.UI;

/// <summary>
/// A text field for a search: a magnifier at its start, and an x at its end that empties it. The x shows only while
/// the field holds text, and a click on it leaves the focus in the field.
/// </summary>
public sealed partial class SearchBox : TextBox
{
    /// <summary>What the x is called, as its tooltip and for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? ClearText { get; set; }

    private readonly Button _clear;

    public SearchBox()
    {
        InnerLeftContent = new Icon { Kind = IconKind.MagnifyingGlass, Size = 16, Margin = new Thickness(14, 4, 4, 4) };

        // the x never takes the focus, so the press on it goes to the field and the caret stays for the next search;
        // 24 wide, so it sits inside the rounded end of a round field
        _clear = new Button
        {
            Name = "PART_ClearButton",
            Content = new Icon { Kind = IconKind.X, Size = 16 },
            Width = 24,
            Height = 24,
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = new Cursor(StandardCursorType.Arrow),
            Focusable = false,
            IsVisible = false,
        };
        _clear.Classes.Add("icon");
        _clear.Bind(ToolTip.TipProperty, this.GetObservable(ClearTextProperty));
        _clear.Bind(AutomationProperties.NameProperty, this.GetObservable(ClearTextProperty));
        _clear.Click += (_, _) => Clear();
        InnerRightContent = _clear;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
            _clear.IsVisible = !string.IsNullOrEmpty(Text);
    }
}
