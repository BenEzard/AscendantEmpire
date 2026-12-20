namespace AscendantEmpire.FrontendContracts.ForceOrders.Encounters;

/// <summary>
/// The body of a decision to stay put beside the enemies on a tile, whether unseen or not.
/// </summary>
public interface IAnswerEncounterDto
{
    int CampaignMapTileId { get; }
}
