using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.Domestic.Classes;

/// <summary>
/// The rations one Player feeds: their Forces, and each status and nationality of the people they hold. A full ration wherever none is set.
/// </summary>
internal sealed class PlayerRations(int playerId, Ration forceRation, IReadOnlyDictionary<(int AssetId, int NationalityPlayerId), Ration> populationRations)
{
    public int PlayerId { get; } = playerId;

    public Ration ForceRation { get; } = forceRation;

    /// <summary>
    /// The ration of the people of this status and nationality.
    /// </summary>
    public Ration For(int assetId, int nationalityPlayerId)
    {
        return populationRations.GetValueOrDefault((assetId, nationalityPlayerId), Ration.Full);
    }
}
