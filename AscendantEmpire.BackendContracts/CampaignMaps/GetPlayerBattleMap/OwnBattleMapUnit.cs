using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record OwnBattleMapUnit : BattleMapUnit, IOwnBattleMapUnit
{
    public int UnitInstanceId { get; init; }
    public int CommandId { get; init; }
    public required string ForceName { get; init; }
    public int? BattleGroupNumber { get; init; }
    public decimal BattleMovementRemaining { get; init; }
    public decimal BattleMovementPoints { get; init; }
    public MovementMode MovementMode { get; init; }
}
