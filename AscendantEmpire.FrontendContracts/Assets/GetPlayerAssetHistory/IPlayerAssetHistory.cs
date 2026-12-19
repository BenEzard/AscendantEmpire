using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.FrontendContracts.Assets.GetPlayerAssetHistory;

/// <summary>
/// How the Player's stock of one Asset has moved, Round by Round.
/// </summary>
/// <remarks>
/// Every amount is a whole number, rounded down.
/// </remarks>
public interface IPlayerAssetHistory
{
    int AssetId { get; }

    int CurrentRoundNumber { get; }

    /// <summary>
    /// The recorded Rounds, oldest first and without gaps, ending with the current one.
    /// </summary>
    /// <remarks>
    /// Rounds played before the Game began recording are left out rather than sent as zero, so there may be fewer than were asked for.
    /// </remarks>
    IReadOnlyCollection<IPlayerAssetHistoryRound> Rounds { get; }

    /// <summary>
    /// Every Settlement that produced the Asset this Round or last, the largest producer this Round first.
    /// </summary>
    IReadOnlyCollection<IPlayerAssetHistorySettlement> Settlements { get; }
}

/// <summary>
/// What happened to the Asset in one Round, and how much was held as it ended.
/// </summary>
/// <remarks>
/// The current Round has not ended, so its totals are what is held now and its usage is what has been used so far.
/// </remarks>
public interface IPlayerAssetHistoryRound
{
    int RoundNumber { get; }

    /// <summary>The whole amount produced, including <see cref="Lost"/>.</summary>
    long Produced { get; }

    /// <summary>The part of <see cref="Produced"/> no store had room for.</summary>
    long Lost { get; }

    /// <summary>What reached the stores: <see cref="Produced"/> less <see cref="Lost"/>.</summary>
    long Added { get; }

    long Used { get; }

    /// <summary>Everything held, strategic reserves included.</summary>
    long GrandTotal { get; }

    long TotalWithoutReserves { get; }
}

/// <summary>
/// What one Settlement produced of the Asset this Round and last.
/// </summary>
public interface IPlayerAssetHistorySettlement
{
    int SettlementId { get; }

    /// <summary>The Settlement's name, or null for a tier that is not named.</summary>
    string? Name { get; }

    SettlementTier Tier { get; }

    int XCoord { get; }

    int YCoord { get; }

    long ProducedThisRound { get; }

    long LostThisRound { get; }

    /// <summary>What it produced last Round, or null when last Round was not recorded.</summary>
    long? ProducedLastRound { get; }
}
