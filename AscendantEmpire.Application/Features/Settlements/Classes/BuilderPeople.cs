namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// The people of a builder whose Structure was finished, who become the first population of its Settlement.
/// </summary>
/// <remarks>
/// Read before the builder is removed, as its cargo is. A Force is a single cohort, so this is one population segment's worth: the builder's injured arrive as the
/// segment's sick.
/// </remarks>
/// <param name="HomeSettlementId">Where the builder was recruited, which separates equidistant parents for a camp it built.</param>
internal sealed record BuilderPeople(
    int StructureInstanceId,
    int PopulationAssetId,
    int NationalityPlayerId,
    int? ControlledSinceRound,
    int HealthyCount,
    int InjuredCount,
    int? HomeSettlementId);
