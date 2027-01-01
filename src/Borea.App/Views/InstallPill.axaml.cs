using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Borea.App.ViewModels;

namespace Borea.App.Views;

/// <summary>What stands in the place of the Add button on the page of a mod or a pack while it installs: the ring and one word.</summary>
public partial class InstallPill : UserControl
{
    public static readonly StyledProperty<InstallMark?> MarkProperty =
        AvaloniaProperty.Register<InstallPill, InstallMark?>(nameof(Mark));

    public InstallPill()
    {
        InitializeComponent();
    }

    public InstallMark? Mark
    {
        get => GetValue(MarkProperty);
        set => SetValue(MarkProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ShowWord();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != MarkProperty)
            return;

        if (change.GetOldValue<InstallMark?>() is { } before)
            before.PropertyChanged -= OnMarkChanged;
        if (change.GetNewValue<InstallMark?>() is { } mark)
            mark.PropertyChanged += OnMarkChanged;
        ShowWord();
    }

    private void OnMarkChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InstallMark.Word))
            ShowWord();
    }

    private void ShowWord()
    {
        // without an install it is hidden and keeps its width, so that the next one does not open from nothing
        if (Mark is not { } mark)
            return;

        Word.Text = mark.Word;
        Word.Measure(Size.Infinity);
        WordSlot.Width = Math.Ceiling(Word.DesiredSize.Width);
    }
}
