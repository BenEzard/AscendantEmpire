using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <inheritdoc cref="IPlayerExtractionRateReader" />
internal sealed class PlayerExtractionRateReader : IPlayerExtractionRateReader
{
    public async Task<PlayerExtractionRates> GetRatesAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default)
    {
        var totals = await context.PlayerExtractionModifiers
            .Where(modifier => modifier.PlayerId == playerId)
            .GroupBy(modifier => modifier.ExtractionMethod)
            .Select(group => new
            {
                ExtractionMethod = group.Key,
                FlatValue = group.Sum(modifier => modifier.FlatValue),
                PercentValue = group.Sum(modifier => modifier.PercentValue)
            })
            .ToListAsync(cancelToken);

        // The null method is the every-method total, which counts towards each method. Held apart, since a dictionary cannot key on null.
        ModifierTotals everyMethodTotals = totals
            .Where(group => group.ExtractionMethod == null)
            .Select(group => new ModifierTotals(group.FlatValue, group.PercentValue))
            .SingleOrDefault();

        Dictionary<ExtractionMethod, ModifierTotals> totalsByMethod = totals
            .Where(group => group.ExtractionMethod != null)
            .ToDictionary(group => group.ExtractionMethod!.Value, group => new ModifierTotals(group.FlatValue, group.PercentValue));

        Dictionary<ExtractionMethod, ScaledPercent> rates = ExtractionRateCalculator.BASE_STRIP_RATES.ToDictionary(
            entry => entry.Key,
            entry =>
            {
                ModifierTotals methodTotals = totalsByMethod.GetValueOrDefault(entry.Key);

                return ExtractionRateCalculator.CalculateStripRate(
                    entry.Value,
                    ScaledPercent.FromRaw(checked(methodTotals.FlatValue + everyMethodTotals.FlatValue)),
                    ScaledPercent.FromRaw(checked(methodTotals.PercentValue + everyMethodTotals.PercentValue)));
            });

        return new PlayerExtractionRates(playerId, rates);
    }

    private readonly record struct ModifierTotals(long FlatValue, long PercentValue);
}
