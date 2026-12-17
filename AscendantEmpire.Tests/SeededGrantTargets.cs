using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests;

/// <summary>
/// Stand-in rows for the catalogue entries the real <c>TechnologySeedData</c> grants, for tests that upsert it without seeding those catalogues.
/// </summary>
/// <remarks>
/// The upsert rejects a grant whose target code does not resolve, so the codes have to exist; nothing else about them matters to a technology test.
/// </remarks>
internal static class SeededGrantTargets
{
    /// <summary>
    /// Adds and saves a bare component for each granted component code the context does not already hold.
    /// </summary>
    public static async Task AddUnitComponentsAsync(AscendantEmpireContext context)
    {
        string[] grantedCodes = [.. TechnologySeedData.Build()
            .SelectMany(technology => technology.Grants)
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.UnitComponent)
            .Select(grant => grant.TargetCode)
            .Distinct()];

        HashSet<string> existingCodes = [.. await context.UnitComponents
            .Where(component => grantedCodes.Contains(component.Code))
            .Select(component => component.Code)
            .ToArrayAsync()];

        context.UnitComponents.AddRange(grantedCodes
            .Where(code => !existingCodes.Contains(code))
            .Select(code => new UnitComponent { Code = code, DisplayName = code, ComponentType = ComponentType.Weapon }));

        await context.SaveChangesAsync();
    }
}
