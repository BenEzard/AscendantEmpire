namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// The single owner of whether a Player's technology is Locked or Available.
/// </summary>
/// <remarks>
/// <para>
/// <c>PlayerTechnology.Status</c> is a materialised cache of a pure function: a technology is available once all of its mandatory prerequisites are discovered,
/// at least one of its optional ones is where it has any, and every one of its requirements is met. Storing it means a read need not recompute it, at the cost
/// of needing one place that puts it right.
/// </para>
/// <para>
/// Requirements count the completed Settlements the Player founded. Camps do not count; a Settlement since razed or captured still does.
/// </para>
/// <para>
/// Call it at the end of every Turn and after any discovery. <b>The end-of-Turn call is what notices everything that is not a discovery</b>: a Settlement
/// finishing, or a seed that added a technology, an edge or a requirement. A newly seeded technology leaves every Player in every existing game with no row
/// for it at all, and only a reconcile backfills one.
/// </para>
/// <para>
/// Being idempotent is what makes it safe to call freely, more than once before a save included. Do not optimise it away into the callers.
/// </para>
/// </remarks>
internal interface IPlayerTechnologyAvailabilityService
{
    /// <summary>
    /// Backfills any missing rows and recomputes every Locked/Available status for one Player.
    /// </summary>
    /// <remarks>
    /// Unlocked and Discovered rows are left alone: both are facts about what the Player did, not derivations, and a technology does not become unreachable
    /// again because its prerequisites were re-authored.
    /// </remarks>
    /// <param name="context">The context to work in, so this can join a caller's unit of work. The caller saves.</param>
    /// <param name="gameId">The Game the Player belongs to.</param>
    /// <param name="playerId">The Player to reconcile.</param>
    /// <param name="cancellationToken">Cancels the work in flight.</param>
    /// <returns>What the reconcile did, including which technologies became available — see <see cref="AvailabilityReconcileResult"/>.</returns>
    Task<AvailabilityReconcileResult> ReconcileAsync(
        Data.AscendantEmpireContext context,
        int gameId,
        int playerId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Reconciles every Player in one Game, reading the catalogue once rather than once per Player.
    /// </summary>
    /// <param name="context">The context to work in. The caller saves.</param>
    /// <param name="gameId">The Game whose Players to reconcile.</param>
    /// <param name="cancellationToken">Cancels the work in flight.</param>
    /// <returns>
    /// What the reconcile did across every Player, with the newly-available ids unioned over them. Game setup is the only caller and ignores the ids, which is
    /// what keeps a Game's first Round from opening with its root technologies announced as news.
    /// </returns>
    Task<AvailabilityReconcileResult> ReconcileGameAsync(
        Data.AscendantEmpireContext context,
        int gameId,
        CancellationToken cancellationToken);
}
