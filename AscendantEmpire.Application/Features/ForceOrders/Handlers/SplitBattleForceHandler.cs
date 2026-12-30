using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.SplitBattleForce;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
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
            .Must(parts => parts?.All(part => part is { BattleUnitIds.Count: > 0 }) != false).WithMessage("Every part must have at least one unit.")
            .Must(parts => IsDistinct(parts?.SelectMany(part => part?.BattleUnitIds ?? []))).WithMessage("A unit can only be in one part.")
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
/// Splits a deployed Force between its Units, onto the tiles around it.
/// </summary>
/// <remarks>
/// Every Unit pays the same, whether it moves or stays, and the ground adds nothing. If any part cannot enter its tile, nothing changes. See "Dividing a Command or a unit" in
/// <c>docs/design/battlefield-maps.md</c>.
/// </remarks>
internal class SplitBattleForceHandler(
    ILogger<SplitBattleForceHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleMapTerrainReader terrainReader,
    IBattleWitnessReader witnessReader,
    IBattleMovementWriter movementWriter) : IRequestHandler<SplitBattleForceRequest, ServiceResultBase>
{
    private const string _CHANGED_MESSAGE = "This force has changed since you gave this order, so it was not split.";

    /// <summary>A part that leaves the tile, and the tile it goes to.</summary>
    private sealed record MovingPart(BattleUnit[] Members, int X, int Y);

    public async Task<ServiceResultBase> Handle(SplitBattleForceRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new SplitBattleForceRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            return Refuse(request, [.. validationResult.Errors.Select(e => e.ErrorMessage)]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int[] battleUnitIds = [.. request.Parts.SelectMany(part => part.BattleUnitIds).Order()];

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

        if (!members.Select(member => member.Id).SequenceEqual(battleUnitIds))
        {
            return Refuse(request, [_CHANGED_MESSAGE]);
        }

        Dictionary<int, BattleMovementProfile> profilesByTemplateId = await BattleGroupStepRules.ReadProfilesAsync(context, request.PlayerId, members, cancelToken);
        bool isOwnTurn = await BattleTurnQueueQuery.IsTakingTurnAsync(context, request.GameId, request.PlayerId, battle.Id, cancelToken);

        // Each part's own tile is judged below, so whether any tile is open does not matter here.
        ForceActionAvailability? availability = BattleSplitRules.Evaluate(BattleGroupStepRules.DescribeForSplit(members, profilesByTemplateId), isOwnTurn, hasOpenTile: true);

        if (availability is not { IsEnabled: true })
        {
            return Refuse(request, [.. availability?.DisabledReasons ?? ["This force has nothing to split."]]);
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
        List<MovingPart> movingParts = GetMovingParts(request, members, origin);
        (string[] refusals, Dictionary<int, ScaledAmount> costsByBattleUnitId) = await JudgePartsAsync(context, battle.Id, terrain, origin, movingParts, profilesByTemplateId, cancelToken);

        if (refusals.Length > 0)
        {
            return Refuse(request, refusals);
        }

        Queue<int> freeGroupNumbers = await GetFreeGroupNumbersAsync(context, members[0], movingParts.Count, cancelToken);

        foreach (MovingPart part in movingParts)
        {
            int tileId = TileAt(terrain, part).Id;
            IReadOnlyList<BattleStepWitness> witnesses = await witnessReader.GetWitnessesAsync(context, request.GameId, battle.Id, request.PlayerId, terrain, fromTileId: origin.Id, toTileId: tileId, cancelToken);
            ServiceResultBase stepResult = await movementWriter.StepAsync(context, part.Members, tileId, playerTurnId.Value, witnesses, cancelToken);

            if (stepResult.HasSucceeded == false)
            {
                return Refuse(request, [.. stepResult.Errors]);
            }

            int groupNumber = freeGroupNumbers.Dequeue();

            foreach (BattleUnit member in part.Members)
            {
                member.BattleGroupNumber = groupNumber;
            }
        }

        foreach (BattleUnit member in members)
        {
            // Only those that move were priced. The others pay for the split alone.
            member.BattleMovementRemaining -= costsByBattleUnitId.TryGetValue(member.Id, out ScaledAmount cost) ? cost.RawValue : BattleSplitRules.COST_RAW;
        }

        battle.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Refuse(request, ["The battle has changed since you gave this order, so the force was not split. Try again."]);
        }

        logger.LogInformation("Player Id {PlayerId} split Battle Unit Ids {BattleUnitIds} into {PartCount} parts in Battle Id {BattleId}.",
            request.PlayerId, string.Join(", ", battleUnitIds), request.Parts.Count, battle.Id);

        return SuccessNoContent();
    }

    private static List<MovingPart> GetMovingParts(SplitBattleForceRequest request, List<BattleUnit> members, BattleMapTerrainTile origin)
    {
        List<MovingPart> movingParts = [];

        foreach (BattleSplitPart part in request.Parts)
        {
            if (part.Direction is MoveDirection direction)
            {
                (int deltaX, int deltaY) = MapDirections.GetDelta(direction);
                movingParts.Add(new MovingPart([.. members.Where(member => part.BattleUnitIds.Contains(member.Id))], origin.X + deltaX, origin.Y + deltaY));
            }
        }

        return movingParts;
    }

    /// <summary>
    /// Every reason a part cannot go to its tile, and what each Unit that moves pays for the step and the split together.
    /// </summary>
    private async Task<(string[] Refusals, Dictionary<int, ScaledAmount> CostsByBattleUnitId)> JudgePartsAsync(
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
        Dictionary<int, ScaledAmount> costsByBattleUnitId = [];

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
            BattleGroupStepOutcome outcome = BattleGroupStepRules.Evaluate(part.Members, profilesByTemplateId, step, surcharge: ScaledAmount.FromRaw(BattleSplitRules.COST_RAW));

            foreach ((int battleUnitId, ScaledAmount cost) in outcome.CostsByBattleUnitId)
            {
                costsByBattleUnitId[battleUnitId] = cost;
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

        return ([.. refusals.Distinct()], costsByBattleUnitId);
    }

    /// <summary>
    /// The lowest numbers that no group of the Command has, including those still waiting to be deployed.
    /// </summary>
    private static async Task<Queue<int>> GetFreeGroupNumbersAsync(AscendantEmpireContext context, BattleUnit member, int count, CancellationToken cancelToken)
    {
        HashSet<int> takenNumbers = await context.BattleUnits
            .Where(unit => unit.BattleId == member.BattleId && unit.UnitInstance.CommandId == member.UnitInstance.CommandId && unit.BattleGroupNumber != null)
            .Select(unit => unit.BattleGroupNumber!.Value)
            .ToHashSetAsync(cancelToken);

        return new Queue<int>(Enumerable.Range(1, takenNumbers.Count + count).Where(number => !takenNumbers.Contains(number)));
    }

    private static BattleMapTerrainTile TileAt(BattleMapTerrain terrain, MovingPart part) => terrain.Tiles[(part.Y * terrain.Grid.Size) + part.X];

    private ServiceResultBase Refuse(SplitBattleForceRequest request, string[] errors)
    {
        logger.LogWarning("A split on the battle map by Player Id {PlayerId} in Game Id {GameId} was refused: {Reasons}", request.PlayerId, request.GameId, string.Join("; ", errors));

        return Fail(errors);
    }
}
