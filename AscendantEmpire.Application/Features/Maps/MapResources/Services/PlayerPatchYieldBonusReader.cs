using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Domain.Enums.MapResources;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <inheritdoc cref="IPlayerPatchYieldBonusReader" />
internal sealed class PlayerPatchYieldBonusReader : IPlayerPatchYieldBonusReader
{
    public async Task<PlayerPatchYieldBonuses> GetBonusesAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default)
    {
        return new PlayerPatchYieldBonuses(await context.PlayerMapResourceModifiers
            .Where(modifier => modifier.PlayerId == playerId && modifier.Target == MapResourceModifierTarget.MaximumYieldBonus && modifier.MapResourceTypeId != null)
            .Select(modifier => new PatchYieldBonus(modifier.MapResourceTypeId!.Value,modifier.BiomeTypeId, modifier.CampaignMapGeographyTypeId, modifier.FlatValue))
            .ToListAsync(cancelToken));
    }
}
