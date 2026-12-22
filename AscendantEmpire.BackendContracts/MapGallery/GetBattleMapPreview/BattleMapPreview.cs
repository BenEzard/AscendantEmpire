using AscendantEmpire.FrontendContracts.MapGallery.GetBattleMapPreview;

namespace AscendantEmpire.BackendContracts.MapGallery.GetBattleMapPreview;

public record BattleMapPreview : IBattleMapPreview
{
    public int Size { get; init; }
    public required string Seed { get; init; }
    public required IReadOnlyCollection<IBattleMapPreviewTile> Tiles { get; init; }
}
