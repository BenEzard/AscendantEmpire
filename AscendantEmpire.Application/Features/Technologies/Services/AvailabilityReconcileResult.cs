namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// What one reconcile of a Player's technology statuses did.
/// </summary>
/// <remarks>
/// <para>
/// A struct, and one whose collection cannot come back null. The test fixtures that stand the service in with NSubstitute construct it inline as a constructor
/// argument, so there is nowhere to attach a configured return, and an unconfigured substitute hands back a defaulted value. Reading that default as an empty
/// collection is a stronger guarantee than every such fixture remembering to configure one.
/// </para>
/// <para>
/// The ids exist so the end-of-Turn step can name the technologies in a notification. Nothing else can tell it which they were: status is a materialised cache,
/// and a convergent recompute leaves no trace of what moved.
/// </para>
/// </remarks>
internal readonly record struct AvailabilityReconcileResult
{
    private readonly IReadOnlyCollection<int>? _newlyAvailableTechnologyIds;

    public AvailabilityReconcileResult(int changedCount, IReadOnlyCollection<int> newlyAvailableTechnologyIds)
    {
        ChangedCount = changedCount;
        _newlyAvailableTechnologyIds = newlyAvailableTechnologyIds;
    }

    /// <summary>
    /// How many rows had their status changed or were added.
    /// </summary>
    public int ChangedCount { get; }

    /// <summary>
    /// The technologies that moved from Locked to Available.
    /// </summary>
    /// <remarks>
    /// Excludes any row this same call backfilled: a backfill is an authoring artefact rather than news the Player earned, and announcing them would make a
    /// catalogue re-seed read as a Round's worth of discoveries.
    /// </remarks>
    public IReadOnlyCollection<int> NewlyAvailableTechnologyIds => _newlyAvailableTechnologyIds ?? [];
}
