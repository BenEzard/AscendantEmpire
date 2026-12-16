namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

/// <summary>
/// One Structure standing on a territory or ring tile.
/// </summary>
public interface ISettlementTerritoryStructure
{
    /// <summary>The kind's stable catalogue code, e.g. <c>village</c>, which the client's artwork is keyed on.</summary>
    string StructureCode { get; }

    /// <summary>The Settlement standing here, or <see langword="null"/> when this Structure isn't a Settlement.</summary>
    string? SettlementName { get; }

    double CompletionPercent { get; }
}
