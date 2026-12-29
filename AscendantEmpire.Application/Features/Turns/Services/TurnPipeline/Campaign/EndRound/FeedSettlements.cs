using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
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
/// Feeds every Settlement's people at the end of the Round, out of its own bank and then its network, and starves them only for what neither could cover; then
/// grows every Settlement fed in full by what its own harvest left over, and recovers some of its sick.
/// </summary>
/// <remarks>
/// <para>
/// <b>Everyone eats</b>, healthy and sick, of every status. What one person eats is the standard human body's food requirement: its Food <c>SupplySet</c> at
/// its per-person quantity, read from the catalogue so a Settlement and a Force of the same people eat the same thing. Each group eats that times the ration
/// its holder feeds it (<see cref="RationEffects"/>), and a group fed its ration in full has gone short of nothing.
/// </para>
/// <para>
/// The draw is <see cref="ICarriedFoodConsumptionService.ConsumeFromSettlementsAsync"/>, which levels the set's Assets in rations and records what is eaten as
/// the Player's usage for the Round. A meal it cannot cover makes people sick and then kills them on the underfed Force's footing
/// (<see cref="StarvationCasualtyCalculator"/>), spread across the Settlement's groups by headcount. A group left with nobody is deleted.
/// </para>
/// <para>
/// <b>Growth</b> is the meal's second phase, since it needs the meal's groups, its need and who went short. A Settlement short by any amount does not grow;
/// the rest grow on this Round's recorded harvest less the meal, or less a full meal where that is more (<see cref="SettlementGrowthCalculator"/>). Each group's
/// share of the children is then cut by its ration's fertility.
/// </para>
/// <para>
/// See "The meal" and "Growth" in <c>docs/superpowers/specs/2026-12-21-settlement-population-loop-design.md</c>.
/// </para>
/// </remarks>
internal class FeedSettlements(
    ISupplySetMembershipReader supplySetMembershipReader,
    IPlayerRationReader rationReader,
    ICarriedFoodConsumptionService foodConsumptionService,
    ILogger<FeedSettlements> logger) : IEndCampaignRoundProcess
{
    public string ItemName => "Feed Settlements";

    public int ExecutionOrder => (int)EndCampaignRoundProcessOrder.FeedSettlements;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AscendantEmpireContext db = context.SharedDbContext;

        SettlementDiet? diet = await SettlementDiet.ReadAsync(db);

        if (diet is null)
        {
            logger.LogError(
                "The '{BodyCode}' body has no Food requirement, so no Settlement in Game Id {GameId} ate at the end of Round {RoundNumber}.",
                UnitComponentSeedData.HUMAN_BODY_CODE,
                context.GameId,
                context.CurrentRoundNumber);

            return string.Empty;
        }

        List<SettlementMeal> meals = await ReadMealsAsync(db, context.GameId, context.CurrentRoundNumber, diet.QuantityPerPerson);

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

        // Starving and growing in the same step would be the boom-and-starve cycle the design rules out, so going short by any amount stops growth.
        HashSet<int> wentShortIds = [.. hungry.Select(entry => entry.Meal.SettlementId)];
        SettlementMeal[] fedInFull = [.. meals.Where(meal => wentShortIds.Contains(meal.SettlementId) == false)];
        IReadOnlyDictionary<int, long> rationCostByAssetId = amountsPerUnitBySetId.GetValueOrDefault(diet.SupplySetId) ?? new Dictionary<int, long>();

        int born = await GrowAsync(db, context.GameId, context.CurrentRoundNumber, fedInFull, rationCostByAssetId);

        // After growth, so people who recover this Round only count towards it from the next.
        int healed = HealSick(fedInFull);

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Fed {SettlementCount} Settlement(s) in Game Id {GameId} at the end of Round {RoundNumber}; {HungryCount} went short, {Born} people were born and {Healed} recovered.",
            meals.Count,
            context.GameId,
            context.CurrentRoundNumber,
            hungry.Count,
            born,
            healed);

        return string.Empty;
    }

    /// <summary>
    /// Recovers some of the sick in every group of the Settlements fed in full, and returns how many recovered. Stages, never saves.
    /// </summary>
    private static int HealSick(IReadOnlyList<SettlementMeal> fedInFull)
    {
        int totalHealed = 0;

        foreach (PopulationSegment group in fedInFull.SelectMany(meal => meal.Groups))
        {
            int healed = NaturalHealing.CalculateHealed(group.SickCount, NaturalHealing.OWN_SETTLEMENT_RATE);

            group.SickCount -= healed;
            group.HealthyCount += healed;

            totalHealed += healed;
        }

        return totalHealed;
    }

    /// <summary>
    /// Grows every Settlement fed in full by what its own harvest left over this Round, and returns how many people were born.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The surplus is this Round's production in the round records, priced in rations through the Food set, less the meal just eaten. What was lost for want of
    /// storage counts, since the surplus is a signal of what the land gave rather than a stock: nothing is withdrawn, and the new people's own meals are the cost.
    /// The records are read whoever they were recorded for, so a Settlement conquered this Round still counts its own harvest.
    /// </para>
    /// <para>
    /// Prisoners of war never grow, and only the healthy count. A subjugated group's children are its status and nationality under control from this Round, so
    /// they serve the full term. Stages, never saves.
    /// </para>
    /// </remarks>
    private async Task<int> GrowAsync(AscendantEmpireContext db, int gameId, int roundNumber, IReadOnlyList<SettlementMeal> fedInFull, IReadOnlyDictionary<int, long> rationCostByAssetId)
    {
        if (fedInFull.Count == 0)
        {
            return 0;
        }

        int[] settlementIds = [.. fedInFull.Select(meal => meal.SettlementId)];

        var production = await db.PlayerAssetProductions
            .Where(row => row.RoundNumber == roundNumber)
            .Where(row => settlementIds.Contains(row.SettlementId))
            .GroupBy(row => new { row.SettlementId, row.AssetId })
            .Select(group => new { group.Key.SettlementId, group.Key.AssetId, ProducedRaw = group.Sum(row => row.ProducedQuantity) })
            .ToListAsync();

        Dictionary<int, ScaledAmount> producedRationsBySettlementId = production
            .Where(row => rationCostByAssetId.ContainsKey(row.AssetId))
            .GroupBy(row => row.SettlementId)
            .ToDictionary(
                group => group.Key,
                group => group.Aggregate(ScaledAmount.Zero, (sum, row) => sum + new CarriedRation(row.AssetId, row.ProducedRaw, rationCostByAssetId[row.AssetId]).InRations));

        int? prisonersAssetId = await db.Assets
            .Where(asset => asset.Code == PopulationAssetCodes.PRISONERS_OF_WAR)
            .Select(asset => (int?)asset.Id)
            .SingleOrDefaultAsync();

        if (prisonersAssetId is null)
        {
            logger.LogWarning(
                "The '{AssetCode}' asset was not found, so no group was kept from growing as prisoners of war in Game Id {GameId} at the end of Round {RoundNumber}.",
                PopulationAssetCodes.PRISONERS_OF_WAR,
                gameId,
                roundNumber);
        }

        int born = 0;

        foreach (SettlementMeal meal in fedInFull)
        {
            // Against at least a full meal, so a short ration never buys children, while a generous one still costs them.
            ScaledAmount surplus = producedRationsBySettlementId.GetValueOrDefault(meal.SettlementId, ScaledAmount.Zero) - (meal.Need > meal.FullNeed ? meal.Need : meal.FullNeed);

            PopulationSegment[] parents = [.. meal.Groups.Where(group => group.AssetId != prisonersAssetId && group.HealthyCount > 0).OrderBy(group => group.Id)];

            int newPeople = SettlementGrowthCalculator.CalculateNewPeople(surplus, parents.Sum(group => group.HealthyCount));

            if (newPeople == 0)
            {
                continue;
            }

            int[] shares = SettlementGrowthCalculator.ApplyFertility(
                SettlementGrowthCalculator.DistributeNewPopulationToGroups(newPeople, [.. parents.Select(group => group.HealthyCount)]),
                [.. parents.Select(group => RationOf(meal.Rations, group))]);

            for (int index = 0; index < parents.Length; index++)
            {
                if (shares[index] > 0)
                {
                    FindOrAddChildrenGroup(db, meal, parents[index], roundNumber).HealthyCount += shares[index];
                }
            }

            newPeople = shares.Sum();

            if (newPeople == 0)
            {
                continue;
            }

            born += newPeople;

            logger.LogInformation(
                "Settlement Id {SettlementId} in Game Id {GameId} grew by {Born} at the end of Round {RoundNumber} on a surplus of {Surplus}.",
                meal.SettlementId,
                gameId,
                newPeople,
                roundNumber,
                surplus.ToDecimal());
        }

        return born;
    }

    /// <summary>
    /// The group a parent group's children join: the parent itself for civilians, otherwise the same status and nationality under control from this Round.
    /// </summary>
    /// <remarks>
    /// One row per (bank, status, nationality, control round), so children join a group captured this Round, and the children of two older groups alike share
    /// one row. A row added here joins <see cref="SettlementMeal.Groups"/> so the next parent finds it.
    /// </remarks>
    private static PopulationSegment FindOrAddChildrenGroup(AscendantEmpireContext db, SettlementMeal meal, PopulationSegment parent, int roundNumber)
    {
        if (parent.ControlledSinceRound is null)
        {
            return parent;
        }

        PopulationSegment? existing = meal.Groups.FirstOrDefault(group =>
            group.AssetBankId == parent.AssetBankId
            && group.AssetId == parent.AssetId
            && group.NationalityPlayerId == parent.NationalityPlayerId
            && group.ControlledSinceRound == roundNumber);

        if (existing is not null)
        {
            return existing;
        }

        var children = new PopulationSegment
        {
            AssetBankId = parent.AssetBankId,
            AssetId = parent.AssetId,
            NationalityPlayerId = parent.NationalityPlayerId,
            ControlledSinceRound = roundNumber
        };

        db.PopulationSegments.Add(children);
        meal.Groups.Add(children);

        return children;
    }

    /// <summary>
    /// Every standing Settlement in the Game finished before this Round with anybody in it, its groups, and what they need to eat this Round.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Tracked, because a group that starves is written back. Each group eats the ration its holder, the bank's Player, feeds it.
    /// </para>
    /// <para>
    /// A Settlement finished this Round is left out: its people already ate as the Force that built it, and it has had no harvest yet. One finished outside any
    /// Turn matches no <c>PlayerTurn</c>, so it eats.
    /// </para>
    /// </remarks>
    private async Task<List<SettlementMeal>> ReadMealsAsync(AscendantEmpireContext db, int gameId, int roundNumber, long quantityPerPerson)
    {
        int[] settlementIds = await db.Settlements
            .WhereComplete()
            .Where(settlement => settlement.GameId == gameId)
            .Where(settlement => settlement.StructureInstance.RemovedOnTurnId == null)
            .Where(settlement => db.PlayerTurns.Any(turn => turn.Id == settlement.StructureInstance.CompletedOnTurnId && turn.RoundNumber == roundNumber) == false)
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

        IReadOnlyDictionary<int, PlayerRations> rationsByPlayerId = await rationReader.GetRationsAsync(db, [.. segments.Select(segment => segment.AssetBank.PlayerId).Distinct()]);

        return
        [
            .. segments
                .GroupBy(segment => (SettlementId: segment.AssetBank.SettlementId!.Value, segment.AssetBank.PlayerId))
                .OrderBy(group => group.Key.SettlementId)
                .Select(group =>
                {
                    PlayerRations rations = rationsByPlayerId[group.Key.PlayerId];

                    return new SettlementMeal(
                        group.Key.SettlementId,
                        group.Key.PlayerId,
                        [.. group],
                        group.Aggregate(ScaledAmount.Zero, (sum, segment) => sum + RationEffects.ScaleMeal(FullMealFor(segment, quantityPerPerson), RationOf(rations, segment))),
                        group.Aggregate(ScaledAmount.Zero, (sum, segment) => sum + FullMealFor(segment, quantityPerPerson)),
                        rations);
                })
        ];
    }

    /// <summary>
    /// What one group eats in a Round on a full ration: everybody in it, healthy and sick, at the per-person quantity.
    /// </summary>
    private static ScaledAmount FullMealFor(PopulationSegment segment, long quantityPerPerson)
    {
        return ScaledAmount.FromRaw((long)(segment.HealthyCount + segment.SickCount) * quantityPerPerson);
    }

    private static Ration RationOf(PlayerRations rations, PopulationSegment segment)
    {
        return rations.For(segment.AssetId, segment.NationalityPlayerId);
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
    /// <param name="Need">What all of them eat this Round on their rations, in rations of the human Food set.</param>
    /// <param name="FullNeed">What all of them would eat on a full ration, which the surplus is measured against at least.</param>
    /// <param name="Rations">The holder's rations, which every group here shares.</param>
    private sealed record SettlementMeal(int SettlementId, int PlayerId, List<PopulationSegment> Groups, ScaledAmount Need, ScaledAmount FullNeed, PlayerRations Rations);
}
