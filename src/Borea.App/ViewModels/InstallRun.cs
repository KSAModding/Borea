using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Borea.App.Localization;
using Borea.Core.History;
using Borea.Core.Mods;
using Borea.Core.Planning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// One running install. Its Cancel button and a closing window request the same
/// <see cref="InstallStop"/>, and its Pause button pauses the download there.
/// </summary>
public sealed partial class InstallRun : ObservableObject
{
    private readonly LocalizationService _localization;
    private readonly Func<string, string> _nameOf;
    private readonly TaskCompletionSource _turn = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _reportGate = new();
    private Dictionary<string, InstallMark> _modMarks = new(ModIds.Comparer);
    private InstallProgress? _lastReport;
    private bool _hasEnded;

    /// <summary>True once the plan is agreed and the work starts or has its place in the <see cref="InstallQueue"/>, so a message that offers the install has done its part.</summary>
    [ObservableProperty]
    private bool _isUnderWay;

    /// <summary>True while an install that came before this one has its turn in the <see cref="InstallQueue"/>.</summary>
    [ObservableProperty]
    private bool _isWaiting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CancelText))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(TogglePauseCommand))]
    private bool _isStopping;

    /// <summary>True while the running mod is past its download, so a stop waits until that mod is finished.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CancelText))]
    [NotifyPropertyChangedFor(nameof(IsPlanning))]
    private bool _isFinishingMod;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TogglePauseCommand))]
    [NotifyPropertyChangedFor(nameof(IsPlanning))]
    private bool _isDownloading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseText))]
    [NotifyCanExecuteChangedFor(nameof(TogglePauseCommand))]
    private bool _isPaused;

    /// <param name="nameOf">The name of a mod by its id. Null shows the id.</param>
    internal InstallRun(LocalizationService localization, TaskItem taskItem, Func<string, string>? nameOf = null)
    {
        _localization = localization;
        _nameOf = nameOf ?? (modId => modId);
        TaskItem = taskItem;
        Mark = new InstallMark(localization);
    }

    internal InstallStop InstallStop { get; } = new();

    public TaskItem TaskItem { get; }

    /// <summary>The row that started this run, or null for an install without one.</summary>
    internal IInstallRow? Row { get; set; }

    /// <summary>What the ring of the mod or pack shows that this run installs.</summary>
    public InstallMark Mark { get; }

    /// <summary>Completes when the <see cref="InstallQueue"/> gives this run its turn.</summary>
    internal Task Turn => _turn.Task;

    internal Task Ended => _ended.Task;

    /// <summary>Shows the last report again, because a paused download or a keep that waits for another copy sends no new text after a language change.</summary>
    internal Action? RepeatPausedReport { get; set; }

    public string CancelText => !IsStopping ? _localization.LibraryCancel
        : IsFinishingMod ? _localization.InstallStoppingAfterMod
        : _localization.InstallStopping;

    public string PauseText => IsPaused ? _localization.InstallResume : _localization.InstallPause;

    /// <summary>True until the first report, because every report sets downloading or finishing, so nothing can pause yet and no percent exists.</summary>
    public bool IsPlanning => !IsDownloading && !IsFinishingMod;

    /// <summary>What the player started. It stays the same for the whole run, so the lines around it do not move.</summary>
    public string Name => TaskItem.Kind == TaskKind.ModListImport ? TaskItem.Title
        : TaskItem.Subject ?? TaskItem.Title;

    /// <summary>What happens now: the size and the time left of a download, or the state. An install of several mods names the mod instead of the time.</summary>
    public string Detail => (Mark.State, _lastReport) switch
    {
        (InstallMarkState.Downloading, null) => _localization.InstallPreparing,
        (InstallMarkState.Downloading, { } report) when report.StepCount > 1 || TaskItem.Subject is null => WithSize(_nameOf(report.ModId)),
        (InstallMarkState.Downloading, _) => TaskItem.Detail ?? Mark.Word,
        (InstallMarkState.Paused, _) => WithSize(Mark.Word),
        _ => Mark.Word,
    };

    private string WithSize(string text) => _lastReport?.Download is { } download ? $"{text}, {InstallProgressText.SizeOf(_localization, download)}" : text;

    [RelayCommand(CanExecute = nameof(CanStop))]
    internal void Stop()
    {
        IsStopping = true;
        IsPaused = false;
        InstallStop.Request();
    }

    private bool CanStop() => !IsStopping;

    [RelayCommand(CanExecute = nameof(CanTogglePause))]
    internal void TogglePause()
    {
        if (IsPaused)
        {
            InstallStop.Resume();
            IsPaused = false;
        }
        else
        {
            IsPaused = InstallStop.Pause();
        }
    }

    private bool CanTogglePause() => !IsStopping && (IsPaused || IsDownloading);

    /// <summary>Gives each of the mods a mark of its own, which waits until the install comes to the mod.</summary>
    internal void MarkMods(IEnumerable<string> modIds)
        => _modMarks = modIds.Distinct(ModIds.Comparer).ToDictionary(modId => modId, _ => new InstallMark(_localization) { State = InstallMarkState.Waiting }, ModIds.Comparer);

    /// <summary>What the ring of a mod shows that this run changes, or null for any other mod.</summary>
    internal InstallMark? MarkOf(string modId) => _modMarks.GetValueOrDefault(modId);

    /// <summary>The marks of all mods that this run changes.</summary>
    internal IReadOnlyCollection<InstallMark> ModMarks => _modMarks.Values;

    /// <summary>Follows the install that this run is for, on the run and on its task.</summary>
    /// <param name="before">How many operations of the same install came before these.</param>
    /// <param name="after">How many operations of the same install follow these.</param>
    internal IProgress<InstallProgress> Follow(int before = 0, int after = 0)
    {
        var text = new InstallProgressText(_localization, nameOf: _nameOf);
        void Show(InstallProgress value) => ShowReport(() =>
        {
            text.Report(value);
            TaskItem.Report(text);
            Report(value, text.HasPercent ? text.Percent : null);
        });

        RepeatPausedReport = () =>
        {
            if (_lastReport is { Download.IsPaused: true } paused)
                Show(paused);
        };
        return new Progress<InstallProgress>(value => Show(value with { Step = before + value.Step, StepCount = before + value.StepCount + after }));
    }

    /// <param name="percent">How far the download of the mod is, or null when its size is not known.</param>
    internal void Report(InstallProgress value, double? percent)
    {
        _lastReport = value;
        IsDownloading = value.Phase == InstallPhase.Downloading;
        IsFinishingMod = !IsDownloading;
        if (IsFinishingMod)
            IsPaused = false;

        // one ring for all the mods of the install, each of them the same part of the circle, and it turns once the last one downloaded
        var done = IsDownloading ? percent : 100;
        Mark.Percent = IsInstallingLastMod ? null
            : value.StepCount > 1 ? ((value.Step - 1) * 100 + (done ?? 0)) / value.StepCount
            : done;
        if (MarkOf(value.ModId) is { } mod)
            mod.Percent = done;
        RefreshState();
    }

    private bool IsInstallingLastMod => IsFinishingMod && _lastReport is { } last && last.Step >= last.StepCount;

    /// <summary>The word stays "Downloading" until the last mod downloaded, so it does not change back and forth with every mod.</summary>
    private void RefreshState()
    {
        Mark.State = IsWaiting ? InstallMarkState.Waiting
            : IsPaused ? InstallMarkState.Paused
            : IsInstallingLastMod ? InstallMarkState.Installing
            : InstallMarkState.Downloading;
        if (_lastReport is { } report && MarkOf(report.ModId) is { } mod)
            mod.State = IsFinishingMod ? InstallMarkState.Installing : Mark.State;
        OnPropertyChanged(nameof(Detail));
    }

    partial void OnIsWaitingChanged(bool value) => RefreshState();

    partial void OnIsPausedChanged(bool value) => RefreshState();

    internal void RefreshText()
    {
        OnPropertyChanged(nameof(CancelText));
        OnPropertyChanged(nameof(PauseText));
        OnPropertyChanged(nameof(Name));
        Mark.RefreshText();
        foreach (var mark in _modMarks.Values)
            mark.RefreshText();
        RepeatPausedReport?.Invoke();
        OnPropertyChanged(nameof(Detail));
    }

    /// <summary>
    /// Shows a progress report unless the run has ended. Without a UI thread,
    /// <see cref="Progress{T}"/> can deliver a report while the run ends, so
    /// the report and <see cref="End"/> never interleave.
    /// </summary>
    internal void ShowReport(Action show)
    {
        lock (_reportGate)
        {
            if (!_hasEnded)
                show();
        }
    }

    internal void StartTurn() => _turn.TrySetResult();

    internal void End()
    {
        lock (_reportGate)
            _hasEnded = true;
        _ended.TrySetResult();
    }
}
