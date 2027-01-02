using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.FrontendContracts.CampaignMaps;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

public class DTForceStub : IForceStub
{
    public int Id { get; set; }
    public RecordType RecordType { get; set; }
    public int CommandId { get; set; }
    public required string ForceName { get; init; }
    public int OwnerPlayerId { get; init; }
    public int HealthyTroops { get; set; }
    public int InjuredTroops { get; set; }
    public int InitialStrength { get; set; }
    public int UnitTemplateId { get; set; }
    public bool? HasCampaignMovementRemaining { get; set; }
    public decimal? CampaignMovementRemaining { get; set; }
    public decimal? CampaignMovementPoints { get; set; }
    public MovementMode? MovementMode { get; set; }
    public IForceBuildingProgress? Building { get; set; }
}
