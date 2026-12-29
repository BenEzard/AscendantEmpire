using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <inheritdoc cref="IPlayerExtractionRateReader" />
internal sealed class PlayerExtractionRateReader : IPlayerExtractionRateReader
{
    public async Task<PlayerExtractionRates> GetRatesAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default)
    {
        List<ExtractionModifier> totals = await context.PlayerExtractionModifiers
            .Where(modifier => modifier.PlayerId == playerId)
            .GroupBy(modifier => modifier.ExtractionMethod)
            .Select(group => new ExtractionModifier(group.Key, group.Sum(modifier => modifier.FlatValue), group.Sum(modifier => modifier.PercentValue)))
            .ToListAsync(cancelToken);

        return PlayerExtractionRates.FromModifiers(playerId, ExtractionRateCalculator.BASE_STRIP_RATES, totals);
    }
}
