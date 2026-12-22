using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// Unlocks the Assets a Player's discovered technologies grant them.
/// </summary>
/// <remarks>
/// <para>
/// An Asset is unlocked by a <c>TechnologyGrant</c> of target type <c>Asset</c> on a technology the Player has Discovered. Its meta-category is unlocked with it,
/// because an Asset under a meta-category the Player does not have can never be shown.
/// </para>
/// <para>
/// Convergent and one-way, like <see cref="IPlayerUnitUnlockService"/>: it adds the rows that are missing and never changes or removes one, so a grant authored
/// later reaches a Player who already holds the technology at their next discovery. Obsolete grants are not applied yet.
/// </para>
/// </remarks>
internal interface IPlayerAssetUnlockService
{
    /// <summary>
    /// Adds the Asset and meta-category unlock rows one Player's discoveries now earn.
    /// </summary>
    /// <param name="context">The context to work in, so this joins the caller's unit of work. The caller saves.</param>
    /// <param name="roundNumber">The Round stamped on each new unlock row.</param>
    Task ReconcileAsync(AscendantEmpireContext context, int playerId, int roundNumber, CancellationToken cancellationToken);
}
