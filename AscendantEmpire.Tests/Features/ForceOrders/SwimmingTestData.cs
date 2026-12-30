using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.ForceOrders;

/// <summary>
/// Sets up who can swim, for the campaign map and battle map step tests.
/// </summary>
internal static class SwimmingTestData
{
    internal static async Task AddTagAsync(IDbContextFactory<AscendantEmpireContext> dbFactory, int templateId, string tagCode)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync();

        context.CompiledUnitTemplateCapabilities.Add(new CompiledUnitTemplateCapability { CompiledUnitTemplateId = templateId, TagCode = tagCode, DisplayName = tagCode });
        await context.SaveChangesAsync();
    }

    internal static async Task AddSwimmingTechnologyAsync(IDbContextFactory<AscendantEmpireContext> dbFactory, int gameId, int playerId, TechnologyStatus status)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            GameId = gameId,
            PlayerId = playerId,
            Status = status,
            Technology = new Technology { Code = SwimmingRules.TECHNOLOGY_CODE, DisplayName = "Swimming", IconPath = string.Empty, Era = TechnologyEra.Stone, SortOrder = 1 }
        });
        await context.SaveChangesAsync();
    }
}
