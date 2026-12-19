using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;

/// <summary>
/// One kind of building to create or update in the catalogue, matched on <see cref="Code"/>.
/// </summary>
public record UpsertBuildingDto
{
    public required string Code { get; init; }

    public required string DisplayName { get; init; }

    public string? Description { get; init; }

    public required string ImagePath { get; init; }

    public required SettlementTier MinSettlementTier { get; init; }

    /// <summary>The highest tier that may construct it, or <see langword="null"/> for no upper limit.</summary>
    public SettlementTier? MaxSettlementTier { get; init; }

    /// <summary>The code of the building this one is an upgrade of, which may be in the same request or already stored.</summary>
    public string? UpgradesFromCode { get; init; }

    public int Footprint { get; init; }

    /// <summary>How many of its upgrade line may stand in one Settlement, or <see langword="null"/> for no limit.</summary>
    public int? CoExistInSettlement { get; init; } = 1;

    /// <summary>How many may stand across one empire, or <see langword="null"/> for no limit.</summary>
    public int? CoExistInEmpire { get; init; }

    /// <summary>Raw Scale-1,000.</summary>
    public required long BuildPointsRequired { get; init; }

    /// <summary>Raw Scale-1,000.</summary>
    public required long MaxHitPoints { get; init; }

    /// <summary>Every storage grant the building has: a stored grant missing from here is removed.</summary>
    public IReadOnlyCollection<UpsertBuildingStorageGrantDto> StorageGrants { get; init; } = [];
}
