using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Borea.Composition;
using Borea.Core.History;
using Borea.Core.Instances;
using Borea.Core.Mods;
using Borea.Core.Planning;
using Borea.Core.UserContent;

namespace Borea.App.ViewModels;

/// <summary>A row that installs or updates one vehicle or save, and holds its plan until the player confirms it.</summary>
internal interface IContentPlanRow : IInstallRow
{
    /// <summary>The install or update that waits for a confirmation. Its mods are <see cref="IInstallRow.PendingPlan"/>.</summary>
    UserContentPlan? PendingContentPlan { get; set; }
}

/// <summary>
/// The install and update of one vehicle or save with the mods it needs (RFC 0085), through the same code as the CLI.
/// A plan runs at once when it installs and enables nothing and asks nothing, as a mod does, and waits on the row otherwise.
/// </summary>
public partial class MainViewModel
{
    private const int ChangedFilesNamed = 3;

    /// <summary>Plans the install of a vehicle or save into an instance, or the update of the record that the instance has of it.</summary>
    /// <param name="name">A new name the player chose in the name modal, or null.</param>
    /// <param name="whenHeld">Runs once the plan waits on the row. With it every plan waits, for an install that a borea:// link asked for.</param>
    internal async Task PlanContentAsync(IContentPlanRow row, Guid instanceId, ModVersionMetadata release, string? name = null, bool discardChanges = false, Action? whenHeld = null)
    {
        await RunContentAsync(row, instanceId, release, async (services, run) =>
        {
            CancelInstall(row);
            var plan = await PlanContentWithRecommendationsAsync(services, instanceId, release, name, discardChanges, choices: null);
            run.InstallStop.Token.ThrowIfCancellationRequested();
            switch (plan.Check.Outcome)
            {
                case UserContentOutcome.NameTaken:
                    AskContentName(row, instanceId, plan, discardChanges, whenHeld);
                    return InstallEnd.NotStarted;
                case UserContentOutcome.Ready or UserContentOutcome.Changed:
                    break;
                default:
                    return InstallEnd.Failed(ContentOutcomeText(plan.Check, release, instanceId));
            }

            if (InstallChoices.AreNeeded(plan.Mods))
            {
                var choices = row.Choices = NewChoices(instanceId, [new RequestedMod(release, InstallReason.Manual)], plan.Mods);
                HoldContentPlan(row, plan);
                ReplanOnChange(row, choices, current => PlanContentWithRecommendationsAsync(current, instanceId, release, plan.Check.FolderName, discardChanges, choices, plan.Installed), replanned =>
                {
                    choices.Apply(replanned.Mods);
                    HoldContentPlan(row, replanned);
                });
                whenHeld?.Invoke();
                await ShowConflictsAsync(plan.Mods, Again);
                return InstallEnd.NotStarted;
            }

            if (!plan.Mods.IsReady)
            {
                await ShowConflictsAsync(plan.Mods, Again);
                return InstallEnd.Failed(Describe(plan.Mods.Conflicts.Concat(plan.Mods.UnresolvedChoices)));
            }

            if (whenHeld is not null || plan.Check.Outcome == UserContentOutcome.Changed || plan.Mods.Warnings.Count > 0 || plan.Enables.Count > 0
                || AddedMods(plan.Mods, null).Any() || InstallStepsOf(plan.Mods).Count > 0)
            {
                HoldContentPlan(row, plan);
                whenHeld?.Invoke();
                return InstallEnd.NotStarted;
            }

            return await InstallContentPlanAsync(services, run, plan, answered: null);
        });

        Task Again() => RetryContentRow(row) is { } shown ? PlanContentAsync(shown, instanceId, release, name, discardChanges, whenHeld) : Task.CompletedTask;
    }

    /// <summary>The reload after the removal builds new rows for the vehicles and saves of the instance page, and any other row stays.</summary>
    private IContentPlanRow? RetryContentRow(IContentPlanRow row)
        => row is GameSaveItem item && SelectedInstance?.InstanceId == item.InstanceId
            ? item.Section.Items.FirstOrDefault(shown => shown.InstanceId == item.InstanceId && shown.FolderName == item.FolderName)
            : row;

    /// <summary>
    /// Runs the plan the row holds. A plan that found changed files plans again first, now to replace them, and waits
    /// once more when that plan differs from what the row showed.
    /// </summary>
    internal async Task ConfirmContentAsync(IContentPlanRow row)
    {
        if (row.PendingContentPlan is not { } shown || row.Choices is { CanRun: false })
            return;

        var instanceId = shown.Mods.InstanceId;
        await RunContentAsync(row, instanceId, shown.Release, async (services, run) =>
        {
            var plan = shown;
            var answered = row.Choices;
            if (shown.Check.Outcome == UserContentOutcome.Changed)
            {
                plan = await PlanContentWithRecommendationsAsync(services, instanceId, shown.Release, shown.Check.FolderName, discardChanges: true, answered, shown.Installed);
                run.InstallStop.Token.ThrowIfCancellationRequested();
                if (plan.Check.Outcome is not (UserContentOutcome.Ready or UserContentOutcome.Changed))
                    return InstallEnd.Failed(ContentOutcomeText(plan.Check, plan.Release, instanceId));

                if (plan.Check.Outcome != UserContentOutcome.Ready || !WasShown(plan.Mods, shown.Mods))
                {
                    answered?.Apply(plan.Mods);
                    HoldContentPlan(row, plan);
                    return InstallEnd.NotStarted;
                }
            }

            CancelInstall(row);
            return await InstallContentPlanAsync(services, run, plan, answered);
        });
    }

