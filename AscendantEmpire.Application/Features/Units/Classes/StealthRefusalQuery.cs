using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.UnitDesigns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// Says why a Force cannot use Stealth, in the same words on both maps.
/// </summary>
internal static class StealthRefusalQuery
{
    /// <param name="templateIds">The templates of every Unit in the Force with troops left.</param>
    /// <returns>Why the Force cannot hide, or null when it can.</returns>
    internal static async Task<string?> GetRefusalAsync(AscendantEmpireContext context, IEnumerable<int> templateIds, CancellationToken cancelToken)
    {
        int[] distinctTemplateIds = [.. templateIds.Distinct()];

        string? conspicuousUnitName = await context.CompiledUnitTemplates
            .Where(compiled => distinctTemplateIds.Contains(compiled.UnitTemplateId))
            .Where(compiled => compiled.Capabilities.Any(capability => capability.TagCode == CapabilityTagCodes.CONSPICUOUS))
            .Select(compiled => compiled.DisplayName)
            .FirstOrDefaultAsync(cancelToken);

        return conspicuousUnitName is null ? null : $"{conspicuousUnitName} is too conspicuous to hide, so its force cannot use Stealth.";
    }
}
