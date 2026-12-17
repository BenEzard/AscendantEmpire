using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// The single owner of which unit components and global unit templates a Player has unlocked because of what they have discovered.
/// </summary>
/// <remarks>
/// <para>
/// A component is unlocked by a <c>TechnologyGrant</c> of target type <c>UnitComponent</c> on a technology the Player has Discovered. A global template is unlocked
/// once its body and every component fitted into it are unlocked; templates are never granted directly.
/// </para>
/// <para>
/// Convergent and one-way, like <see cref="IPlayerOfficerRankUnlockService"/>: it adds the rows that are missing and never removes one, so a grant authored later
/// reaches a Player who already holds the technology at their next discovery. Obsolete grants are not applied yet.
/// </para>
/// </remarks>
internal interface IPlayerUnitUnlockService
{
    /// <summary>
    /// Adds the component and template unlock rows one Player's discoveries now earn.
    /// </summary>
    /// <param name="context">The context to work in, so this joins the caller's unit of work. The caller saves.</param>
    /// <param name="roundNumber">The Round stamped on each new unlock row.</param>
    /// <returns>The ids of the components and templates newly unlocked, for the caller to announce.</returns>
    Task<UnitUnlockResult> ReconcileAsync(AscendantEmpireContext context, int playerId, int roundNumber, CancellationToken cancellationToken);
}

/// <summary>
/// What one reconcile newly unlocked.
/// </summary>
internal sealed record UnitUnlockResult(IReadOnlyCollection<int> UnitComponentIds, IReadOnlyCollection<int> UnitTemplateIds);
