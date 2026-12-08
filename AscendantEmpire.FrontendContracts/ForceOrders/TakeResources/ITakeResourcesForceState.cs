namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// One selected Force as the take-resources dialog opens on it: who it is, what it can carry, and what it is already carrying.
/// </summary>
/// <remarks>
/// Everything the dialog needs to price a drag comes from here rather than from the map's own view of the Force, so the capacity the player drags against is
/// the capacity the order will be judged by.
/// </remarks>
public interface ITakeResourcesForceState
{
    /// <summary>
    /// The Force. A Force is a category rather than a type, so this is a <c>UnitInstance</c> id today; see <c>docs/Terminology.md</c>.
    /// </summary>
    int UnitInstanceId { get; }

    /// <summary>The Force's own name, or its compiled template's display name where it has not been named.</summary>
    string DisplayName { get; }

    /// <summary>Which template it was built from, for the artwork the client already holds per template.</summary>
    int UnitTemplateId { get; }

    int HealthyCount { get; }

    int InjuredCount { get; }

    /// <summary>How large the Force was raised, so the dialog can draw its losses as a share of it.</summary>
    int InitialStrength { get; }

    decimal CampaignMovementRemaining { get; }

    decimal CampaignMovementPoints { get; }

    /// <summary>
    /// The share of this round's campaign turn still unspent: 1 is a whole turn, 0 is none.
    /// </summary>
    /// <remarks>
    /// Derived here rather than left to the client, because picking up costs a whole turn and the two must not disagree about who still has one. Unspent
    /// movement carries into the next turn, so the share is capped at 1 rather than allowed above it.
    /// </remarks>
    decimal TurnRemaining { get; }

    /// <summary>The weight it can carry in all, its healthy individuals and its Player's technologies already counted.</summary>
    decimal CarryingCapacity { get; }

    /// <summary>
    /// The weight one individual carries, its Player's technologies already counted.
    /// </summary>
    /// <remarks>
    /// Sent as well as the total so the client can price what the wounded cost without dividing, which it could not do for a Force of nothing but wounded:
    /// that one carries nothing in all and still has a figure per individual.
    /// </remarks>
    decimal CarryingCapacityPerIndividual { get; }

    /// <summary>What is in its hold now, a stack per Asset.</summary>
    IReadOnlyCollection<ITakeResourcesAssetStack> Carrying { get; }
}
