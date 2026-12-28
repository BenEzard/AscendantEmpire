using AscendantEmpire.FrontendContracts.MapGallery.GetBattleMapPreviewVision;
using AscendantEmpire.FrontendContracts.Maps;

namespace AscendantEmpire.BackendContracts.MapGallery.GetBattleMapPreviewVision;

public record BattleMapPreviewVision : IBattleMapPreviewVision
{
    public required IReadOnlyCollection<ICoord> SeenTiles { get; init; }
}
