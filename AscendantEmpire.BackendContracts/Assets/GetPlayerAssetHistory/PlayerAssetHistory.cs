using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.BackendContracts.Assets.GetPlayerAssetHistory;

/// <summary>
/// How one Player's stock of one Asset has moved, Round by Round.
/// </summary>
/// <remarks>
/// Every amount is scaled by <c>ScaledAmount.Scale</c>, as the records store them. Convert at the edge.
/// </remarks>
public record PlayerAssetHistory
{
    public required int AssetId { get; init; }

    public required int CurrentRoundNumber { get; init; }

    /// <summary>
    /// The recorded Rounds, oldest first and without gaps, ending with the current one.
    /// </summary>
    public required IReadOnlyCollection<PlayerAssetHistoryRound> Rounds { get; init; }

    /// <summary>
    /// Every Settlement that produced the Asset this Round or last, the largest producer this Round first.
    /// </summary>
    public required IReadOnlyCollection<PlayerAssetHistorySettlement> Settlements { get; init; }
}

/// <summary>
/// What happened to the Asset in one Round, and how much was held as it ended.
/// </summary>
/// <remarks>
/// The current Round has not ended, so its totals are what is held now and its usage is what has been used so far.
/// </remarks>
public record PlayerAssetHistoryRound
{
    public required int RoundNumber { get; init; }

    /// <summary>The whole amount produced, including <see cref="RawLost"/>.</summary>
    public required long RawProduced { get; init; }

    /// <summary>The part of <see cref="RawProduced"/> no store had room for.</summary>
    public required long RawLost { get; init; }

    public required long RawUsed { get; init; }

    /// <summary>Everything held, strategic reserves included.</summary>
    public required long RawGrandTotal { get; init; }

    public required long RawTotalWithoutReserves { get; init; }
}

/// <summary>
/// What one Settlement produced of the Asset this Round and last.
/// </summary>
public record PlayerAssetHistorySettlement
{
    public required int SettlementId { get; init; }

    /// <summary>The Settlement's name, or <see langword="null"/> for a tier that is not named.</summary>
    public required string? Name { get; init; }

    public required SettlementTier Tier { get; init; }

    public required int XCoord { get; init; }

    public required int YCoord { get; init; }

    public required long RawProducedThisRound { get; init; }

    public required long RawLostThisRound { get; init; }

    /// <summary>What it produced last Round, or <see langword="null"/> when last Round was not recorded.</summary>
    public required long? RawProducedLastRound { get; init; }
}
