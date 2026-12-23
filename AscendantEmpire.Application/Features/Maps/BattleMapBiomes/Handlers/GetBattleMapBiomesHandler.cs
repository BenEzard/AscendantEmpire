using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Classes;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Handlers;

public record GetBattleMapBiomesRequest() : IRequest<ServiceResult<IReadOnlyCollection<DTBattleMapBiome>>>;

/// <summary>
/// Reads the whole Battle Map Biome catalogue, in type order.
/// </summary>
internal class GetBattleMapBiomesHandler(AscendantEmpireContext context) : IRequestHandler<GetBattleMapBiomesRequest, ServiceResult<IReadOnlyCollection<DTBattleMapBiome>>>
{
    public async Task<ServiceResult<IReadOnlyCollection<DTBattleMapBiome>>> Handle(GetBattleMapBiomesRequest request, CancellationToken cancellationToken)
    {
        List<DTBattleMapBiome> biomes = await context.BattleMapBiomes
            .AsNoTracking()
            .OrderBy(biome => biome.BattleMapBiomeTypeId)
            .Select(biome => new DTBattleMapBiome
            {
                BattleMapBiomeType = biome.BattleMapBiomeTypeId,
                Name = biome.Name,
                MapEditorHtmlColor = biome.MapEditorHtmlColor,
                MapEditorIcon = biome.MapEditorIcon
            })
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyCollection<DTBattleMapBiome>>.Succeed(biomes);
    }
}
