namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// One quantity of one Asset a builder was carrying when the Structure it was building was finished.
/// </summary>
/// <remarks>
/// Read before the builder is removed, because its cargo bank goes with it. <see cref="RawQuantity"/> is scaled by <c>ScaledAmount.Scale</c>.
/// </remarks>
internal sealed record BuilderCargo(int StructureInstanceId, int AssetId, long RawQuantity);
