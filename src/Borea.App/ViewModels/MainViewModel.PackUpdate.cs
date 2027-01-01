using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Borea.Composition;
using Borea.Core.History;
using Borea.Core.Instances;
using Borea.Core.ModPacks;
using Borea.Core.Mods;
using Borea.Core.Planning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>The notice on the instance page when the index has a newer version of the instance's pack.</summary>
public partial class MainViewModel
{
    [ObservableProperty]
    private PackUpdateItem? _packUpdate;

    private async Task<PackUpdateItem?> FindPackUpdateAsync(Instance? instance)
    {
        if (_services is null || instance is null)
            return null;

        try
        {
            var newer = await ModPackUpdates.FindNewerAsync(_services.ModPacks, instance.Source);
            return newer?.Metadata is null ? null : new PackUpdateItem(this, instance.InstanceId, newer);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>Shows the notice on its instance's page, unless a pack update runs there or <paramref name="keepSameVersion"/> keeps the shown notice of the same version.</summary>
    private void ShowPackUpdate(Guid instanceId, PackUpdateItem? found, bool keepSameVersion = false)
    {
        if (SelectedInstance?.InstanceId != instanceId || _runningUpdates.GetValueOrDefault(instanceId) is PackUpdateItem)
            return;

        if (keepSameVersion && PackUpdate is { } shown && found is not null && shown.InstanceId == instanceId
            && shown.Version == found.Version && shown.Pack.VersionStatus?.State == found.Pack.VersionStatus?.State)
            return;

        PackUpdate = found;
    }

    internal Task UpdatePackAsync(PackUpdateItem item)
        => RunUpdateAsync(item, item.InstanceId, () => PlanPackUpdateAsync(item));

    internal Task ConfirmPackUpdateAsync(PackUpdateItem item)
        => RunUpdateAsync(item, item.InstanceId, () => ExecutePackUpdateAsync(item));

    /// <summary>Returns false, because a planned update always waits for its confirmation.</summary>
    private async Task<bool> PlanPackUpdateAsync(PackUpdateItem item)
    {
        await RunInstallAsync(item, () => StartPackUpdateTask(item), async (services, run) =>
        {
            item.CancelUpdate();
            var metadata = item.Pack.Metadata!;
            var instance = await services.Instances.GetByIdAsync(item.InstanceId)
                ?? throw new InvalidOperationException(Localization.InstallInstanceMissing);
            var installed = PlanningGameVersion(services, instance);
            var pinned = await PinnedReleasesAsync(services.Mods, metadata);
            var compatibility = Borea.Core.Game.Compatibility.Evaluate(metadata, installed, _gameReleases);
            ThrowIfIncompatible(metadata, compatibility, pinned, installed);

            var yanked = new Dictionary<string, ModVersionMetadata>(ModIds.Comparer);
            foreach (var release in pinned.Where(release => release.Yanked))
                yanked[release.ModId] = release;

            var request = new ModPackUpdateRequest(item.InstanceId, item.Pack, services.Mods, installed, services.GamePlatform.Current, ProceedWithYankedMembers: yanked.Count == 0 ? null : yanked.Keys.ToHashSet(ModIds.Comparer), UserContent: services.UserContent, ContentNames: item.ContentNames);
            var (pending, result) = await PlanPackUpdateWithChoicesAsync(services, request, null);
            var reasons = PackWarnings(item.Pack, metadata, compatibility);
            await LearnContentNamesAsync(services, result.Content);
            run.InstallStop.Token.ThrowIfCancellationRequested();
            foreach (var change in result.Changes.Where(change => change.Kind is ModPackChangeKind.Add or ModPackChangeKind.Change))
            {
                if (yanked.TryGetValue(change.ModId, out var release))
                    reasons.Add(Localization.FormatPackMemberYanked(release.ModId, release.Version.ToString(), release.YankedReason));
            }

            var choices = result.Plan is { } plan && InstallChoices.AreNeeded(plan) ? new InstallChoices(item.InstanceId, [], ContentName) : null;
            choices?.Apply(result.Plan!);
            var isHeld = result.CanRun || choices is not null;
            if (isHeld)
            {
                item.PendingReasons = reasons;
                item.Choices = choices;
                HoldPackUpdate(item, pending, result);
                if (choices is not null)
                {
                    ReplanOnChange(item, choices, current => PlanPackUpdateWithChoicesAsync(current, request, choices), replanned =>
                    {
                        if (replanned.Result.Plan is { } plan)
                            choices.Apply(plan);
                        HoldPackUpdate(item, replanned.Request, replanned.Result);
                    });
                }

                item.ReopenContentName = AskContentName(result.Content, item.ContentNames, () => UpdatePackAsync(item));
            }

            if (result.Plan is { } planned)
                await ShowConflictsAsync(planned, () => RetryRow(item, item.InstanceId) is { } shown ? UpdatePackAsync(shown) : Task.CompletedTask);
            return isHeld ? InstallEnd.NotStarted : InstallEnd.Failed(BlockedText(result));
        });
        return false;
    }

    private TaskItem StartPackUpdateTask(PackUpdateItem item)
        => StartTask(TaskKind.PackUpdate, item.PackName, item.InstanceId, item.PackId, state: TaskState.Waiting);

    /// <summary>Plans with the user's choices and selects every recommendation the user has not deselected.</summary>
    private static async Task<(ModPackUpdateRequest Request, ModPackUpdateResult Result)> PlanPackUpdateWithChoicesAsync(BoreaServices services, ModPackUpdateRequest request, InstallChoices? choices)
    {
        var recommended = new HashSet<string>(choices?.SelectedRecommendations ?? new HashSet<string>(), StringComparer.Ordinal);
        var deselected = choices?.DeselectedRecommendations ?? new HashSet<string>();
        request = request with { Alternatives = choices?.SelectedAlternatives };
        while (true)
        {
            var current = request with { Recommended = new HashSet<string>(recommended, StringComparer.Ordinal) };
            var result = await services.ModPackUpdater.PlanAsync(current);
            var added = false;
            foreach (var choice in result.Plan?.Choices.Where(choice => choice.Kind == PlanningChoiceKind.Recommendation && !deselected.Contains(choice.Key)) ?? [])
                added |= recommended.Add(choice.Key);

            if (!added)
                return (current, result);
        }
    }

    /// <summary>Whether the player saw that each of <paramref name="changes"/> adds, changes or removes its mod.</summary>
    private static bool WereShown(IEnumerable<ModPackChange> changes, IReadOnlyList<ModPackChange> shown)
        => changes
            .Where(change => change.Kind is ModPackChangeKind.Add or ModPackChangeKind.Change or ModPackChangeKind.Remove)
            .All(change => shown.Any(other => other.Kind == change.Kind && ModIds.Equals(other.ModId, change.ModId)));

    private void HoldPackUpdate(PackUpdateItem item, ModPackUpdateRequest request, ModPackUpdateResult result)
    {
        var reasons = item.PendingReasons.ToList();
        if (result.Plan is { } plan && PackPlanWarnings(plan) is { Count: > 0 } warnings)
            reasons.Add(Describe(warnings));

        item.PendingRequest = request;
        item.PendingResult = result;
        item.PendingQuestions = ContentQuestions(result.Content, result.Warnings);
        item.PendingPlan = result.Plan;
        item.InstallWarning = reasons.Count > 0 ? string.Join(" ", reasons.Distinct()) : null;
        if (item.Choices is { } choices)
            choices.Hold(result.CanRun, result.CanRun ? null : BlockedText(result));
    }

    private string BlockedText(ModPackUpdateResult result)
        => result.Plan is { } plan ? Describe(plan.Conflicts.Concat(plan.UnresolvedChoices)) : Describe(result.Warnings);

    /// <summary>Runs the update the notice holds.</summary>
    private async Task<bool> ExecutePackUpdateAsync(PackUpdateItem item)
    {
        if (item.PendingRequest is not { } request || item.PendingResult is not { } planned || item.Choices is { CanRun: false })
            return false;

        return await RunInstallAsync(item, () => StartPackUpdateTask(item), async (services, run) =>
        {
            // the confirmation named the changed files of these items, so going on replaces them
            request = request with { DiscardChangesOf = ChangedContent(planned.Content) };
            item.CancelUpdate();
            await TakeTurnAsync(services, run, planned.Plan!, planAgain: async () =>
            {
                var current = await services.ModPackUpdater.PlanAsync(request);
                return current.CanRun && WereShown(current.Warnings, planned.Warnings) && WereShown(current.Changes, planned.Changes) ? current.Plan : null;
            });
            run.TaskItem.NewVersion = item.Version;
            var result = await services.ModPackUpdater.UpdateAsync(request, run.Follow(), run.InstallStop);
            var steps = result.Members.Where(member => member.Status != ModPackMemberStatus.AlreadyInstalled).ToList();
            var done = steps.Count(member => member.Status is ModPackMemberStatus.Installed or ModPackMemberStatus.Replaced or ModPackMemberStatus.Removed);
            var kept = StillInstalledText(result);
            if (result.IsStopped)
            {
                run.TaskItem.StoppedAfter = (done, steps.Count);
                return InstallEnd.Stopped(Sentences(StoppedText(run.TaskItem, done, steps.Count), kept));
            }

            if (!result.IsComplete)
            {
                var summary = Localization.FormatPackIncomplete(steps.Count - done, steps.Count);
                var details = result.Plan is null ? null : Describe(result.Plan.Conflicts.Concat(result.Plan.UnresolvedChoices));
                return InstallEnd.Failed(Sentences(summary, details, kept));
            }

            if (ContentProblems(result.Content) is { } notInstalled)
                return InstallEnd.Failed(notInstalled);

            // a notice whose work is done does not come back until the reload finds what is left
            if (ReferenceEquals(PackUpdate, item))
                PackUpdate = null;
            return InstallEnd.Done;
        }) is not null;
    }

    /// <summary>Names the mods an update that did not finish would have removed and still has, or null when it removed them.</summary>
    private string? StillInstalledText(ModPackUpdateResult result)
    {
        var names = result.StillInstalled.Select(ContentName).ToList();
        return names.Count == 0 ? null : Localization.FormatPackUpdateStillInstalled(string.Join(", ", names));
    }

    internal string PackChangeText(ModPackChange change)
    {
        var name = ContentName(change.ModId);
        return change.Kind switch
        {
            ModPackChangeKind.Add => Localization.FormatPackUpdateAdd(name, change.To!.Value.ToString()),
            ModPackChangeKind.Change => Localization.FormatPackUpdateChange(name, change.From!.Value.ToString(), change.To!.Value.ToString()),
            ModPackChangeKind.Remove => Localization.FormatPackUpdateRemove(name, change.From!.Value.ToString()),
            ModPackChangeKind.Pinned => Localization.FormatPackUpdatePinned(name, change.From!.Value.ToString()),
            ModPackChangeKind.Detached => Localization.FormatPackUpdateDetached(name),
            _ when change.To != change.From => Localization.FormatPackUpdateKeepChange(name, change.From!.Value.ToString(), change.To!.Value.ToString()),
            _ => Localization.FormatPackUpdateKeep(name, change.From!.Value.ToString()),
        };
    }

    private static string Sentences(params string?[] parts) => string.Join(" ", parts.Where(part => !string.IsNullOrEmpty(part)));
}

/// <summary>The newer version of the instance's pack, with its plan and outcome the way an update row holds them.</summary>
public sealed partial class PackUpdateItem : ObservableObject, IInstallRow
{
    private readonly MainViewModel _owner;

    internal Guid InstanceId { get; }

    internal ModPackResult Pack { get; }

    internal string PackId => Pack.Id;

    public string PackName => Pack.Metadata!.Name;

    public string Version => Pack.Metadata!.Version.ToString();

    public string NoticeText => _owner.Localization.FormatPackUpdateAvailable(PackName, Version);

    public InstallState Install => _owner.Installs.Of(InstallTarget.PackOf(InstanceId));

    [ObservableProperty]
    private string? _progressStatus;

    [ObservableProperty]
    private string? _installError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmText))]
    private string? _installWarning;

    [ObservableProperty]
    private InstallChoices? _choices;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmText))]
    private InstallPlan? _pendingPlan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConfirming))]
    [NotifyPropertyChangedFor(nameof(ChangeTexts))]
    private ModPackUpdateResult? _pendingResult;

    internal ModPackUpdateRequest? PendingRequest { get; set; }

    /// <summary>The warnings about the pack itself, without those of <see cref="PendingPlan"/>.</summary>
    internal IReadOnlyList<string> PendingReasons { get; set; } = [];

    /// <summary>
    /// What the confirmation asks about the pinned vehicles and saves, each on a line of its own before the warnings,
    /// because going on can replace an item the player changed.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmText))]
    private IReadOnlyList<string> _pendingQuestions = [];

    /// <summary>Opens the name modal again for a pinned item whose name is taken, while the confirmation waits.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseContentName))]
    private Action? _reopenContentName;

    public bool CanChooseContentName => ReopenContentName is not null;

    /// <summary>The names the player chose for pinned vehicles and saves whose own name is taken, by listing id.</summary>
    internal Dictionary<string, string> ContentNames { get; } = new(ModIds.Comparer);

    public bool IsConfirming => PendingResult is not null;

    /// <summary>
    /// What the confirmation lists: the mods the update adds, changes, removes and keeps, the detached mods it leaves alone,
    /// and the pinned vehicles and saves it installs or updates.
    /// </summary>
    public IReadOnlyList<string> ChangeTexts
    {
        get
        {
            if (PendingResult is not { } result)
                return [];

            var texts = result.Changes.Select(_owner.PackChangeText)
                .Concat(result.Content.Where(content => content.Status is ModPackContentStatus.NotAttempted or ModPackContentStatus.Changed).Select(ContentText))
                .ToList();
            return texts.Count == 0 ? [_owner.Localization.PackUpdateNoModChanges] : texts;
        }
    }

    private string ContentText(ModPackContentResult content)
    {
        var name = _owner.UserContentName(content.ContentId);
        return content.InstalledVersion is { } from
            ? _owner.Localization.FormatPackUpdateChange(name, from.ToString(), content.Version.ToString())
            : _owner.Localization.FormatPackUpdateAdd(name, content.Version.ToString());
    }

    /// <summary>"Update pack" or "Update anyway", with the download size when the index states one.</summary>
    public string ConfirmText
    {
        get
        {
            var text = InstallWarning is null && PendingQuestions.Count == 0 ? _owner.Localization.PackUpdate : _owner.Localization.UpdateAnyway;
            return MainViewModel.PlanSizeText(PendingPlan) is { } size ? $"{text} ({size})" : text;
        }
    }

    public PackUpdateItem(MainViewModel owner, Guid instanceId, ModPackResult pack)
    {
        _owner = owner;
        InstanceId = instanceId;
        Pack = pack;
    }

    internal void RefreshText()
    {
        OnPropertyChanged(nameof(NoticeText));
        OnPropertyChanged(nameof(ChangeTexts));
        OnPropertyChanged(nameof(ConfirmText));
    }

    [RelayCommand]
    private Task UpdateAsync() => _owner.UpdatePackAsync(this);

    [RelayCommand]
    private Task ConfirmUpdateAsync() => _owner.ConfirmPackUpdateAsync(this);

    [RelayCommand]
    private void ChooseContentName() => ReopenContentName?.Invoke();

    [RelayCommand]
    internal void CancelUpdate()
    {
        PendingRequest = null;
        PendingResult = null;
        PendingReasons = [];
        PendingQuestions = [];
        ReopenContentName = null;
        PendingPlan = null;
        InstallWarning = null;
        Choices = null;
    }
}
