namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <summary>
/// The single owner of which officer rank levels a Player has unlocked, because of what they have discovered.
/// </summary>
/// <remarks>
/// <para>
/// <c>PlayerOfficerRank.IsUnlocked</c> is a one-way ratchet: a level is unlocked when it is the bottom level, or when a technology the Player has Discovered
/// carries a <c>TechnologyOfficerRankGrant</c> for that movement domain and level, and an unlock is never withdrawn. This reconciles toward that rather than firing
/// on the discovery itself, so a newly authored grant reaches every Player who already holds the technology. It is the same shape as
/// <see cref="IPlayerTechnologyExtractionEfficiencyService"/>, minus the removal half.
/// </para>
/// <para>
/// <b>It only ever updates rows.</b> The two services it copies own their whole table, so they add and remove rows freely. Rank rows are seeded per Player at game
/// setup, so a missing row is a seeding fault, and quietly inserting one here would hide it.
/// </para>
/// <para>
/// <c>InUse</c> is the Player's own tick, and is written only when a level's lock first opens, and only to extend the in-use run from level 1, so a level opened
/// above a gap stays unticked. It is never written otherwise, so a level the Player has unticked stays unticked.
/// </para>
/// </remarks>
internal interface IPlayerOfficerRankUnlockService
{
    /// <summary>
    /// Unlocks every rank level one Player's discovered technologies grant.
    /// </summary>
    /// <param name="context">The context to work in, so this can join a caller's unit of work. The caller saves.</param>
    /// <param name="gameId">The Game the Player belongs to.</param>
    /// <returns>How many rank rows were newly unlocked.</returns>
    Task<int> ReconcileAsync(Data.AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancellationToken);

    /// <summary>
    /// Reconciles every Player in one Game, reading the grant catalogue once rather than once per Player.
    /// </summary>
    /// <param name="context">The context to work in. The caller saves.</param>
    /// <returns>How many rank rows were newly unlocked.</returns>
    Task<int> ReconcileGameAsync(Data.AscendantEmpireContext context, int gameId, CancellationToken cancellationToken);
}
