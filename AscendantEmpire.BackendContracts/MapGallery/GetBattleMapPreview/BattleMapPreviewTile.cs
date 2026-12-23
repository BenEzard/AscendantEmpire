using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.MapGallery.GetBattleMapPreview;

namespace AscendantEmpire.BackendContracts.MapGallery.GetBattleMapPreview;

public record BattleMapPreviewTile : IBattleMapPreviewTile
{
    public int X { get; init; }
    public int Y { get; init; }
    public int AltitudeLevel { get; init; }
    public BiomeType BiomeTypeId { get; init; }
    public BattleMapBiomeType BattleMapBiomeTypeId { get; init; }
}
