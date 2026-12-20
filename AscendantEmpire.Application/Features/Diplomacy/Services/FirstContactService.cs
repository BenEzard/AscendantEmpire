using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Technologies.Classes;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <inheritdoc cref="IFirstContactService" />
internal class FirstContactService(IExperienceAllocator experienceAllocator, ILogger<FirstContactService> logger) : IFirstContactService
{
    /// <inheritdoc />
    public async Task<ServiceResult<IReadOnlyCollection<int>>> IntroduceAsync(AscendantEmpireContext context, FirstContact contact, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(contact);

        List<PlayerRelationship> relationships = await context.PlayerRelationships
            .Where(relationship => relationship.GameId == contact.GameId)
            .Where(relationship => (relationship.PlayerId == contact.InitiatorPlayerId && contact.OtherPlayerIds.Contains(relationship.OtherPlayerId))
                || (relationship.OtherPlayerId == contact.InitiatorPlayerId && contact.OtherPlayerIds.Contains(relationship.PlayerId)))
            .ToListAsync(cancelToken);

        int[] introducedPlayerIds = [.. contact.OtherPlayerIds
            .Distinct()
            .Where(otherPlayerId => otherPlayerId != contact.InitiatorPlayerId)
            .Where(otherPlayerId => !relationships.Exists(relationship =>
                relationship.PlayerId == contact.InitiatorPlayerId && relationship.OtherPlayerId == otherPlayerId && relationship.FirstContactRound is not null))
            .Order()];

        if (introducedPlayerIds.Length == 0)
        {
            return ServiceResult<IReadOnlyCollection<int>>.Fail("You have already met everybody here.");
        }

        // Accrued before anything else is staged, so a refusal leaves the context clean.
        ServiceResultBase accrual = await AccrueExperienceAsync(context, contact, introducedPlayerIds, cancelToken);

        if (accrual.HasSucceeded == false)
        {
            logger.LogError("Player Id {PlayerId} could not make contact in Game Id {GameId}: the experience could not be accrued. Errors: {Errors}",
                contact.InitiatorPlayerId, contact.GameId, string.Join("; ", accrual.Errors));

            return ServiceResult<IReadOnlyCollection<int>>.Fail("Contact could not be made.");
        }

        foreach (int otherPlayerId in introducedPlayerIds)
        {
            StampRelationship(context, relationships, contact, contact.InitiatorPlayerId, otherPlayerId);
            StampRelationship(context, relationships, contact, otherPlayerId, contact.InitiatorPlayerId);

            context.PlayerNotifications.Add(new PlayerNotification
            {
                GameId = contact.GameId,
                PlayerId = otherPlayerId,
                RoundNumber = contact.RoundNumber,
                NotificationType = PlayerNotificationType.FirstContact,
                SubjectType = PlayerNotificationSubjectType.Player,
                SubjectId = contact.InitiatorPlayerId
            });
        }

        await RevealForcesAsync(context, contact, introducedPlayerIds, cancelToken);

        return ServiceResult<IReadOnlyCollection<int>>.Succeed(introducedPlayerIds);
    }

    private async Task<ServiceResultBase> AccrueExperienceAsync(AscendantEmpireContext context, FirstContact contact, int[] introducedPlayerIds, CancellationToken cancelToken)
    {
        // One call for every people met: the allocator looks for a saved row, so a second call would stage a duplicate.
        ServiceResultBase initiatorAccrual = await experienceAllocator.AccrueAsync(
            context,
            contact.GameId,
            contact.InitiatorPlayerId,
            new Dictionary<string, int> { [ExperienceTypeCodes.DIPLOMACY] = FirstContactRewards.InitiatorPoints * introducedPlayerIds.Length },
            cancelToken);

        if (initiatorAccrual.HasSucceeded == false)
        {
            return initiatorAccrual;
        }

        foreach (int otherPlayerId in introducedPlayerIds)
        {
            ServiceResultBase otherAccrual = await experienceAllocator.AccrueAsync(
                context,
                contact.GameId,
                otherPlayerId,
                new Dictionary<string, int> { [ExperienceTypeCodes.DIPLOMACY] = FirstContactRewards.OtherPoints },
                cancelToken);

            if (otherAccrual.HasSucceeded == false)
            {
                return otherAccrual;
            }
        }

        return ServiceResultBase.Succeed();
    }

    private static void StampRelationship(AscendantEmpireContext context, List<PlayerRelationship> relationships, FirstContact contact, int playerId, int otherPlayerId)
    {
        PlayerRelationship? relationship = relationships.Find(candidate => candidate.PlayerId == playerId && candidate.OtherPlayerId == otherPlayerId);

        if (relationship is null)
        {
            relationship = new PlayerRelationship { GameId = contact.GameId, PlayerId = playerId, OtherPlayerId = otherPlayerId };
            context.PlayerRelationships.Add(relationship);
        }

        relationship.FirstContactRound = contact.RoundNumber;
    }

    private static async Task RevealForcesAsync(AscendantEmpireContext context, FirstContact contact, int[] introducedPlayerIds, CancellationToken cancelToken)
    {
        List<PlayerSpottedForce> existing = await context.PlayerSpottedForces
            .AsNoTracking()
            .Where(row => row.GameId == contact.GameId && introducedPlayerIds.Contains(row.PlayerId))
            .ToListAsync(cancelToken);

        HashSet<(int PlayerId, ForceKey Force)> alreadySpotted = [.. existing.Select(row => (row.PlayerId, SpottedForceReader.KeyOf(row)))];

        foreach (int otherPlayerId in introducedPlayerIds)
        {
            foreach (ForceKey force in contact.RevealedForces.Distinct().Where(force => !alreadySpotted.Contains((otherPlayerId, force))))
            {
                context.PlayerSpottedForces.Add(new PlayerSpottedForce
                {
                    GameId = contact.GameId,
                    PlayerId = otherPlayerId,
                    UnitInstanceId = force.Kind == RecordType.Unit ? force.Id : null,
                    CommandId = force.Kind == RecordType.Command ? force.Id : null,
                    SpottedAtRound = contact.RoundNumber,
                    SpottedOnPlayerTurnId = contact.PlayerTurnId,
                    SpottedAtTurnSequence = 0
                });
            }
        }
    }
}
