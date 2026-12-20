using AscendantEmpire.Domain.Enums.Diplomacy;

namespace AscendantEmpire.BackendContracts.ForceOrders.Encounters;

/// <summary>
/// One tile a Player shares with an enemy they have spotted and not yet answered for, as the handler returns it.
/// </summary>
public record Encounter
{
    public required int CampaignMapTileId { get; init; }
    public required int XCoord { get; init; }
    public required int YCoord { get; init; }
    public required IReadOnlyCollection<int> OwnUnitInstanceIds { get; init; }
    public required IReadOnlyCollection<int> AttackingUnitInstanceIds { get; init; }
    public required IReadOnlyCollection<int> EnemyPlayerIds { get; init; }
    public required bool IsSpottedByEnemy { get; init; }
    public required IReadOnlyCollection<EncounterOption> Options { get; init; }
}