    /// <summary>Runs an install of a vehicle or save, and says where a new one is once the reload knows it.</summary>
    private async Task RunContentAsync(IContentPlanRow row, Guid instanceId, ModVersionMetadata release, Func<BoreaServices, InstallRun, Task<InstallEnd>> work)
    {
        StartContentInstall(release);
        InstallRun? run;
        try
        {
            run = await RunInstallAsync(row, () => StartInstallTask(row, instanceId), work);
        }
        finally
        {
            EndContentInstall(release);
        }

        if (run is null)
            return;

        await ReloadInstancesAsync();
        if (run.TaskItem is { State: TaskState.Finished, IsNewContent: true })
            LeaveInstalledWhereNotice(release.ModId, instanceId);
    }

    /// <param name="answered">What the player chose for <paramref name="plan"/>, or null.</param>
    private async Task<InstallEnd> InstallContentPlanAsync(BoreaServices services, InstallRun run, UserContentPlan plan, InstallChoices? answered)
    {
        var instanceId = plan.Mods.InstanceId;
        await TakeTurnAsync(services, run, plan.Mods, planAgain: async () =>
        {
            var current = await PlanContentWithRecommendationsAsync(services, instanceId, plan.Release, plan.Check.FolderName, plan.DiscardChanges, answered, plan.Installed);
            if (current.Check.Outcome != UserContentOutcome.Ready || current.Enables.Except(plan.Enables, ModIds.Comparer).Any())
                return null;

            plan = current;
            return current.Mods;
        });
        run.TaskItem.NewVersion = plan.Release.Version.ToString();
        run.TaskItem.IsNewContent = plan.Installed is null;

        // the player saw the mods it misses before the go, so the install goes on without them
        var result = await services.UserContentInstallation.ExecuteAsync(plan, allowMissing: true, run.Follow(), run.InstallStop);
        return result.IsDone ? InstallEnd.Done : InstallEnd.Failed(ContentOutcomeText(result, plan.Release, instanceId));
    }

    /// <summary>Repeats the plan until it names no recommendation that is neither selected nor deselected, as a mod install does.</summary>
    /// <param name="installed">The record an update replaces. Null takes the record of the listing in the instance, if any.</param>
    private async Task<UserContentPlan> PlanContentWithRecommendationsAsync(BoreaServices services, Guid instanceId, ModVersionMetadata release, string? name, bool discardChanges, InstallChoices? choices, InstalledContentRecord? installed = null)
    {
        var instance = await services.Instances.GetByIdAsync(instanceId)
            ?? throw new InvalidOperationException(Localization.InstallInstanceMissing);
        installed ??= (await services.InstalledContent.ListAsync(instanceId)).FirstOrDefault(record => ModIds.Equals(record.ListingId, release.ModId));
        var deselected = choices?.DeselectedRecommendations ?? new HashSet<string>(StringComparer.Ordinal);
        var recommended = new HashSet<string>(choices?.SelectedRecommendations ?? new HashSet<string>(), StringComparer.Ordinal);
        var gameVersion = PlanningGameVersion(services, instance);
        while (true)
        {
            var request = new UserContentRequest(instance, release, services.Mods, gameVersion, services.GamePlatform.Current, recommended, choices?.SelectedAlternatives, Name: name);
            var plan = installed is null
                ? await services.UserContentInstallation.PlanInstallAsync(request)
                : await services.UserContentInstallation.PlanUpdateAsync(installed, request, discardChanges);
            var added = false;
            foreach (var choice in plan.Mods.Choices.Where(choice => choice.Kind == PlanningChoiceKind.Recommendation && !deselected.Contains(choice.Key)))
                added |= recommended.Add(choice.Key);

            if (!added)
                return plan;
        }
    }

    /// <summary>Holds the plan on the row with what it does besides the mods: the mods it enables and the files the player changed.</summary>
    private void HoldContentPlan(IContentPlanRow row, UserContentPlan plan)
    {
        row.PendingContentPlan = plan;
        HoldPlan(row, plan.Mods);
        var name = ContentName(plan.Release.ModId);
        var notes = new List<string>();
        if (row.InstallWarning is { } warning)
            notes.Add(warning);
        if (plan.Enables.Count > 0)
            notes.Add(Localization.FormatPackContentEnables(string.Join(", ", plan.Enables.Select(ContentName)), name));
        if (plan.Check.Outcome == UserContentOutcome.Changed && plan.Check.Changes is { } changes)
            notes.Add(Localization.FormatPackContentChanged(name, ShortChangedFilesText(changes)));
        row.InstallWarning = notes.Count > 0 ? string.Join(" ", notes) : null;
    }

