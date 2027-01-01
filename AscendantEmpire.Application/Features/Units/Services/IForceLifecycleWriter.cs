using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

namespace AscendantEmpire.Application.Features.Units.Services;

/// <summary>
/// The single writer for where a Force stands and whether it exists, recording each change in <see cref="MovementHistory"/> together with the change itself.
/// </summary>
/// <remarks>
/// <para>
/// Every path that creates, moves or destroys a Force goes through here, so that "a Force moved" has exactly one place it can be observed. Appending history at each call site instead would
/// eventually miss one, and a missed path fails <b>silently</b>: no error, just intelligence that never arrives, which is close to undebuggable from a bug report. See
/// <c>docs/design/intelligence-and-sightings.md</c>.
/// </para>
/// <para>
/// The rule every method keeps is <b>no record, no change</b>. If the Turn's sequence number cannot be allocated, nothing is staged or written and the caller gets a failure, so a Force is never
/// moved, created or destroyed without its row.
/// </para>
/// <para>
/// Works through the caller's context, so it joins whatever transaction they already have open. Sequence numbers come from <c>IPlayerTurnService</c> on that same context; a save that fails after
/// allocation leaves a gap in the Turn's sequence, which <c>PlayerTurn</c> documents as legal.
/// </para>
/// </remarks>
public interface IForceLifecycleWriter
{
    /// <summary>
    /// Stages the move of Units onto another tile together, and a <c>Moved</c> row for each, on the caller's context.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Does not save.</b> The caller's own <c>SaveChangesAsync</c> commits the new tiles and the rows in one statement batch, alongside anything else they changed about the Units - movement
    /// points, typically. On failure nothing has been staged, and the caller should refuse the move rather than save.
    /// </para>
    /// <para>
    /// Every Unit in one call shares a single sequence number: a Command moves as one Force. The Command's own tile is the caller's to change, in the same save.
    /// </para>
    /// <para>
    /// Each Unit must be one the context is already tracking as an existing row, because the tile is set through the change tracker. A move onto the tile a Unit already stands on is refused:
    /// it is not a position change, and a row whose from and to tiles matched would give the fold a step with no direction.
    /// </para>
    /// </remarks>
    /// <param name="playerTurnId">The open Turn the move happens during, which its rows are stamped with.</param>
    /// <returns>The sequence the move's rows were stamped with.</returns>
    Task<ServiceResultBase.ServiceResult<int>> MoveAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<UnitInstance> units,
        int destinationTileId,
        int playerTurnId,
        CancellationToken cancelToken = default);

    /// <summary>
    /// Adds new Forces to the context and saves them, together with the <c>Created</c> rows that record them when there is a Turn to stamp them with.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Saves, unlike the other two methods.</b> A new Force has no id until it is inserted, and its row has to carry that id - the row's <c>UnitInstanceId</c> is deliberately not a foreign key,
    /// so EF cannot fill it in by fixing up a relationship. The Forces are therefore saved first and their rows second, inside a transaction this method opens when the caller has none, so both
    /// commit or neither does. Anything else the caller has pending on the context is flushed with the first save.
    /// </para>
    /// <para>
    /// A <see langword="null"/> <paramref name="playerTurnId"/> places the Forces with no rows at all, and so needs no transaction. That is right for anything placed outside a Turn - game setup's
    /// starting armies, or a developer spawn into a Game not yet started - because nobody could have watched them appear.
    /// </para>
    /// <para>
    /// Every Force in one call shares a single sequence number: they came into existence at the same moment. On failure the context's tracked state no longer matches the database, and it should
    /// be discarded.
    /// </para>
    /// </remarks>
    /// <param name="forces">New, unsaved Forces. A Force that already has an id is refused, since it cannot be created twice, and so is a Unit with no Command. A new Command is saved with its Units.</param>
    /// <param name="playerTurnId">The open Turn to record the creation against, or <see langword="null"/> for a placement outside any Turn.</param>
    Task<ServiceResultBase> CreateAsync(AscendantEmpireContext context, IReadOnlyCollection<UnitInstance> forces, int? playerTurnId, CancellationToken cancelToken = default);

    /// <summary>
    /// Stages a Force's deletion, and the <c>Destroyed</c> row that records it, on the caller's context.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Does not save,</b> for the same reason as <see cref="MoveAsync"/>. The Force is hard-deleted; its history rows survive with their <c>UnitInstanceId</c> intact, because that column is not
    /// a foreign key, so the end-of-turn fold can still follow the path of a Force that died before it ran.
    /// </para>
    /// <para>
    /// The Force's orders go with it, because <c>ForceOrders</c> does hold a foreign key to the Force and the database would refuse the delete. So does its Command, orders included, when no
    /// other Unit is left in it. A Command that carries on keeps its own orders, and loses only the rows naming this Force.
    /// </para>
    /// <para>
    /// <b>Whatever the Force was carrying goes with it.</b> Its cargo bank and every balance in it are staged for deletion here, because there is no store on
    /// a campaign tile to leave a load in - and because the bank's foreign key to the Unit would refuse the delete otherwise. A Force carrying nothing has no
    /// bank, which is the ordinary case.
    /// </para>
    /// </remarks>
    /// <param name="playerTurnId">The open Turn the destruction happens during, which its row is stamped with.</param>
    Task<ServiceResultBase> DestroyAsync(AscendantEmpireContext context, UnitInstance force, int playerTurnId, CancellationToken cancelToken = default);

    /// <summary>
    /// Stages the deletion of a builder whose Structure is finished or abandoned, and the <c>Absorbed</c> row that records it, on the caller's context.
    /// </summary>
    /// <remarks>
    /// Identical to <see cref="DestroyAsync"/> but for the row it writes, which is what keeps the builder's disappearance from being reported to watchers as a destruction.
    /// The cargo bank goes too, so a caller passing the load on has to read it first.
    /// </remarks>
    /// <param name="playerTurnId">The open Turn the Structure was finished or abandoned during, which the row is stamped with.</param>
    Task<ServiceResultBase> AbsorbAsync(AscendantEmpireContext context, UnitInstance force, int playerTurnId, CancellationToken cancelToken = default);
}
