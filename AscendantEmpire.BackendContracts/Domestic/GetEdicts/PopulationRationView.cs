using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.BackendContracts.Domestic.GetEdicts;

/// <summary>
/// One kind of the people a player holds, a status of one nationality, and the ration it is fed.
/// </summary>
public record PopulationRationView
{
    /// <summary>The status asset: Civilians or a subjugated status.</summary>
    public required int AssetId { get; init; }

    public required string AssetName { get; init; }

    public required int NationalityPlayerId { get; init; }

    /// <summary>The faction name of the people's own player.</summary>
    public required string NationalityName { get; init; }

    public required bool IsCivilians { get; init; }

    public required Ration Ration { get; init; }
}
