using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.SplitBattleForce;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to split a deployed Force, leaving one part where it is and sending the others onto tiles around it.
/// </summary>
/// <param name="Parts">Together they hold the whole Force. The one with no direction stays.</param>
public record SplitBattleForceRequest(int GameId, int PlayerId, IReadOnlyCollection<BattleSplitPart> Parts) : IRequest<ServiceResultBase>;

internal class SplitBattleForceRequestValidator : Validator<SplitBattleForceRequest>
{
    public SplitBattleForceRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.Parts)
            .Must(parts => parts is { Count: >= 2 }).WithMessage("A split needs at least two parts.")
            .Must(parts => parts?.All(part => part is { Pieces.Count: > 0 }) != false).WithMessage("Every part must have at least one unit.")
            .Must(parts => parts?.SelectMany(part => part?.Pieces ?? []).All(piece => piece is { Size: > 0 }) != false).WithMessage("Every piece must be larger than zero.")
            .Must(parts => parts?.Count(part => part is { Direction: null }) is null or 1).WithMessage("Exactly one part must stay where it is.")
            .Must(parts => parts?.All(part => part?.Direction is not MoveDirection direction || Enum.IsDefined(direction)) != false).WithMessage("Direction must be one of the eight compass directions.")
            .Must(parts => IsDistinct(parts?.Select(part => part?.Direction).OfType<MoveDirection>())).WithMessage("Each part needs a tile of its own.");
    }

    private static bool IsDistinct<T>(IEnumerable<T>? values)
    {
        T[] all = [.. values ?? []];

        return all.Distinct().Count() == all.Length;
    }
}

