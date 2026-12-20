using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.MakeContact;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to introduce the Player to the peoples near the given Forces.
/// </summary>
/// <param name="OnlyOnSharedTile">Whether to meet only those with a Force the Player has spotted on the same tile, rather than everybody in reach.</param>
public record MakeContactRequest(
    int GameId,
    int PlayerId,
    IReadOnlyCollection<int> UnitInstanceIds,
    bool OnlyOnSharedTile
) : IRequest<ServiceResult<MakeContactResult>>;

internal class MakeContactRequestValidator : Validator<MakeContactRequest>
{
    public MakeContactRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");
    }
}

/// <summary>
/// Introduces the Player to every unmet people in reach, and answers for the enemies on the tile when one of them is met there.
/// </summary>
/// <remarks>
/// <para>
/// Reach is worked out again here rather than trusted from the client, and a hidden Force is refused in the same words as an empty map, so the refusal gives nobody away.
/// </para>
/// <para>
/// Everything commits in one save. A request that loses a race to introduce the same peoples is refused like any other that finds nobody new, and pays nothing.
/// </para>
/// </remarks>
internal class MakeContactHandler(
    ILogger<MakeContactHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    IPlayerRelationshipReader relationshipReader,
    ISpottedForceReader spottedForceReader,
    IContactReachReader contactReachReader,
    IFirstContactService firstContactService,
    IEncounterAnswerWriter encounterAnswerWriter
) : IRequestHandler<MakeContactRequest, ServiceResult<MakeContactResult>>
{
    private const string _NOBODY_NEW = "There is nobody new to make contact with here.";

    public async Task<ServiceResult<MakeContactResult>> Handle(MakeContactRequest request, CancellationToken cancelToken)
    {
        var validator = new MakeContactRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(MakeContactRequest), string.Join("; ", errors));

            return ServiceResult<MakeContactResult>.Fail(errors.Prepend($"Validation failed for {nameof(MakeContactRequest)}."));
        }

        int[] unitInstanceIds = [.. (request.UnitInstanceIds ?? []).Distinct()];

        if (unitInstanceIds.Length == 0)
        {
            return ServiceResult<MakeContactResult>.Fail("Select at least one force to make contact with.");
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        List<UnitInstance> units = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == request.GameId && unitInstanceIds.Contains(unit.Id))
            .ToListAsync(cancelToken);

        ServiceResult<MakeContactResult>? ownershipRefusal = ValidateOwnership(request, unitInstanceIds, units);

        if (ownershipRefusal is not null)
        {
            return ownershipRefusal;
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "make contact", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResult<MakeContactResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        string? refusal = DescribeWhyTheyCannotMakeContact(units);

        if (refusal is not null)
        {
            logger.LogInformation("Player Id {PlayerId} could not make contact with Unit Instance Ids {UnitInstanceIds}: {Refusal}", request.PlayerId, string.Join(", ", unitInstanceIds), refusal);

            return ServiceResult<MakeContactResult>.Fail(refusal);
        }

        int campaignMapTileId = units[0].CampaignMapTileId;
        OwnCampaignTurn turn = turnResult.SuccessValue;

        IReadOnlySet<int> playersOnTile = await GetUnmetPlayersOnTileAsync(context, request, campaignMapTileId, cancelToken);
        IReadOnlyCollection<int> playersToMeet = request.OnlyOnSharedTile ? playersOnTile : await GetPlayersInReachAsync(context, request, campaignMapTileId, cancelToken);

        if (playersToMeet.Count == 0)
        {
            return ServiceResult<MakeContactResult>.Fail(_NOBODY_NEW);
        }

        ServiceResult<IReadOnlyCollection<int>> introduction = await firstContactService.IntroduceAsync(
            context,
            new FirstContact(
                GameId: request.GameId,
                InitiatorPlayerId: request.PlayerId,
                OtherPlayerIds: playersToMeet,
                RevealedForces: [.. units.Select(unit => ForceKey.Of(unit.Id, unit.CommandId)).Distinct()],
                RoundNumber: turn.RoundNumber,
                PlayerTurnId: turn.PlayerTurnId),
            cancelToken);

        if (introduction.HasSucceeded == false || introduction.SuccessValue is null)
        {
            return ServiceResult<MakeContactResult>.Fail(introduction.Errors);
        }

        // Meeting only a neighbour says nothing about an enemy already sharing the tile.
        if (introduction.SuccessValue.Any(playersOnTile.Contains))
        {
            await encounterAnswerWriter.AnswerAsync(context, request.GameId, request.PlayerId, campaignMapTileId, turn.RoundNumber, cancelToken);
        }

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Player Id {PlayerId} could not make contact in Game Id {GameId}, most likely because another request already had.", request.PlayerId, request.GameId);

            return ServiceResult<MakeContactResult>.Fail(_NOBODY_NEW);
        }

        logger.LogInformation("Player Id {PlayerId} made contact with Player Ids {OtherPlayerIds} from Campaign Map Tile Id {CampaignMapTileId} in Round {RoundNumber}.",
            request.PlayerId, string.Join(", ", introduction.SuccessValue), campaignMapTileId, turn.RoundNumber);

        return ServiceResult<MakeContactResult>.Succeed(new MakeContactResult { IntroducedPlayerIds = introduction.SuccessValue });
    }

    private async Task<IReadOnlyCollection<int>> GetPlayersInReachAsync(AscendantEmpireContext context, MakeContactRequest request, int campaignMapTileId, CancellationToken cancelToken)
    {
        IReadOnlyDictionary<int, IReadOnlySet<int>> reach = await contactReachReader.GetPlayersInReachAsync(context, request.GameId, request.PlayerId, [campaignMapTileId], cancelToken);

        return reach.TryGetValue(campaignMapTileId, out IReadOnlySet<int>? playerIds) ? playerIds : [];
    }

    private async Task<IReadOnlySet<int>> GetUnmetPlayersOnTileAsync(AscendantEmpireContext context, MakeContactRequest request, int campaignMapTileId, CancellationToken cancelToken)
    {
        var enemies = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == request.GameId && unit.CampaignMapTileId == campaignMapTileId && unit.PlayerId != request.PlayerId && unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => new { unit.Id, unit.CommandId, unit.PlayerId })
            .ToListAsync(cancelToken);

        if (enemies.Count == 0)
        {
            return new HashSet<int>();
        }

        IReadOnlySet<ForceKey> spotted = await spottedForceReader.GetSpottedAsync(context, request.GameId, request.PlayerId, cancelToken);
        IReadOnlySet<int> unmetPlayerIds = await relationshipReader.GetUnmetPlayerIdsAsync(context, request.GameId, request.PlayerId, cancelToken);

        return enemies
            .Where(enemy => unmetPlayerIds.Contains(enemy.PlayerId) && spotted.Contains(ForceKey.Of(enemy.Id, enemy.CommandId)))
            .Select(enemy => enemy.PlayerId)
            .ToHashSet();
    }

    private ServiceResult<MakeContactResult>? ValidateOwnership(MakeContactRequest request, IReadOnlyCollection<int> unitInstanceIds, IReadOnlyCollection<UnitInstance> units)
    {
        if (units.Count != unitInstanceIds.Count)
        {
            logger.LogWarning("Not all of Unit Instance Ids {UnitInstanceIds} were found in Game Id {GameId}.", string.Join(", ", unitInstanceIds), request.GameId);

            return ServiceResult<MakeContactResult>.NotFound("One or more of the selected forces is not in this game.");
        }

        if (units.Any(unit => unit.PlayerId != request.PlayerId))
        {
            logger.LogWarning("Player Id {PlayerId} tried to make contact with Unit Instance Ids {UnitInstanceIds}, which are not all theirs.", request.PlayerId, string.Join(", ", unitInstanceIds));

            return ServiceResult<MakeContactResult>.Forbidden("One or more of the selected forces does not belong to you.");
        }

        return null;
    }

    private static string? DescribeWhyTheyCannotMakeContact(IReadOnlyCollection<UnitInstance> units)
    {
        if (units.Select(unit => unit.CampaignMapTileId).Distinct().Count() > 1)
        {
            return "The selected forces must be on the same tile to make contact together.";
        }

        if (units.Any(unit => unit.HealthyCount + unit.InjuredCount <= 0))
        {
            return "A force with no troops left cannot make contact.";
        }

        if (units.Any(unit => unit.BattleMapTileId is not null))
        {
            return "A force that is in battle cannot make contact.";
        }

        return null;
    }
}
