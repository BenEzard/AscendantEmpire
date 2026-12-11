using AscendantEmpire.Domain.Entities.Settlements;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// Whether a Settlement is founded in earnest, for every query that must not treat a construction site as one.
/// </summary>
/// <remarks>
/// A Settlement row is written when its founding starts, with no population, and is only a working Settlement once its Structure is finished. Read through the Structure
/// rather than stored, so it agrees with <c>StructureInstanceQueryExtensions</c> by construction.
/// </remarks>
internal static class SettlementQueryExtensions
{
    /// <summary>
    /// The Settlements whose Structure has been finished.
    /// </summary>
    public static IQueryable<Settlement> WhereComplete(this IQueryable<Settlement> settlements)
    {
        return settlements.Where(settlement => settlement.StructureInstance.CompletedOnTurnId != null);
    }
}
