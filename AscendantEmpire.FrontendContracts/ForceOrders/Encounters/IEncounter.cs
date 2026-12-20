using AscendantEmpire.Domain.Enums.Diplomacy;

namespace AscendantEmpire.FrontendContracts.ForceOrders.Encounters;

/// <summary>
/// One tile the caller shares with an enemy they have discovered and not yet decided about.
/// </summary>
/// <remarks>
/// Describes only the enemies the caller has spotted. Anybody else hiding on the tile is neither counted nor hinted at.
/// </remarks>
public interface IEncounter
{
    int CampaignMapTileId { get; }
    int XCoord { get; }
    int YCoord { get; }

    /// <summary>The caller's Forces on the tile, all of which can make contact.</summary>
    IReadOnlyCollection<int> OwnUnitInstanceIds { get; }

    /// <summary>The caller's Forces that can attack, which leaves out any that is building. Empty means Attack cannot be taken.</summary>
    IReadOnlyCollection<int> AttackingUnitInstanceIds { get; }

    /// <summary>Whose Forces were spotted. An id missing from the players list belongs to a people the caller has not met.</summary>
    IReadOnlyCollection<int> EnemyPlayerIds { get; }

    /// <summary>Whether any of them has spotted the caller's Forces there.</summary>
    bool IsSpottedByEnemy { get; }

    /// <summary>What the caller may choose, in the order to show it.</summary>
    IReadOnlyCollection<EncounterOption> Options { get; }
}
