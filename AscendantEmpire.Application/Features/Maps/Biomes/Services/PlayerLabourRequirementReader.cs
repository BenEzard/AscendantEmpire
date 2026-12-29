using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Services;

/// <inheritdoc cref="IPlayerLabourRequirementReader" />
internal sealed class PlayerLabourRequirementReader : IPlayerLabourRequirementReader
{
    public async Task<PlayerLabourRequirements> GetRequirementsAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default)
    {
        Dictionary<BiomeType, int> baseRequirements = await context.CampaignBiomes
            .ToDictionaryAsync(biome => biome.BiomeTypeId, biome => biome.LabourRequirement, cancelToken);

        List<LabourModifier> totals = await context.PlayerLabourModifiers
            .Where(modifier => modifier.PlayerId == playerId)
            .GroupBy(modifier => modifier.BiomeTypeId)
            .Select(group => new LabourModifier(group.Key, group.Sum(modifier => modifier.FlatValue), group.Sum(modifier => modifier.PercentValue)))
            .ToListAsync(cancelToken);

        return PlayerLabourRequirements.FromModifiers(playerId, baseRequirements, totals);
    }
}
