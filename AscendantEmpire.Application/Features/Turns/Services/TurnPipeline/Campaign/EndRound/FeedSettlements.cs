using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;

/// <summary>
/// Feeds every Settlement's people at the end of the Round, out of its own bank and then its network, and starves them only for what neither could cover.
/// </summary>
/// <remarks>
/// <para>
/// <b>Everyone eats</b>, healthy and sick, of every status. What one person eats is the standard human body's food requirement: its Food <c>SupplySet</c> at
/// its per-person quantity, read from the catalogue so a Settlement and a Force of the same people eat the same thing.
/// </para>
/// <para>
/// The draw is <see cref="ICarriedFoodConsumptionService.ConsumeFromSettlementsAsync"/>, which levels the set's Assets in rations and records what is eaten as
/// the Player's usage for the Round. A meal it cannot cover makes people sick and then kills them on the underfed Force's footing
/// (<see cref="StarvationCasualtyCalculator"/>), spread across the Settlement's groups by headcount. A group left with nobody is deleted.
/// </para>
/// <para>
/// See "The meal" in <c>docs/superpowers/specs/2026-12-21-settlement-population-loop-design.md</c>.
/// </para>
/// </remarks>
internal class FeedSettlements(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISupplySetMembershipReader supplySetMembershipReader,
    ICarriedFoodConsumptionService foodConsumptionService,
    ILogger<FeedSettlements> logger) : IEndCampaignRoundProcess
{
    public string ItemName => "Feed Settlements";

    public int ExecutionOrder => (int)EndCampaignRoundProcessOrder.FeedSettlements;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // TODO: Rerun risk. The pipeline is not transactional, so a retried end of Round feeds every Settlement a second time, as the harvest and Gathering
        //       would. Guard all three once the pipeline's retry story is settled.

        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync();

        var diet = await db.UnitComponentSupplyRequirements
            .Where(requirement => requirement.UnitComponent.Code == UnitComponentSeedData.HUMAN_BODY_CODE)
            .Where(requirement => requirement.SupplySet.SupplyType == SupplyType.Food)
            .Select(requirement => new { requirement.SupplySetId, requirement.Quantity })
            .SingleOrDefaultAsync();

        if (diet is null)
        {
            logger.LogError(
                "The '{BodyCode}' body has no Food requirement, so no Settlement in Game Id {GameId} ate at the end of Round {RoundNumber}.",
                UnitComponentSeedData.HUMAN_BODY_CODE,
                context.GameId,
                context.CurrentRoundNumber);

            return string.Empty;
        }

        List<SettlementMeal> meals = await ReadMealsAsync(db, context.GameId, diet.Quantity);

        if (meals.Count == 0)
        {
            return string.Empty;
        }

        IReadOnlyDictionary<int, IReadOnlyDictionary<int, long>> amountsPerUnitBySetId = await supplySetMembershipReader.GetAmountsPerUnitAsync(db, [diet.SupplySetId]);

        var hungry = new List<(SettlementMeal Meal, ScaledAmount Shortfall)>();

        // The holder pays, which is the bank's Player: a conquest moves the bank, and with it the people and the food.
        foreach (IGrouping<int, SettlementMeal> playerMeals in meals.GroupBy(meal => meal.PlayerId).OrderBy(group => group.Key))
        {
            TerritoryFoodDraw[] draws = [.. playerMeals.Select(meal => new TerritoryFoodDraw(meal.SettlementId, diet.SupplySetId, meal.Need, meal.SettlementId))];

            IReadOnlyDictionary<int, ScaledAmount> fedBySettlementId = await foodConsumptionService.ConsumeFromSettlementsAsync(
                db,
                playerMeals.Key,
                context.CurrentRoundNumber,
                draws,
                amountsPerUnitBySetId);

            foreach (SettlementMeal meal in playerMeals)
            {
                ScaledAmount shortfall = meal.Need - fedBySettlementId.GetValueOrDefault(meal.SettlementId, ScaledAmount.Zero);

                if (shortfall > ScaledAmount.Zero)
                {
                    hungry.Add((meal, shortfall));
                }
            }
        }

        if (hungry.Count > 0)
        {
            await StarveAsync(db, context.GameId, context.CurrentRoundNumber, hungry);
        }

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Fed {SettlementCount} Settlement(s) in Game Id {GameId} at the end of Round {RoundNumber}; {HungryCount} went short.",
            meals.Count,
            context.GameId,
            context.CurrentRoundNumber,
            hungry.Count);

        return string.Empty;
    }

    /// <summary>
    /// Every finished, standing Settlement in the Game with anybody in it, its groups, and what they need to eat this Round.
    /// </summary>
    /// <remarks>Tracked, because a group that starves is written back.</remarks>
    private static async Task<List<SettlementMeal>> ReadMealsAsync(AscendantEmpireContext db, int gameId, long quantityPerPerson)
    {
        int[] settlementIds = await db.Settlements
            .WhereComplete()
            .Where(settlement => settlement.GameId == gameId)
            .Where(settlement => settlement.StructureInstance.RemovedOnTurnId == null)
            .Select(settlement => settlement.Id)
            .ToArrayAsync();

        if (settlementIds.Length == 0)
        {
            return [];
        }

        List<PopulationSegment> segments = await db.PopulationSegments
            .Include(segment => segment.AssetBank)
            .Where(segment => segment.AssetBank.Kind == AssetBankKind.Settlement)
            .Where(segment => segment.AssetBank.SettlementId != null && settlementIds.Contains(segment.AssetBank.SettlementId.Value))
            .Where(segment => segment.HealthyCount + segment.SickCount > 0)
            .OrderBy(segment => segment.Id)
            .ToListAsync();

        return
        [
            .. segments
                .GroupBy(segment => (SettlementId: segment.AssetBank.SettlementId!.Value, segment.AssetBank.PlayerId))
                .OrderBy(group => group.Key.SettlementId)
                .Select(group => new SettlementMeal(
                    group.Key.SettlementId,
                    group.Key.PlayerId,
                    [.. group],
                    group.Aggregate(ScaledAmount.Zero, (sum, segment) => sum + MealFor(segment, quantityPerPerson))))
        ];
    }

    /// <summary>
    /// What one group eats in a Round: everybody in it, healthy and sick, at the per-person quantity.
    /// </summary>
    /// <remarks>TODO: RS-69 scales this by the group's ration, which is a full one until then.</remarks>
    private static ScaledAmount MealFor(PopulationSegment segment, long quantityPerPerson)
    {
        return ScaledAmount.FromRaw((long)(segment.HealthyCount + segment.SickCount) * quantityPerPerson);
    }

    /// <summary>
    /// Makes the people of every Settlement that went short sick, and kills some, in proportion to how far short it went.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each group is rolled on its own against the Settlement's whole need and shortfall. Every group went short by the same share of its meal, so that prices
    /// each group's losses by its own headcount, which is what spreading the Settlement's losses by headcount means.
    /// </para>
    /// <para>
    /// Each group draws from its own stream, derived from the Game's seed, the Round and the group, so a re-run repeats the same losses whatever order the
    /// groups are visited in. Stages, never saves.
    /// </para>
    /// </remarks>
    private async Task StarveAsync(AscendantEmpireContext db, int gameId, int roundNumber, IReadOnlyCollection<(SettlementMeal Meal, ScaledAmount Shortfall)> hungry)
    {
        long? gameSeed = await db.GameIndex
            .Where(game => game.Id == gameId)
            .Select(game => (long?)game.GenerationSeed)
            .SingleOrDefaultAsync();

        if (gameSeed is not long seed)
        {
            logger.LogError(
                "Game Id {GameId} was not found, so the {SettlementCount} Settlement(s) that went short of food at the end of Round {RoundNumber} took no losses.",
                gameId,
                hungry.Count,
                roundNumber);

            return;
        }

        foreach ((SettlementMeal meal, ScaledAmount shortfall) in hungry)
        {
            int died = 0;
            int sickened = 0;

            foreach (PopulationSegment group in meal.Groups)
            {
                int peopleBefore = group.HealthyCount + group.SickCount;

                Random random = GameRandom.Create(seed, RandomPurpose.SettlementStarvationCasualties, roundNumber, group.Id);

                StarvationCasualties casualties = StarvationCasualtyCalculator.Calculate(peopleBefore, meal.Need, shortfall, random);

                if (casualties.Total == 0)
                {
                    continue;
                }

                (int healthyCount, int sickCount) = StarvationCasualtyCalculator.Apply(group.HealthyCount, group.SickCount, casualties);

                // Counted off the totals rather than the roll: a sickness with nobody healthy left to take it kills instead.
                int killed = peopleBefore - (healthyCount + sickCount);

                died += killed;
                sickened += casualties.Total - killed;

                group.HealthyCount = healthyCount;
                group.SickCount = sickCount;

                if (healthyCount + sickCount == 0)
                {
                    db.PopulationSegments.Remove(group);
                }
            }

            logger.LogInformation(
                "Settlement Id {SettlementId} in Game Id {GameId} went short of food at the end of Round {RoundNumber}: needed {Need}, short by {Shortfall}. "
                    + "{Died} died and {Sickened} fell sick.",
                meal.SettlementId,
                gameId,
                roundNumber,
                meal.Need.ToDecimal(),
                shortfall.ToDecimal(),
                died,
                sickened);
        }
    }

    /// <param name="PlayerId">The Player holding the Settlement's bank, who pays for the meal.</param>
    /// <param name="Groups">The Settlement's population groups, tracked.</param>
    /// <param name="Need">What all of them eat this Round, in rations of the human Food set.</param>
    private sealed record SettlementMeal(int SettlementId, int PlayerId, List<PopulationSegment> Groups, ScaledAmount Need);
}
