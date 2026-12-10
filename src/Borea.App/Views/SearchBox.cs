using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;

namespace Borea.App.Views;

/// <summary>
/// A search field with an x at its end that empties it. The x shows only while
/// the field holds text, and a click on it leaves the focus in the field.
/// </summary>
public sealed partial class SearchBox : TextBox
{
    private readonly Button _clear;

    public SearchBox()
    {
        Classes.Add("field");
        Classes.Add("search");

        // the x never takes the focus, so the press on it goes to the field and the caret stays for the next search
        _clear = new Button { Focusable = false, IsVisible = false };
        _clear.Classes.Add("icon");
        _clear.Classes.Add("search-clear");
        _clear.Bind(ToolTip.TipProperty, this.GetObservable(ClearTextProperty));
        _clear.Bind(AutomationProperties.NameProperty, this.GetObservable(ClearTextProperty));
        _clear.Click += (_, _) => Clear();
        InnerRightContent = _clear;
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    /// <summary>What the x is called, as its tooltip and for a screen reader.</summary>
    [GeneratedStyledProperty]
    public partial string? ClearText { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
            _clear.IsVisible = !string.IsNullOrEmpty(Text);
    }
}
