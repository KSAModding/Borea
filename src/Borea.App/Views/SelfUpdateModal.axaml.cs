using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Borea.App.Views;

public partial class SelfUpdateModal : UserControl
{
    public SelfUpdateModal()
    {
        InitializeComponent();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // the question comes by itself, so the focus leaves what the player was typing in, or Enter would go on working behind it
        if (change.Property == IsVisibleProperty && IsVisible)
            Dispatcher.UIThread.Post(FocusTheBody, DispatcherPriority.Loaded);
    }

    // not a button, because the Enter that was meant for the page must not answer the question
    private void FocusTheBody()
    {
        if (Dialog.Scroll is not { } scroll)
            return;

        scroll.Focusable = true;
        scroll.Focus();
    }
}
