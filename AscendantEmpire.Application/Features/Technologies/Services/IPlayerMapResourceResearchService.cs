using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// Applies what a Player's discovered technologies do for MapResources: researching types so they can be extracted, unlocking types and layers so they can be found, and
/// changing how likely a find is.
/// </summary>
/// <remarks>
/// <para>
/// Research is one-way, like <see cref="IPlayerAssetUnlockService"/>: it never clears or restamps a type already researched. Obsolete grants are not applied.
/// </para>
/// <para>
/// Unlocks and likelihood modifiers are kept equal to the catalogue, like <see cref="IPlayerTechnologyYieldModifierService"/>: a retuned grant replaces what the Player holds
/// and a withdrawn one is taken away. Either way, a change to the catalogue reaches a Player who already holds the technology at their next discovery.
/// </para>
/// </remarks>
internal interface IPlayerMapResourceResearchService
{
    /// <summary>
    /// Brings one Player's researched types, unlocks and likelihood modifiers into line with their discoveries.
    /// </summary>
    /// <param name="context">The context to work in, so this joins the caller's unit of work. The caller saves.</param>
    /// <param name="roundNumber">The Round stamped on each newly researched type.</param>
    Task ReconcileAsync(AscendantEmpireContext context, int gameId, int playerId, int roundNumber, CancellationToken cancellationToken);
}
