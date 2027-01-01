using Borea.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Borea.App.ViewModels;

public enum InstallMarkState
{
    Downloading,

    /// <summary>An earlier install, or an earlier mod of the same install, has its turn.</summary>
    Waiting,

    Paused,

    /// <summary>The download is done, and the files go into place.</summary>
    Installing,

    /// <summary>The run takes the mod out of the instance.</summary>
    Removing,
}

/// <summary>What the ring on a mod or a pack shows of the install that changes it, and the word beside it on its page.</summary>
public sealed partial class InstallMark : ObservableObject
{
    private readonly LocalizationService _localization;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Word))]
    [NotifyPropertyChangedFor(nameof(IsMuted))]
    [NotifyPropertyChangedFor(nameof(IsTurning))]
    private InstallMarkState _state;

    /// <summary>How far the work has come, or null while that is not known.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress))]
    [NotifyPropertyChangedFor(nameof(IsTurning))]
    private double? _percent;

    internal InstallMark(LocalizationService localization)
    {
        _localization = localization;
    }

    public double Progress => Percent ?? 0;

    /// <summary>True while nothing happens, so the ring is grey.</summary>
    public bool IsMuted => State is InstallMarkState.Waiting or InstallMarkState.Paused;

    /// <summary>True while the end is not known, so the ring turns instead of closing.</summary>
    public bool IsTurning => !IsMuted && Percent is null;

    public string Word => State switch
    {
        InstallMarkState.Waiting => _localization.TaskWaiting,
        InstallMarkState.Paused => _localization.TaskPaused,
        InstallMarkState.Installing => _localization.InstallWordInstalling,
        InstallMarkState.Removing => _localization.InstallWordRemoving,
        _ => _localization.InstallWordDownloading,
    };

    internal void RefreshText() => OnPropertyChanged(nameof(Word));
}
