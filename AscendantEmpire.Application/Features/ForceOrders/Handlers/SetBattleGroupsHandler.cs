using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to divide a Command, or a lone commissioned Unit, into groups for the Battle it is in.
/// </summary>
/// <param name="Groups">The groups. Together they hold everything of the Force still waiting to be deployed.</param>
public record SetBattleGroupsRequest(int GameId, int PlayerId, IReadOnlyCollection<BattleGroup> Groups) : IRequest<ServiceResultBase>;

internal class SetBattleGroupsRequestValidator : Validator<SetBattleGroupsRequest>
{
    public SetBattleGroupsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.Groups)
            .NotEmpty().WithMessage("The groups are required.");

        RuleForEach(x => x.Groups)
            .Must(group => group is { Pieces.Count: > 0 }).WithMessage("Every group must have at least one unit.")
            .Must(group => group is not { Pieces: not null } || group.Pieces.All(piece => piece is { Size: > 0 })).WithMessage("Every piece must be larger than zero.");
    }
}

/// <summary>
/// Divides what a Force has waiting to be deployed into groups that are deployed separately, or puts it back together.
/// </summary>
/// <remarks>
/// It is free, needs no Turn, and can be repeated until everything is deployed. Only the <see cref="BattleUnit"/> rows are replaced: the Command and its Units never change, so no order is
/// recorded. See "Dividing a Command or a unit" in <c>docs/design/battlefield-maps.md</c>.
/// </remarks>
internal class SetBattleGroupsHandler(ILogger<SetBattleGroupsHandler> logger, IDbContextFactory<AscendantEmpireContext> dbFactory, IMediator mediator)
    : IRequestHandler<SetBattleGroupsRequest, ServiceResultBase>
{
    private sealed record UnitToDivide(int Id, int PlayerId, int? CommandId, int? BattleId, string Name, Tag? OrganisationTag);

    private sealed record PlacedPiece(int? GroupNumber, UnitPiece Piece);

    public async Task<ServiceResultBase> Handle(SetBattleGroupsRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new SetBattleGroupsRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            string[] errors = [.. validationResult.Errors.Select(e => e.ErrorMessage)];
            logger.LogWarning("Validation failed for {RequestName}. Errors: {Errors}", nameof(SetBattleGroupsRequest), string.Join("; ", errors));

            return Fail(errors);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int[] unitIds = [.. request.Groups.SelectMany(group => group.Pieces).Select(piece => piece.UnitInstanceId).Distinct()];

        List<UnitToDivide> units = await context.UnitInstances
            .Where(unit => unit.GameId == request.GameId && unitIds.Contains(unit.Id))
            .OrderBy(unit => unit.Id)
            .Select(unit => new UnitToDivide(
                unit.Id,
                unit.PlayerId,
                unit.CommandId,
                unit.BattleId,
                unit.Name ?? unit.UnitTemplate.DisplayName,
                unit.UnitTemplate.Compiled!.OrganisationTag))
            .ToListAsync(cancelToken);

        if (units.Count != unitIds.Length)
        {
            string missingIds = string.Join(", ", unitIds.Except(units.Select(unit => unit.Id)));
            logger.LogWarning("Unit Instance Ids {UnitInstanceIds} were not found in Game Id {GameId}.", missingIds, request.GameId);

            return NotFound($"Unit Instance Ids {missingIds} are not in this game.");
        }

        if (units.Find(unit => unit.PlayerId != request.PlayerId) is UnitToDivide otherPlayersUnit)
        {
            logger.LogWarning("Player Id {PlayerId} tried to group Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, otherPlayersUnit.Id, otherPlayersUnit.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = [$"Unit Instance Id {otherPlayersUnit.Id} does not belong to you."] };
        }

        if (units.Select(unit => ForceKey.Of(unit.Id, unit.CommandId)).Distinct().Count() != 1)
        {
            return Refuse(unitIds, ["Only the units of one force can be divided into groups."]);
        }

        if (units[0].BattleId is not int battleId || units.Exists(unit => unit.BattleId != battleId))
        {
            return Refuse(unitIds, ["This force is not in a battle."]);
        }

        int firstUnitId = units[0].Id;
        int? commandId = units[0].CommandId;

        List<BattleUnit> battleUnits = await context.BattleUnits
            .Where(battleUnit => battleUnit.BattleId == battleId)
            .Where(battleUnit => commandId == null ? battleUnit.UnitInstanceId == firstUnitId : battleUnit.UnitInstance.CommandId == commandId)
            .OrderBy(battleUnit => battleUnit.Id)
            .ToListAsync(cancelToken);

        ILookup<int, BattleUnit> waitingByUnitId = battleUnits
            .Where(battleUnit => battleUnit.BattleMapTileId == null && battleUnit.HealthyCount + battleUnit.InjuredCount > 0)
            .ToLookup(battleUnit => battleUnit.UnitInstanceId);

        if (waitingByUnitId.Select(waiting => waiting.Key).ToHashSet().SetEquals(unitIds) == false)
        {
            return Refuse(unitIds, ["The groups must cover everything of the force that is still waiting to be deployed."]);
        }

        // A group already on the map keeps its number, so nothing still waiting can be put into it.
        HashSet<int?> takenNumbers = [.. battleUnits.Where(battleUnit => battleUnit.BattleMapTileId != null).Select(battleUnit => battleUnit.BattleGroupNumber)];

        ILookup<int, PlacedPiece> piecesByUnitId = PlacePieces(request.Groups, takenNumbers).ToLookup(placed => placed.Piece.UnitInstanceId);

        var tierSizesByTagId = new Dictionary<int, IReadOnlyCollection<int>>();
        List<string> refusals = [];

        foreach (UnitToDivide unit in units)
        {
            BattleUnit[] waiting = [.. waitingByUnitId[unit.Id]];
            PlacedPiece[] pieces = [.. piecesByUnitId[unit.Id]];
            List<PieceTroops> troops = UnitDivisionRules.ShareTroops([.. pieces.Select(placed => placed.Piece.Size)], waiting.Sum(row => row.HealthyCount), waiting.Sum(row => row.InjuredCount));
            List<string> errors = await ValidateAsync(request.PlayerId, unit, waiting.Sum(row => row.Size), pieces, troops, tierSizesByTagId, cancelToken);

            if (errors.Count > 0)
            {
                refusals.AddRange(errors);

                continue;
            }

            context.BattleUnits.RemoveRange(waiting);
            context.BattleUnits.AddRange(pieces.Zip(troops, (placed, share) => new BattleUnit
            {
                BattleId = battleId,
                UnitInstanceId = unit.Id,
                BattleGroupNumber = placed.GroupNumber,
                Size = placed.Piece.Size,
                HealthyCount = share.Healthy,
                InjuredCount = share.Injured,
                BattleMovementRemaining = waiting[0].BattleMovementRemaining
            }));
        }

        if (refusals.Count > 0)
        {
            return Refuse(unitIds, refusals);
        }

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request replaced the same rows first.
            return Refuse(unitIds, [UnitDivision.FORCE_CHANGED_ERROR]);
        }

        logger.LogInformation("Player Id {PlayerId} divided Unit Instance Ids {UnitInstanceIds} into {GroupCount} group(s) for Battle Id {BattleId}.",
            request.PlayerId, string.Join(", ", unitIds), request.Groups.Count, battleId);

        return SuccessNoContent();
    }

    /// <summary>Joins the pieces of a Unit that share a group, and gives each group a free number, the first being null when that is free.</summary>
    private static List<PlacedPiece> PlacePieces(IReadOnlyCollection<BattleGroup> groups, HashSet<int?> takenNumbers)
    {
        IEnumerable<int?> freeNumbers = Enumerable.Range(1, takenNumbers.Count + groups.Count)
            .Select(number => (int?)number)
            .Prepend(null)
            .Where(number => !takenNumbers.Contains(number));

        return
        [
            .. groups.Zip(freeNumbers).SelectMany(numbered => numbered.First.Pieces
                .GroupBy(piece => piece.UnitInstanceId)
                .Select(pieces => new PlacedPiece(numbered.Second, new UnitPiece(pieces.Key, pieces.Sum(piece => piece.Size), KeepsOriginal: false))))
        ];
    }

    /// <summary>Every reason what a Unit has waiting cannot be cut into these pieces, or nothing when it can.</summary>
    private async Task<List<string>> ValidateAsync(
        int playerId,
        UnitToDivide unit,
        int size,
        PlacedPiece[] pieces,
        List<PieceTroops> troops,
        Dictionary<int, IReadOnlyCollection<int>> tierSizesByTagId,
        CancellationToken cancelToken)
    {
        IReadOnlyCollection<int> tierSizes = [];

        if (pieces.Length > 1)
        {
            if (unit.OrganisationTag is { LeadershipModel: LeadershipModel.Unled })
            {
                return [$"{unit.Name} has no formations, so it can only move whole in a battle."];
            }

            if (unit.OrganisationTag is Tag tag && tierSizesByTagId.TryGetValue(tag.Id, out tierSizes!) == false)
            {
                tierSizes = await FormationSizes.ReadAsync(mediator, playerId, tag.Id, cancelToken);
                tierSizesByTagId[tag.Id] = tierSizes;
            }
        }

        // No piece is the original in a battle. The shared rules want one, so the first stands in for it.
        List<string> errors = UnitDivisionRules.ValidatePieces(unit.Name, size, unit.OrganisationTag, tierSizes, [.. pieces.Select((placed, index) => placed.Piece with { KeepsOriginal = index == 0 })]);

        if (errors.Count == 0 && troops.Exists(share => share.Healthy + share.Injured == 0))
        {
            errors.Add($"Too few of {unit.Name}'s troops are left to divide it that way.");
        }

        return errors;
    }

    private ServiceResultBase Refuse(int[] unitIds, IReadOnlyCollection<string> errors)
    {
        logger.LogWarning("Grouping Unit Instance Ids {UnitInstanceIds} was refused: {Reasons}", string.Join(", ", unitIds), string.Join("; ", errors));

        return Fail(errors);
    }
}
