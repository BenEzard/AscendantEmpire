using AscendantEmpire.Domain.Enums.Diplomacy;
using AscendantEmpire.FrontendContracts.ForceOrders.Encounters;

namespace AscendantEmpire.Application.Features.Diplomacy.Classes;

/// <inheritdoc cref="IEncounter"/>
public class DTEncounter : IEncounter
{
    public int CampaignMapTileId { get; set; }
    public int XCoord { get; set; }
    public int YCoord { get; set; }
    public IReadOnlyCollection<int> OwnUnitInstanceIds { get; set; } = [];
    public IReadOnlyCollection<int> AttackingUnitInstanceIds { get; set; } = [];
    public IReadOnlyCollection<int> EnemyPlayerIds { get; set; } = [];
    public bool IsSpottedByEnemy { get; set; }
    public IReadOnlyCollection<EncounterOption> Options { get; set; } = [];
}
