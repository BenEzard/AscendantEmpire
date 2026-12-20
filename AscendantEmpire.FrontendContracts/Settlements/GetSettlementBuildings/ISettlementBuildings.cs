namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

/// <summary>
/// The buildings standing in a Settlement, for the Settlement Manager's Buildings page.
/// </summary>
public interface ISettlementBuildings
{
    int SettlementId { get; }

    /// <summary>The Construction Capacity of the Settlement's tier.</summary>
    int MaxFootprint { get; }

    /// <summary>The summed footprint of every building in the Settlement.</summary>
    int CurrentFootprint { get; }

    /// <summary>The types with at least one building in the Settlement, by name.</summary>
    IReadOnlyCollection<ISettlementBuildingType> Buildings { get; }
}
