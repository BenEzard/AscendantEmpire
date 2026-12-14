using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.FrontendContracts.Structures.GetStructureDisplayInfo;

namespace AscendantEmpire.BackendContracts.Structures.GetStructureDisplayInfo;

/// <inheritdoc cref="IStructureDisplayInfo" />
public record StructureDisplayInfo : IStructureDisplayInfo
{
    public int StructureId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string MapImagePath { get; init; } = string.Empty;
    public TileSlotType RequiresSlotType { get; init; }
}
