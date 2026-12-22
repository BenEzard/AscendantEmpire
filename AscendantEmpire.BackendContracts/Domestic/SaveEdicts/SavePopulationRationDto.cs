using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.BackendContracts.Domestic.SaveEdicts;

/// <summary>
/// The ration for one status of one nationality. Civilians must be the player's own people, and a subjugated status another player's in the same game.
/// </summary>
public record SavePopulationRationDto
{
    public required int AssetId { get; init; }

    public required int NationalityPlayerId { get; init; }

    public required Ration Ration { get; init; }
}
