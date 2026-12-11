using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Application.Features.Structures.Classes;

/// <summary>
/// The one definition of whether a Structure is finished, for every query that needs to tell.
/// </summary>
/// <remarks>
/// <see cref="StructureInstance.CompletedOnTurnId"/> is the fact, and only <c>StructureLifecycleWriter</c> sets it. These name it, so no reader writes the null test by hand
/// and no second flag can drift from it.
/// </remarks>
internal static class StructureInstanceQueryExtensions
{
    /// <summary>
    /// The Structures that have been finished.
    /// </summary>
    public static IQueryable<StructureInstance> WhereComplete(this IQueryable<StructureInstance> structures)
    {
        return structures.Where(structure => structure.CompletedOnTurnId != null);
    }

    /// <summary>
    /// The Structures still being built.
    /// </summary>
    public static IQueryable<StructureInstance> WhereUnderConstruction(this IQueryable<StructureInstance> structures)
    {
        return structures.Where(structure => structure.CompletedOnTurnId == null);
    }
}
