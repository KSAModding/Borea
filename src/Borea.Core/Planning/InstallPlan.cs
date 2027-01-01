using Borea.Core.Dependencies;
using Borea.Core.Game;
using Borea.Core.Mods;

namespace Borea.Core.Planning;

public sealed record PlannedInstall(ModVersionMetadata Release, InstallReason Reason, GameCompatibility Compatibility, OsSupport? PlatformSupport);
public sealed record PlannedSelection(ModVersionMetadata Release, InstallReason Reason, bool IsAlreadyInstalled);

public enum PlanningChoiceKind
{
    Recommendation,
    Alternative,
    Suggestion,
}

/// <param name="Selected">Null for a suggestion, and for an alternative that still needs a choice.</param>
/// <param name="Dependency">The entry of the owner's release that the choice is about.</param>
public sealed record PlanningChoice(string Key, string OwnerModId, PlanningChoiceKind Kind, IReadOnlyList<string> Options, string? Selected, ModDependency Dependency);

public sealed class InstallPlan
{
    public Guid InstanceId { get; }
    public InstallPlanningState InstanceState { get; }
    public IReadOnlyList<PlannedSelection> Selections { get; }
    public IReadOnlyList<PlannedInstall> Operations { get; }
    public IReadOnlyList<PlanningMessage> Warnings { get; }
    public IReadOnlyList<PlanningMessage> UnresolvedChoices { get; }
    public IReadOnlyList<PlanningMessage> Conflicts { get; }
    public IReadOnlyList<PlanningChoice> Choices { get; }

    /// <summary>What the planner was asked, so that the same request can be planned again after the instance changed. Null for a plan that no planner made.</summary>
    public InstallPlanningRequest? Request { get; init; }

    public bool IsReady => UnresolvedChoices.Count == 0 && Conflicts.Count == 0;

    public InstallPlan(Guid instanceId, InstallPlanningState instanceState, IReadOnlyList<PlannedSelection> selections, IReadOnlyList<PlannedInstall> operations, IReadOnlyList<PlanningMessage> warnings, IReadOnlyList<PlanningMessage> unresolvedChoices, IReadOnlyList<PlanningMessage> conflicts, IReadOnlyList<PlanningChoice> choices)
    {
        InstanceId = instanceId;
        InstanceState = instanceState;
        Selections = selections;
        Operations = operations;
        Warnings = warnings;
        UnresolvedChoices = unresolvedChoices;
        Conflicts = conflicts;
        Choices = choices;
    }

    /// <summary>The same plan, guarded against <paramref name="instanceState"/> instead of the state it was planned against.</summary>
    public InstallPlan WithInstanceState(InstallPlanningState instanceState)
        => new(InstanceId, instanceState, Selections, Operations, Warnings, UnresolvedChoices, Conflicts, Choices) { Request = Request };

    /// <summary>The same plan with <paramref name="warnings"/> after its own warnings.</summary>
    public InstallPlan WithWarnings(IReadOnlyList<PlanningMessage> warnings)
        => warnings.Count == 0 ? this : new(InstanceId, InstanceState, Selections, Operations, [.. Warnings, .. warnings], UnresolvedChoices, Conflicts, Choices) { Request = Request };
}