/// <summary>
/// Splits a deployed Force between its Units and their formations, onto the tiles around it.
/// </summary>
/// <remarks>
/// Every piece pays the same for the split, whether it moves or stays. If any part cannot enter its tile, nothing changes. See "Dividing a Command or a unit" in
/// <c>docs/design/battle-map/combat.md</c>.
/// </remarks>
internal class SplitBattleForceHandler(
    ILogger<SplitBattleForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleMapTerrainReader terrainReader,
    IBattleWitnessReader witnessReader,
    IBattleMovementWriter movementWriter,
    IMediator mediator) : IRequestHandler<SplitBattleForceRequest, ServiceResultBase>
{
    private const string _CHANGED_MESSAGE = "This force has changed since you gave this order, so it was not split.";

    /// <summary>What one part takes of a <see cref="BattleUnit"/>, which may be all of it.</summary>
    /// <param name="Direction">Which part it is in, since no two go the same way. Null is the part that stays.</param>
    private sealed record CutPiece(BattleUnit Source, MoveDirection? Direction, int Size, PieceTroops Troops);

    /// <summary>A part that leaves the tile, and the tile it goes to.</summary>
    /// <param name="Sources">What its pieces are cut from.</param>
    private sealed record MovingPart(MoveDirection Direction, BattleUnit[] Sources, int X, int Y);

    public async Task<ServiceResultBase> Handle(SplitBattleForceRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new SplitBattleForceRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            return Refuse(request, [.. validationResult.Errors.Select(e => e.ErrorMessage)]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // A long, because the sizes are the caller's and could overflow when added up.
        Dictionary<int, long> requestedSizes = request.Parts.SelectMany(part => part.Pieces).GroupBy(piece => piece.BattleUnitId).ToDictionary(cut => cut.Key, cut => cut.Sum(piece => (long)piece.Size));
        int[] battleUnitIds = [.. requestedSizes.Keys.Order()];

        List<BattleUnit> pieces = await context.BattleUnits
            .Include(piece => piece.UnitInstance)
            .Where(piece => piece.UnitInstance.GameId == request.GameId && battleUnitIds.Contains(piece.Id))
            .OrderBy(piece => piece.Id)
            .ToListAsync(cancelToken);

        if (pieces.Count != battleUnitIds.Length)
        {
            logger.LogWarning("Battle Unit Ids {BattleUnitIds} were not found in Game Id {GameId}.", string.Join(", ", battleUnitIds.Except(pieces.Select(piece => piece.Id))), request.GameId);

            return NotFound(_CHANGED_MESSAGE);
        }

        if (pieces.Find(piece => piece.UnitInstance.PlayerId != request.PlayerId) is BattleUnit otherPlayersPiece)
        {
            logger.LogWarning("Player Id {PlayerId} tried to split Battle Unit Id {BattleUnitId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, otherPlayersPiece.Id, otherPlayersPiece.UnitInstance.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = ["This force does not belong to you."] };
        }

        if (pieces.Exists(piece => piece.BattleMapTileId is null))
        {
            return Refuse(request, ["This force has not been deployed yet."]);
        }

        // Read before the tiles are checked, so that anything moved after this point changes its RowVersion and fails the save below.
        int battleId = pieces[0].BattleId;
        Battle battle = await context.Battles.SingleAsync(battle => battle.Id == battleId, cancelToken);
        List<BattleUnit> members = await BattleGroupQuery.GetGroupAsync(context, pieces[0], cancelToken);

        // A Unit that has already been cut is smaller, so the same order sent again is refused here.
        if (!members.Select(member => member.Id).SequenceEqual(battleUnitIds) || members.Exists(member => requestedSizes[member.Id] != member.Size))
        {
            return Refuse(request, [_CHANGED_MESSAGE]);
        }

        Dictionary<int, int> templateIdsByBattleUnitId = members.ToDictionary(member => member.Id, member => member.UnitInstance.UnitTemplateId);

        if (!request.Parts.All(part => BattleTileRules.CanShareTile(part.Pieces.Select(piece => templateIdsByBattleUnitId[piece.BattleUnitId]))))
        {
            return Refuse(request, [BattleTileRules.ONE_UNIT_TYPE_MESSAGE]);
        }

        Dictionary<int, BattleMovementProfile> profilesByTemplateId = await BattleGroupStepRules.ReadProfilesAsync(context, request.PlayerId, members, cancelToken);
        Dictionary<int, IReadOnlyCollection<int>> tierSizesByTagId = await FormationSizes.ReadCommissionedAsync(mediator, request.PlayerId, profilesByTemplateId.Values.Select(profile => profile.OrganisationTag), cancelToken);
        BattleSplitMember[] splitMembers = BattleGroupStepRules.DescribeForSplit(members, profilesByTemplateId, tierSizesByTagId);
        bool isOwnTurn = await BattleTurnQueueQuery.IsTakingTurnAsync(context, request.GameId, request.PlayerId, battle.Id, cancelToken);

        // Each part's own tile is judged below, so whether any tile is open does not matter here.
        ForceActionAvailability? availability = BattleSplitRules.Evaluate(splitMembers, isOwnTurn, hasOpenTile: true);

        if (availability is not { IsEnabled: true })
        {
            return Refuse(request, [.. availability?.DisabledReasons ?? ["This force has nothing to split."]]);
        }

        List<CutPiece> cutPieces = [];
        List<string> cutRefusals = [];

        foreach ((BattleUnit member, BattleSplitMember description) in members.Zip(splitMembers))
        {
            CutPiece[] memberPieces = Cut(member, request.Parts);
            Tag? organisationTag = profilesByTemplateId.GetValueOrDefault(member.UnitInstance.UnitTemplateId)?.OrganisationTag;
            IReadOnlyCollection<int> tierSizes = organisationTag is null ? [] : tierSizesByTagId.GetValueOrDefault(organisationTag.Id, []);

            cutPieces.AddRange(memberPieces);
            cutRefusals.AddRange(UnitDivisionRules.ValidateBattlePieces(
                description.Name,
                member.Size,
                organisationTag,
                tierSizes,
                [.. memberPieces.Select(piece => new UnitPiece(member.UnitInstanceId, piece.Size, KeepsOriginal: false))],
                [.. memberPieces.Select(piece => piece.Troops)]));
        }

        if (cutRefusals.Count > 0)
        {
            return Refuse(request, [.. cutRefusals]);
        }

        int? playerTurnId = await BattleTurnQueueQuery.GetOpenTurnIdAsync(context, request.GameId, request.PlayerId, battle.Id, cancelToken);

        if (playerTurnId is null)
        {
            logger.LogError("Player Id {PlayerId} is taking their turn in Battle Id {BattleId}, but has no open Player Turn to record a split against.", request.PlayerId, battle.Id);

            return Refuse(request, ["Your battle turn is not open, so the force was not split."]);
        }

        ServiceResult<BattleMapTerrain> terrainResult = await terrainReader.GetForBattleAsync(context, battle, cancelToken);

        if (terrainResult.HasSucceeded == false)
        {
            return Refuse(request, ["The ground could not be read, so the force was not split."]);
        }

        BattleMapTerrain terrain = terrainResult.SuccessValue!;
        BattleMapTerrainTile origin = terrain.Tiles.Single(tile => tile.Id == pieces[0].BattleMapTileId);
        List<MovingPart> movingParts = GetMovingParts(cutPieces, origin);
        (string[] refusals, Dictionary<(MoveDirection Direction, int SourceId), ScaledAmount> stepCosts) = await JudgePartsAsync(context, battle.Id, terrain, origin, movingParts, profilesByTemplateId, cancelToken);

        if (refusals.Length > 0)
        {
            return Refuse(request, refusals);
        }

        int[] groupNumbers = await GetFreeGroupNumbersAsync(context, members[0], movingParts.Count, cancelToken);
        Dictionary<MoveDirection, int> groupNumbersByDirection = movingParts.Zip(groupNumbers).ToDictionary(numbered => numbered.First.Direction, numbered => numbered.Second);
        ILookup<MoveDirection?, BattleUnit> rowsByDirection = DivideRows(context, cutPieces, stepCosts, groupNumbersByDirection);

        battle.UpdatedAt = DateTimeOffset.UtcNow;

        // Leaving without committing undoes everything.
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken);

        try
        {
            // The new rows need their ids before their steps can be recorded.
            await context.SaveChangesAsync(cancelToken);

            foreach (MovingPart part in movingParts)
            {
                int tileId = TileAt(terrain, part).Id;
                IReadOnlyList<BattleStepWitness> witnesses = await witnessReader.GetWitnessesAsync(context, request.GameId, battle.Id, request.PlayerId, terrain, fromTileId: origin.Id, toTileId: tileId, cancelToken);
                ServiceResultBase stepResult = await movementWriter.StepAsync(context, [.. rowsByDirection[part.Direction]], tileId, playerTurnId.Value, witnesses, cancelToken);

                if (stepResult.HasSucceeded == false)
                {
                    return Refuse(request, [.. stepResult.Errors]);
                }
            }

            await context.SaveChangesAsync(cancelToken);
            await transaction.CommitAsync(cancelToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Refuse(request, ["The battle has changed since you gave this order, so the force was not split. Try again."]);
        }

        logger.LogInformation("Player Id {PlayerId} split Battle Unit Ids {BattleUnitIds} into {PartCount} parts in Battle Id {BattleId}.",
            request.PlayerId, string.Join(", ", battleUnitIds), request.Parts.Count, battle.Id);

        return SuccessNoContent();
    }

    /// <summary>
    /// What each part takes of a <see cref="BattleUnit"/>, joined into one piece for each part, with any that stays first.
    /// </summary>
    private static CutPiece[] Cut(BattleUnit member, IReadOnlyCollection<BattleSplitPart> parts)
    {
        (MoveDirection? Direction, int Size)[] shares =
        [
            .. parts
                .OrderBy(part => part.Direction is not null)
                .Select(part => (part.Direction, Size: part.Pieces.Where(piece => piece.BattleUnitId == member.Id).Sum(piece => piece.Size)))
                .Where(share => share.Size > 0)
        ];

        List<PieceTroops> troops = UnitDivisionRules.ShareTroops([.. shares.Select(share => share.Size)], member.HealthyCount, member.InjuredCount);

        return [.. shares.Zip(troops, (share, pieceTroops) => new CutPiece(member, share.Direction, share.Size, pieceTroops))];
    }

    private static List<MovingPart> GetMovingParts(List<CutPiece> cutPieces, BattleMapTerrainTile origin)
    {
        List<MovingPart> movingParts = [];

        foreach (IGrouping<MoveDirection?, CutPiece> part in cutPieces.GroupBy(piece => piece.Direction))
        {
            if (part.Key is MoveDirection direction)
            {
                (int deltaX, int deltaY) = MapDirections.GetDelta(direction);
                movingParts.Add(new MovingPart(direction, [.. part.Select(piece => piece.Source)], origin.X + deltaX, origin.Y + deltaY));
            }
        }

        return movingParts;
    }

    /// <summary>
    /// Makes each piece a row of its own, still on the tile it was cut on, that has paid and is in its new group.
    /// </summary>
    /// <remarks>
    /// The first piece keeps the existing row, which is the one that stays whenever there is one.
    /// </remarks>
    private static ILookup<MoveDirection?, BattleUnit> DivideRows(
        AscendantEmpireContext context,
        List<CutPiece> cutPieces,
        Dictionary<(MoveDirection Direction, int SourceId), ScaledAmount> stepCosts,
        Dictionary<MoveDirection, int> groupNumbersByDirection)
    {
        List<(MoveDirection? Direction, BattleUnit Row)> rows = [];

        foreach (IGrouping<BattleUnit, CutPiece> cut in cutPieces.GroupBy(piece => piece.Source))
        {
            BattleUnit source = cut.Key;
            long movementRemaining = source.BattleMovementRemaining;
            BattleUnit? row = source;

            foreach (CutPiece piece in cut)
            {
                row ??= context.BattleUnits.Add(new BattleUnit
                {
                    BattleId = source.BattleId,
                    UnitInstance = source.UnitInstance,
                    BattleMapTileId = source.BattleMapTileId,
                    MovementMode = source.MovementMode
                }).Entity;
                row.Size = piece.Size;
                row.HealthyCount = piece.Troops.Healthy;
                row.InjuredCount = piece.Troops.Injured;
                row.BattleMovementRemaining = movementRemaining - BattleSplitRules.COST_RAW;

                if (piece.Direction is MoveDirection direction)
                {
                    // The step's price already includes the split.
                    row.BattleMovementRemaining = movementRemaining - stepCosts[(direction, source.Id)].RawValue;
                    row.BattleGroupNumber = groupNumbersByDirection[direction];
                }

                rows.Add((piece.Direction, row));
                row = null;
            }
        }

        return rows.ToLookup(placed => placed.Direction, placed => placed.Row);
    }

    /// <summary>
    /// Every reason a part cannot go to its tile, and what each piece that moves pays for the step and the split together, by where it goes and what it was cut from.
    /// </summary>
    private async Task<(string[] Refusals, Dictionary<(MoveDirection Direction, int SourceId), ScaledAmount> StepCosts)> JudgePartsAsync(
        AscendantEmpireContext context,
        int battleId,
        BattleMapTerrain terrain,
        BattleMapTerrainTile origin,
        List<MovingPart> movingParts,
        Dictionary<int, BattleMovementProfile> profilesByTemplateId,
        CancellationToken cancelToken)
    {
        HashSet<int> occupiedTileIds = await context.BattleUnits
            .Where(unit => unit.BattleId == battleId && unit.BattleMapTileId != null && unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => unit.BattleMapTileId!.Value)
            .ToHashSetAsync(cancelToken);

        List<string> refusals = [];
        Dictionary<(MoveDirection Direction, int SourceId), ScaledAmount> stepCosts = [];

        foreach (MovingPart part in movingParts)
        {
            if (!BattleGroupStepRules.IsInsideBorder(terrain.Grid.Size, part.X, part.Y))
            {
                refusals.Add(BattleGroupStepRules.OUTSIDE_BATTLEFIELD_MESSAGE);

                continue;
            }

            if (occupiedTileIds.Contains(TileAt(terrain, part).Id))
            {
                refusals.Add(BattleGroupStepRules.OCCUPIED_MESSAGE);

                continue;
            }

            BattleStep step = BattleGroupStepRules.GetStep(terrain, fromX: origin.X, fromY: origin.Y, toX: part.X, toY: part.Y);
            BattleGroupStepOutcome outcome = BattleGroupStepRules.Evaluate(part.Sources, profilesByTemplateId, step, surcharge: ScaledAmount.FromRaw(BattleSplitRules.COST_RAW));

            foreach ((int battleUnitId, ScaledAmount cost) in outcome.CostsByBattleUnitId)
            {
                stepCosts[(part.Direction, battleUnitId)] = cost;
            }

            foreach (BattleGroupStepRefusal refusal in outcome.Refusals)
            {
                if (refusal.IsRuleFault)
                {
                    logger.LogError("The battle movement rules could not judge a split of Battle Unit Id {BattleUnitId}: {Reason}", refusal.BattleUnitId, refusal.Message);
                }

                refusals.Add(refusal.Message);
            }
        }

        return ([.. refusals.Distinct()], stepCosts);
    }

    /// <summary>
    /// The lowest numbers that no group of the Command has, including those still waiting to be deployed.
    /// </summary>
    private static async Task<int[]> GetFreeGroupNumbersAsync(AscendantEmpireContext context, BattleUnit member, int count, CancellationToken cancelToken)
    {
        HashSet<int> takenNumbers = await context.BattleUnits
            .Where(unit => unit.BattleId == member.BattleId && unit.BattleGroupNumber != null)
            .Where(unit => unit.UnitInstance.CommandId == member.UnitInstance.CommandId)
            .Select(unit => unit.BattleGroupNumber!.Value)
            .ToHashSetAsync(cancelToken);

        return [.. Enumerable.Range(1, takenNumbers.Count + count).Where(number => !takenNumbers.Contains(number)).Take(count)];
    }

    private static BattleMapTerrainTile TileAt(BattleMapTerrain terrain, MovingPart part) => terrain.Tiles[(part.Y * terrain.Grid.Size) + part.X];

    private ServiceResultBase Refuse(SplitBattleForceRequest request, string[] errors)
    {
        logger.LogWarning("A split on the battle map by Player Id {PlayerId} in Game Id {GameId} was refused: {Reasons}", request.PlayerId, request.GameId, string.Join("; ", errors));

        return Fail(errors);
    }
}
