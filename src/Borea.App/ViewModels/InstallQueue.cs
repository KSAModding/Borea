using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Borea.Core.History;
using Borea.Core.Planning;

namespace Borea.App.ViewModels;

/// <summary>
/// One install changes the library at a time, and the others wait in the order they came. A mod loader and a removal
/// go before the installs that wait. An install that only plans is not in the queue, so its question comes at once.
/// </summary>
/// <param name="card">Shows the install that has its turn. A removal downloads nothing, so it is not on the card.</param>
/// <param name="states">Show it on the rows.</param>
internal sealed class InstallQueue(InstallCard card, InstallStates states)
{
    private readonly Lock _gate = new();
    private readonly List<InstallRun> _runs = [];

    /// <summary>Returns when it is the turn of <paramref name="run"/>, which lasts until <see cref="Leave"/>.</summary>
    /// <exception cref="InstallStoppedException">The run was stopped while it waited.</exception>
    public async Task EnterAsync(InstallRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        run.IsUnderWay = true;
        lock (_gate)
        {
            _runs.Insert(GoesNext(run) ? Math.Min(1, _runs.Count) : _runs.Count, run);
            if (!IsRemoval(run))
                card.Add();
            if (_runs.Count == 1)
                StartTurn(run);
            else
                run.IsWaiting = true;
        }

        if (run.IsWaiting)
            run.TaskItem.MarkWaiting();

        try
        {
            await run.Turn.WaitAsync(run.InstallStop.Token);
        }
        catch (OperationCanceledException exception)
        {
            throw new InstallStoppedException(0, 1, exception);
        }
        finally
        {
            run.IsWaiting = false;
        }

        run.TaskItem.MarkRunning();
    }

    /// <summary>Gives the next install its turn. A run that ended while it planned was never in the queue.</summary>
    public void Leave(InstallRun run)
    {
        lock (_gate)
        {
            var place = _runs.IndexOf(run);
            if (place < 0)
                return;

            _runs.RemoveAt(place);
            if (_runs.Count == 0)
                card.Clear();
            else if (place == 0)
                StartTurn(_runs[0]);
            else if (!IsRemoval(run))
                card.Remove();
        }
    }

    private void StartTurn(InstallRun run)
    {
        if (!IsRemoval(run))
            card.Start(run);
        run.StartTurn();
        states.StartTurn(run);
    }

    private static bool GoesNext(InstallRun run) => run.TaskItem.Kind == TaskKind.LoaderInstall || IsRemoval(run);

    private static bool IsRemoval(InstallRun run) => run.TaskItem.Kind == TaskKind.ModRemoval;
}
