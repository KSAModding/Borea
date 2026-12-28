using Avalonia.Controls;

namespace Borea.App.Views;

/// <summary>The strip with a few words at the bottom of a still.</summary>
public sealed partial class StillNote : Border
{
    public StillNote()
    {
        InitializeComponent();
    }

    public string? Text
    {
        get => Words.Text;
        set => Words.Text = value;
    }
}