    /// <summary>Opens the name modal of #556 for an item whose name is taken. The new name plans the item again.</summary>
    private void AskContentName(IContentPlanRow row, Guid instanceId, UserContentPlan plan, bool discardChanges, Action? whenHeld)
    {
        var release = plan.Release;
        var name = ContentName(release.ModId);
        var taken = plan.Check.FolderName ?? release.Install?.Folder ?? name;
        var names = new Dictionary<string, string>(ModIds.Comparer);
        InstanceError = null;
        IsCreatingInstance = false;
        RenamingInstance = null;
        RenamingGameSave = null;
        ModalInstanceName = FreeNameSuggestion(taken);
        var explanation = Localization.FormatContentNameTaken(taken, release.Type == ContentType.Save ? Localization.InstanceGroupSaves : Localization.InstanceGroupVehicles);
        NamingPackContent = new PackContentNaming(release.ModId, name, explanation, names, () => PlanContentAsync(row, instanceId, release, names[release.ModId], discardChanges, whenHeld), IsPackMember: false);
    }

    /// <summary>Why the folder step stopped, in the language of the App.</summary>
    private string ContentOutcomeText(UserContentResult result, ModVersionMetadata release, Guid instanceId) => result.Outcome switch
    {
        UserContentOutcome.GameRunning => Localization.GameSaveCloseGame,
        UserContentOutcome.AlreadyInstalled => Localization.FormatLinkAlreadyInstalled(ContentName(release.ModId), Instances.FirstOrDefault(instance => instance.InstanceId == instanceId)?.Name ?? string.Empty),
        UserContentOutcome.NameTaken => release.Type == ContentType.Save ? Localization.GameSaveSaveNameTaken : Localization.GameSaveVehicleNameTaken,
        UserContentOutcome.InvalidName => Localization.GameSaveNameNeedsLetter,
        UserContentOutcome.Changed when result.Changes is { } changes => Localization.FormatPackContentChanged(ContentName(release.ModId), ShortChangedFilesText(changes)),
        _ => Localization.ContentGoneFromInstance,
    };

    /// <summary>
    /// Removes the recorded vehicle or save of a Discover row or page through the code of the CLI. A folder the player
    /// changed asks once more and names the files, and the second go moves them into the backups with the folder.
    /// </summary>
    private async Task RemoveRecordedContentAsync(DiscoverItem item, InstanceItem instance)
    {
        if (_services is not { } services)
            return;

        using var libraryUse = TryUseLibrary();
        if (libraryUse is null)
        {
            item.InstallError = Localization.LibraryFolderBusy;
            return;
        }

        if (instance.Content.FirstOrDefault(record => ModIds.Equals(record.ListingId, item.ModId)) is not { } record)
        {
            item.IsConfirmingRemove = false;
            item.InstallError = Localization.ContentGoneFromInstance;
            return;
        }

        item.IsRemoving = true;
        item.InstallError = null;
        var task = StartTask(TaskKind.ModRemoval, item.Name, instance.InstanceId, item.ModId);
        var completed = false;
        var asksAgain = false;
        string? error = null;
        try
        {
            // the page of this vehicle can be open, and its preview can read this folder
            await StopVehiclePreviewReadsAsync();
            var result = await services.UserContentInstaller.RemoveAsync(instance.InstanceId, record, discardChanges: item.RemoveChanges is not null);
            if (result.Outcome == UserContentOutcome.Changed && result.Changes is { } changes)
            {
                item.RemoveChanges = ShortChangedFilesText(changes);
                asksAgain = true;
            }
            else if (result.IsDone)
            {
                completed = true;
            }
            else
            {
                error = ContentOutcomeText(result, record.Metadata, instance.InstanceId);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            error = exception.Message;
        }
        finally
        {
            item.IsRemoving = false;
            item.IsConfirmingRemove = asksAgain;
            if (!asksAgain)
                item.RemoveChanges = null;
            EndTask(task, completed, stopped: false, error);
        }

        RestoreVehiclePreview();
        if (completed)
            await ReloadInstancesAsync();
        item.InstallError = error;
    }

    internal static string ChangedFilesText(InstalledContentChanges changes)
        => string.Join(", ", changes.Added.Concat(changes.Removed).Concat(changes.Changed));

    /// <summary>The changed files for a sentence, because a full list can push the rest of the sentence off the row.</summary>
    internal string ShortChangedFilesText(InstalledContentChanges changes)
    {
        var files = changes.Added.Concat(changes.Removed).Concat(changes.Changed).ToList();
        var named = string.Join(", ", files.Take(ChangedFilesNamed));
        return files.Count > ChangedFilesNamed ? Localization.FormatChangedFilesMore(named, files.Count - ChangedFilesNamed) : named;
    }
}
