namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

/// <summary>
/// One catalogue building with at least one standing in the Settlement.
/// </summary>
/// <remarks>Each upgrade step is a type of its own.</remarks>
public interface ISettlementBuildingType
{
    int BuildingId { get; }

    string Name { get; }

    string? Description { get; }

    /// <summary>The root-relative path of the image that identifies the building.</summary>
    string ImagePath { get; }

    /// <summary>The footprint of one building.</summary>
    int Footprint { get; }

    /// <summary>The construction work one takes, on the display scale.</summary>
    decimal MaxBuildPoints { get; }

    /// <summary>The hit points of a finished one, on the display scale.</summary>
    decimal MaxHitPoints { get; }

    /// <summary>Whether any catalogue building upgrades from this one, unlocked by the Player or not.</summary>
    bool DoesAnUpgradeExist { get; }

    /// <summary>
    /// How many buildings of the whole upgrade line stand in the Settlement.
    /// </summary>
    /// <remarks>Counted as <see cref="MaxNumberInSettlement"/> is, so it can exceed the number of <see cref="Instances"/>.</remarks>
    int NumberInSettlement { get; }

    /// <summary>How many of the upgrade line may stand in one Settlement, or null for no limit.</summary>
    int? MaxNumberInSettlement { get; }

    /// <summary>How many of this type the Player has across all their Settlements in the Game.</summary>
    int NumberInGame { get; }

    /// <summary>How many of this type the Player may have across all their Settlements, or null for no limit.</summary>
    int? MaxNumberInGame { get; }

    /// <summary>The buildings of this type in the Settlement.</summary>
    IReadOnlyCollection<ISettlementBuildingInstance> Instances { get; }
}
