using Borea.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// The one card for the installs of the <see cref="InstallQueue"/>: the one that runs, with its Pause and Cancel, and its
/// place in the count. A closed card stays closed until every install ended. The Tasks drawer lists them all.
/// </summary>
public sealed partial class InstallCard(LocalizationService localization) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    private InstallRun? _current;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    private bool _isClosed;

    /// <summary>The place of the current install among those since the queue was last empty.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText))]
    private int _position;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCount), nameof(CountText))]
    private int _count;

    public bool IsShown => Current is not null && !IsClosed;

    public bool HasCount => Count > 1;

    public string CountText => localization.FormatInstallCount(Position, Count);

    [RelayCommand]
    private void Close() => IsClosed = true;

    internal void Add() => Count++;

    /// <summary>Takes out an install that ended before its turn.</summary>
    internal void Remove() => Count--;

    internal void Start(InstallRun run)
    {
        Current = run;
        Position++;
    }

    /// <summary>No install runs or waits anymore.</summary>
    internal void Clear()
    {
        Current = null;
        Position = 0;
        Count = 0;
        IsClosed = false;
    }

    internal void RefreshText() => OnPropertyChanged(nameof(CountText));
}
