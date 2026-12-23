using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.BattleMapBiomes;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Handlers;

public record UpsertBattleMapBiomesRequest(IReadOnlyCollection<UpsertBattleMapBiomeDto> Biomes) : IRequest<ServiceResultBase>;

/// <summary>
/// Creates or updates Battle Map Biomes, matching on their type.
/// </summary>
/// <remarks>
/// The catalogue has no write endpoint, so the seed step is the only caller; it still goes through a handler so the seed can dispatch it like every other step.
/// </remarks>
internal class UpsertBattleMapBiomesHandler(
    ILogger<UpsertBattleMapBiomesHandler> logger,
    AscendantEmpireContext context
    ) : IRequestHandler<UpsertBattleMapBiomesRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(UpsertBattleMapBiomesRequest request, CancellationToken cancellationToken)
    {
        if (request.Biomes.Count == 0)
        {
            return Fail("At least one battle map biome must be provided.");
        }

        BattleMapBiomeType[] duplicateTypes = [.. request.Biomes
            .GroupBy(biome => biome.BattleMapBiomeType)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        if (duplicateTypes.Length > 0)
        {
            return Fail($"Duplicate battle map biome(s): {string.Join(", ", duplicateTypes)}");
        }

        Dictionary<BattleMapBiomeType, BattleMapBiome> existing = await context.BattleMapBiomes
            .ToDictionaryAsync(biome => biome.BattleMapBiomeTypeId, cancellationToken);

        foreach (UpsertBattleMapBiomeDto biome in request.Biomes)
        {
            if (!existing.TryGetValue(biome.BattleMapBiomeType, out BattleMapBiome? entity))
            {
                entity = new BattleMapBiome { BattleMapBiomeTypeId = biome.BattleMapBiomeType };
                context.BattleMapBiomes.Add(entity);
            }

            entity.Name = biome.Name;
            entity.MapEditorHtmlColor = biome.MapEditorHtmlColor;
            entity.MapEditorIcon = biome.MapEditorIcon;
        }

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Upserted {Count} battle map biome(s).", request.Biomes.Count);

        return SuccessNoContent();
    }
}
