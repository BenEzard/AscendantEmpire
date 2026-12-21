using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// What one of a Settlement's people eats in a Round: the standard human body's Food <c>SupplySet</c> and its per-person quantity in rations.
/// </summary>
/// <remarks>
/// Read from the catalogue, so a Settlement and a Force of the same people eat the same thing, and the harvest prices a tile's food in the same rations the meal
/// draws.
/// </remarks>
internal sealed record SettlementDiet(int SupplySetId, long QuantityPerPerson)
{
    /// <summary>
    /// The diet, or <see langword="null"/> where the human body has no Food requirement, which is a seeding fault the caller reports.
    /// </summary>
    public static async Task<SettlementDiet?> ReadAsync(AscendantEmpireContext context, CancellationToken cancelToken = default)
    {
        return await context.UnitComponentSupplyRequirements
            .Where(requirement => requirement.UnitComponent.Code == UnitComponentSeedData.HUMAN_BODY_CODE)
            .Where(requirement => requirement.SupplySet.SupplyType == SupplyType.Food)
            .Select(requirement => new SettlementDiet(requirement.SupplySetId, requirement.Quantity))
            .SingleOrDefaultAsync(cancelToken);
    }
}
