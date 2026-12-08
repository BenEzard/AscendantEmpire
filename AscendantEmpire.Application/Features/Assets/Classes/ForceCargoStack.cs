namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// One Asset a Force is carrying, with everything needed to show it and to weigh it.
/// </summary>
internal sealed record ForceCargoStack(
    int AssetId,
    string AssetDisplayName,
    string AssetIconPath,
    long QuantityRaw,
    long CarryingWeightRaw);
