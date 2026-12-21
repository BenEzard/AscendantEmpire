using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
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

        var totals = await context.PlayerLabourModifiers
            .Where(modifier => modifier.PlayerId == playerId)
            .GroupBy(modifier => modifier.BiomeTypeId)
            .Select(group => new
            {
                BiomeTypeId = group.Key,
                FlatValue = group.Sum(modifier => modifier.FlatValue),
                PercentValue = group.Sum(modifier => modifier.PercentValue)
            })
            .ToListAsync(cancelToken);

        // The null biome is the every-biome total, which counts towards each biome. Held apart, since a dictionary cannot key on null.
        ModifierTotals everyBiomeTotals = totals
            .Where(group => group.BiomeTypeId == null)
            .Select(group => new ModifierTotals(group.FlatValue, group.PercentValue))
            .SingleOrDefault();

        Dictionary<BiomeType, ModifierTotals> totalsByBiome = totals
            .Where(group => group.BiomeTypeId != null)
            .ToDictionary(group => group.BiomeTypeId!.Value, group => new ModifierTotals(group.FlatValue, group.PercentValue));

        Dictionary<BiomeType, int> requirements = baseRequirements.ToDictionary(
            entry => entry.Key,
            entry =>
            {
                ModifierTotals biomeTotals = totalsByBiome.GetValueOrDefault(entry.Key);

                return LabourRequirementCalculator.CalculateRequirement(
                    entry.Value,
                    ScaledAmount.FromRaw(checked(biomeTotals.FlatValue + everyBiomeTotals.FlatValue)),
                    ScaledPercent.FromRaw(checked(biomeTotals.PercentValue + everyBiomeTotals.PercentValue)));
            });

        return new PlayerLabourRequirements(playerId, requirements);
    }

    private readonly record struct ModifierTotals(long FlatValue, long PercentValue);
}
