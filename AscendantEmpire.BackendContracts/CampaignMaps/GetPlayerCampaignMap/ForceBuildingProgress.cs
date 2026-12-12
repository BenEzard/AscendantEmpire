using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.FrontendContracts.CampaignMaps;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;

/// <inheritdoc cref="IForceBuildingProgress"/>
public record ForceBuildingProgress : IForceBuildingProgress
{
    /// <inheritdoc />
    public required int StructureInstanceId { get; init; }

    /// <inheritdoc />
    public required SettlementTier Tier { get; init; }

    /// <inheritdoc />
    public required decimal BuildPointsProgress { get; init; }

    /// <inheritdoc />
    public required decimal BuildPointsRequired { get; init; }

    /// <inheritdoc />
    public required decimal BuildPointsPerTurn { get; init; }

    /// <inheritdoc />
    public required int TurnsToComplete { get; init; }
}
