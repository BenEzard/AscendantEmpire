using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Units.Classes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;

/// <summary>
/// Recovers some of the injured in every Force that did not go short of food this Round, by whose land it stands on (<see cref="NaturalHealing"/>).
/// </summary>
/// <remarks>
/// <para>
/// A Force in a Battle does not heal: it does not feed either, and its pieces' counts must keep adding up to its own.
/// </para>
/// <para>
/// A Settlement's sick recover in <see cref="FeedSettlements"/> instead, since whether they were fed is only known there.
/// </para>
/// </remarks>
internal class HealTroops(ILogger<HealTroops> logger) : IEndCampaignRoundProcess
{
    public string ItemName => "Heal Troops";

    public int ExecutionOrder => (int)EndCampaignRoundProcessOrder.HealTroops;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // TODO: Medical supplies and medics should heal more than this. ForceOrderType.Heal is not read yet either.

        AscendantEmpireContext db = context.SharedDbContext;

        var injuredForces = await db.UnitInstances
            .Where(force => force.GameId == context.GameId)
            .Where(force => force.InjuredCount > 0)
            .Where(force => force.BattleId == null)
            .Where(force => force.StarvedOnRound == null || force.StarvedOnRound != context.CurrentRoundNumber)
            .Select(force => new { Force = force, TileOwnerPlayerId = force.CampaignMap.OwnedByPlayerId })
            .ToListAsync();

        if (injuredForces.Count == 0)
        {
            return string.Empty;
        }

        var settlementSites = await db.Settlements
            .WhereComplete()
            .Where(settlement => settlement.GameId == context.GameId)
            .Where(settlement => settlement.StructureInstance.RemovedOnTurnId == null)
            .Select(settlement => new { settlement.StructureInstance.CampaignMapTileId, settlement.StructureInstance.OwnedByPlayerId })
            .ToListAsync();

        HashSet<(int TileId, int PlayerId)> settlementHolders = [.. settlementSites.Select(site => (site.CampaignMapTileId, site.OwnedByPlayerId))];

        int totalHealed = 0;

        foreach (var injured in injuredForces)
        {
            bool isInOwnSettlement = settlementHolders.Contains((injured.Force.CampaignMapTileId, injured.Force.PlayerId));
            decimal rate = NaturalHealing.GetForceHealingRate(injured.Force.PlayerId, injured.TileOwnerPlayerId, isInOwnSettlement);
            int healed = NaturalHealing.CalculateHealed(injured.Force.InjuredCount, rate);

            injured.Force.InjuredCount -= healed;
            injured.Force.HealthyCount += healed;

            totalHealed += healed;
        }

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Healed {Healed} troop(s) across {ForceCount} injured Force(s) in Game Id {GameId} at the end of Round {RoundNumber}.",
            totalHealed,
            injuredForces.Count,
            context.GameId,
            context.CurrentRoundNumber);

        return string.Empty;
    }
}
