using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.FrontendContracts.CampaignMaps;

public interface IForceStub
{
    public int Id { get; }
    public RecordType RecordType { get; }

    /// <summary>
    /// The Command this Unit is in. Units sharing one are drawn, selected and moved as one Force.
    /// </summary>
    public int CommandId { get; }

    /// <summary>
    /// The name of the Force this Unit is in, ready to show. A Force the observing player does not own is named for its faction, or as unknown before first contact.
    /// </summary>
    public string ForceName { get; }

    /// <summary>
    /// The player who owns this Force — ownership, not command.
    /// </summary>
    public int OwnerPlayerId { get; init; }

    public int HealthyTroops { get; }
    public int InjuredTroops { get; }
    public int InitialStrength { get; set; }
    public int UnitTemplateId { get; }

    /// <summary>
    /// Whether this Force still has campaign movement left this turn, or <c>null</c> when the observing player does not own it.
    /// </summary>
    public bool? HasCampaignMovementRemaining { get; }

    /// <summary>
    /// The campaign movement points this Force has left this turn, or <c>null</c> when the observing player does not own it.
    /// </summary>
    /// <remarks>
    /// May be negative: a Force holding any movement at all may enter a tile and pays its whole cost, so it can finish a step in debt.
    /// May also exceed <see cref="CampaignMovementPoints"/>, because unspent movement is carried into the next turn on top of the allowance.
    /// Masked for the same reason as <see cref="HasCampaignMovementRemaining"/> — how far an enemy can still move is intel the vision rules never granted.
    /// </remarks>
    public decimal? CampaignMovementRemaining { get; }

    /// <summary>
    /// This Force's full movement allowance for a turn, or <c>null</c> when the observing player does not own it.
    /// </summary>
    /// <remarks>The denominator for <see cref="CampaignMovementRemaining"/>, so the client can show what is left as a proportion of a full turn.</remarks>
    public decimal? CampaignMovementPoints { get; }

    /// <summary>
    /// How this Force travels, or <c>null</c> when the observing player does not own it. Always Unafraid while it is building.
    /// </summary>
    public MovementMode? MovementMode { get; }

    /// <summary>
    /// The Settlement this Force is building, or <c>null</c> when it is not building one or the observing player does not own it.
    /// </summary>
    public IForceBuildingProgress? Building { get; }
}