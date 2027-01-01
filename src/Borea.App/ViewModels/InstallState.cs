using System;
using System.Collections.Generic;
using System.Linq;
using Borea.Core.Instances;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Borea.App.ViewModels;

/// <summary>What an install can change, so that every row and button of the same thing reads the same <see cref="InstallState"/>.</summary>
/// <param name="Whole">What this is a part of, which installs too while this does.</param>
internal sealed record InstallTarget(string Key, InstallTarget? Whole = null)
{
    public static InstallTarget Mod(string modId) => new($"mod {modId.ToUpperInvariant()}");

    public static InstallTarget Release(string modId, string version) => new($"release {modId.ToUpperInvariant()} {version}", Mod(modId));

    public static InstallTarget Pack(string packId) => new($"pack {packId.ToUpperInvariant()}");

    public static InstallTarget PackMember(string packId, string modId) => new($"member of {packId.ToUpperInvariant()} {modId.ToUpperInvariant()}");

    public static InstallTarget ModOf(Guid instanceId, string modId) => new($"mod of {instanceId} {modId.ToUpperInvariant()}");

    public static InstallTarget FolderOf(Guid instanceId, GameSaveKind kind, string folderName) => new($"{kind} of {instanceId} {folderName.ToUpperInvariant()}");

    public static InstallTarget MissingOf(Guid instanceId) => new($"missing of {instanceId}");

    /// <summary>The update of the pack that the instance was created from.</summary>
    public static InstallTarget PackOf(Guid instanceId) => new($"pack of {instanceId}");

    /// <summary>An instance that a mod list creates or updates.</summary>
    public static InstallTarget ModListOf(Guid instanceId) => new($"mod list of {instanceId}");

    public static InstallTarget Loader(string loaderId) => new($"loader {loaderId.ToUpperInvariant()}");

    public static InstallTarget Borea { get; } = new("borea");

    public static InstallTarget AllOf(Guid instanceId) => new($"all of {instanceId}");
}

/// <summary>The one list of what installs right now. <see cref="MainViewModel"/> fills it, and any row or button reads it.</summary>
internal sealed class InstallStates
{
    private readonly Dictionary<InstallTarget, InstallState> _states = [];

    public InstallState Of(InstallTarget target)
    {
        if (!_states.TryGetValue(target, out var state))
            _states[target] = state = new InstallState(target.Whole is { } whole ? Of(whole) : null);
        return state;
    }

    /// <summary>Tells every row of <paramref name="run"/> that it has its turn.</summary>
    public void StartTurn(InstallRun run)
    {
        foreach (var state in _states.Values.ToList())
            state.StartTurn(run);
    }

    public void Hide(IReadOnlyCollection<InstallMark> marks)
    {
        // a row that hears of the change can ask for a state that is not in the list yet
        foreach (var state in _states.Values.ToList())
            state.Hide(marks);
    }
}

/// <summary>What happens to one <see cref="InstallTarget"/> right now. It outlives the row, so a row that is built again still shows its install.</summary>
public sealed class InstallState : ObservableObject
{
    private readonly InstallState? _whole;
    private readonly List<(InstallRun Run, InstallMark Mark)> _shown = [];

    internal InstallState(InstallState? whole) => _whole = whole;

    public bool IsInstalling => _shown.Count > 0;

    /// <summary>True while an install that was started for this runs, and false while another install only changes it too.</summary>
    internal bool HasOwnRun => OwnRun is not null;

    /// <summary>The row that started the install of this, while it runs. A page that is built again keeps it, because the install still asks and says things there.</summary>
    internal IInstallRow? Row => OwnRun?.Row;

    private InstallRun? OwnRun => _shown.FirstOrDefault(shown => shown.Mark == shown.Run.Mark).Run;

    /// <summary>What the ring shows, or null while nothing installs.</summary>
    public InstallMark? Mark => Current.Mark;

    public InstallRun? Run => Current.Run;

    /// <summary>The install that has its turn, before one that still waits.</summary>
    private (InstallRun? Run, InstallMark? Mark) Current => _shown.OrderByDescending(shown => shown.Run.Turn.IsCompleted).FirstOrDefault();

    internal void Show(InstallRun run, InstallMark mark)
    {
        _whole?.Show(run, mark);
        _shown.Add((run, mark));
        OnChanged();
    }

    internal void StartTurn(InstallRun run)
    {
        if (_shown.Any(shown => shown.Run == run))
            OnChanged();
    }

    internal void Hide(IReadOnlyCollection<InstallMark> marks)
    {
        if (_shown.RemoveAll(shown => marks.Contains(shown.Mark)) > 0)
            OnChanged();
    }

    private void OnChanged()
    {
        OnPropertyChanged(nameof(Run));
        OnPropertyChanged(nameof(Mark));
        OnPropertyChanged(nameof(IsInstalling));
    }
}
