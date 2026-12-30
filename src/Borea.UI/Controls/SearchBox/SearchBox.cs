using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Borea.UI;

/// <summary>
/// A text field for a search: a magnifier at its start, and a circled x at its end that empties it. The x shows only
/// while the field holds text, and a click on it leaves the focus in the field.
/// </summary>
public sealed partial class SearchBox : TextBox
{
    /// <summary>What the x is called, as its tooltip and for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? ClearText { get; set; }

    private readonly ClearButton _clear;

    public SearchBox()
    {
        InnerLeftContent = new Icon { Kind = IconKind.MagnifyingGlass, Size = 16, Margin = new Thickness(14, 4, 4, 4) };

        // 6 from the end, so it sits inside the rounded end of a round field
        _clear = new ClearButton { Margin = new Thickness(0, 0, 6, 0), Cursor = new Cursor(StandardCursorType.Arrow), IsVisible = false };
        _clear.Bind(ClearButton.TextProperty, this.GetObservable(ClearTextProperty));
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
