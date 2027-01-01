using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Borea.Core.History;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// Closing the window: running installs and a library folder change stop and
/// the task history is saved first, and a self-update that is putting the new
/// build in place is waited for, because a process that ends inside that step
/// leaves no program file. A second close request while Borea waits offers to
/// close at once, except while that step runs.
/// </summary>
public partial class MainViewModel
{
    private Action? _closeWindow;
    private bool _isClosingNow;

    [ObservableProperty]
    private bool _isCloseNowOpen;

    /// <summary>The tasks the close waits for, in the order they started.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCloseWaitingForHistory))]
    [NotifyPropertyChangedFor(nameof(CloseStopsInstall))]
    [NotifyPropertyChangedFor(nameof(CloseNowGameBuildKeepWarningText))]
    private IReadOnlyList<TaskItem> _closeWaitsFor = [];

    public bool IsCloseWaitingForHistory => CloseWaitsFor.Count == 0;

    // a build copy leaves no mod half installed, so it has its own warning, and the download of a Borea update changes nothing yet
    public bool CloseStopsInstall => CloseWaitsFor.Any(task => task.Run is not null && task.Kind is not (TaskKind.GameBuildKeep or TaskKind.BoreaUpdate));

    /// <summary>
    /// The warning for a stopped build copy of an instance, with the build of the first one. Null when no such copy runs,
    /// because a copy from a chosen folder leaves no instance without its build.
    /// </summary>
    public string? CloseNowGameBuildKeepWarningText => CloseWaitsFor.FirstOrDefault(task => task.Kind == TaskKind.GameBuildKeep && task.InstanceId is not null) is { } keep
        ? Localization.FormatCloseNowGameBuildKeepWarning(keep.Subject ?? string.Empty)
        : null;

    /// <summary>Ends the App at once.</summary>
    internal Action? EndApp { get; set; }

    /// <summary>
    /// Returns whether the window may close now. Otherwise the first request
    /// stops the work and calls <paramref name="closeWindow"/> once it ended,
    /// and a later request opens the Close now modal unless the new build is
    /// taking the place of this one.
    /// </summary>
    internal bool RequestClose(Action closeWindow)
    {
        if (_isClosingNow || !MustWaitToClose())
            return true;

        if (_closeWindow is null)
        {
            _closeWindow = closeWindow;
            _ = CloseAfterTasksAsync();
        }
        else if (!IsInstallingSelfUpdate)
        {
            RefreshCloseWaitsFor();
            IsCloseNowOpen = true;
        }

        return false;
    }

    private bool MustWaitToClose()
        => HasRunningInstalls || IsChangingLibraryFolder || IsInstallingSelfUpdate || !Tasks.WhenSavedAsync().IsCompleted;

    private async Task CloseAfterTasksAsync()
    {
        Tasks.Ended += _ => RefreshCloseWaitsFor();
        do
        {
            await StopInstallsAsync();
            await StopLibraryFolderChangeAsync();
            await WhenSelfUpdateInstalledAsync();
            await Tasks.WhenSavedAsync();
        }
        while (MustWaitToClose());

        IsCloseNowOpen = false;
        _closeWindow?.Invoke();
    }

    private void RefreshCloseWaitsFor()
        => CloseWaitsFor = Tasks.Running.Where(task => task.Run is not null || task.Kind == TaskKind.LibraryFolderChange).ToList();

    [RelayCommand]
    private void KeepWaiting() => IsCloseNowOpen = false;

    // An end while the new build takes its place leaves the folder with no program file, and that step is short.
    private bool CanCloseNow() => !IsInstallingSelfUpdate;

    [RelayCommand(CanExecute = nameof(CanCloseNow))]
    private void CloseNow()
    {
        RefreshCloseWaitsFor();
        var unfinished = CloseWaitsFor.Count == 0
            ? "the task history save"
            : string.Join(", ", CloseWaitsFor.Select(task => $"{task.Kind} {task.Subject}".TrimEnd()));
        _services?.Log.Write($"Closed at once before these tasks ended: {unfinished}.");
        _isClosingNow = true;
        IsCloseNowOpen = false;
        EndApp?.Invoke();
    }
}
