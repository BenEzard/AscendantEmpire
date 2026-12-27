using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.UnitDesigns;

namespace AscendantEmpire.Application.Features.UnitComponents.Classes;

/// <summary>
/// Which Unit Templates a Player may use, shared so that what they are offered and what they may recruit cannot differ.
/// </summary>
internal static class PlayerTemplateQueries
{
    /// <summary>
    /// The global templates the Player has unlocked and not made obsolete, and their own designs.
    /// </summary>
    public static IQueryable<UnitTemplate> WhereAvailableTo(this IQueryable<UnitTemplate> templates, AscendantEmpireContext context, int gameId, int playerId)
    {
        IQueryable<int> unlockedTemplateIds = context.PlayerUnlockedTemplates
            .Where(unlock => unlock.PlayerId == playerId && unlock.ObsoleteOnTurn == null)
            .Select(unlock => unlock.UnitTemplateId);

        return templates.Where(template => unlockedTemplateIds.Contains(template.Id) || (template.GameId == gameId && template.PlayerId == playerId));
    }
}
