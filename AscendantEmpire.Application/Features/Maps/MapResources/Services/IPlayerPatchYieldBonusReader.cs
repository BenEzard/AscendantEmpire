using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <summary>
/// Reads the most a Player's harvests can give above the normal yield, from their <c>PlayerMapResourceModifier</c> rows for <c>MaximumYieldBonus</c>.
/// </summary>
/// <remarks>
/// Reads through the caller's context, so a read made during the pipeline sees that pipeline's uncommitted writes.
/// </remarks>
internal interface IPlayerPatchYieldBonusReader
{
    /// <summary>
    /// The Player's bonuses. A Player with no modifiers, or no such Player, gets none.
    /// </summary>
    Task<PlayerPatchYieldBonuses> GetBonusesAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default);
}
