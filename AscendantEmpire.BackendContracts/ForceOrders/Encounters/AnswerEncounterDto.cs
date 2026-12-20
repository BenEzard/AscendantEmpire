using AscendantEmpire.FrontendContracts.ForceOrders.Encounters;

namespace AscendantEmpire.BackendContracts.ForceOrders.Encounters;

public record class AnswerEncounterDto : IAnswerEncounterDto
{
    public int CampaignMapTileId { get; init; }
}
