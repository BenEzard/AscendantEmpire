namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

/// <summary>
/// One building standing in a Settlement.
/// </summary>
public interface ISettlementBuildingInstance
{
    int Id { get; }

    /// <summary>The construction work done so far, on the display scale.</summary>
    decimal CurrentBuildPoints { get; }

    /// <summary>Its current hit points, on the display scale.</summary>
    decimal CurrentHitPoints { get; }

    bool IsAtMaxBuildPoints { get; }

    bool IsAtMaxHealth { get; }
}
