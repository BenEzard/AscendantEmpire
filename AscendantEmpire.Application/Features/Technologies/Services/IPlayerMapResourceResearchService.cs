using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// Marks the MapResourceTypes a Player's discovered technologies grant them as researched, which is what lets them extract a type that requires it.
/// </summary>
/// <remarks>
/// Convergent and one-way, like <see cref="IPlayerAssetUnlockService"/>: it never clears or restamps a type already researched, so a grant authored later reaches a
/// Player who already holds the technology at their next discovery. Obsolete grants are not applied.
/// </remarks>
internal interface IPlayerMapResourceResearchService
{
    /// <summary>
    /// Stamps every type one Player's discoveries now grant, adding a row for a type they have none for.
    /// </summary>
    /// <param name="context">The context to work in, so this joins the caller's unit of work. The caller saves.</param>
    /// <param name="roundNumber">The Round stamped on each newly researched type.</param>
    Task ReconcileAsync(AscendantEmpireContext context, int gameId, int playerId, int roundNumber, CancellationToken cancellationToken);
}
