using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;

namespace AscendantEmpire.Application.Features.FoodSimulator.Classes;

/// <summary>
/// The figures the game keeps in code rather than in the catalogue, each starting at the game's own.
/// </summary>
internal sealed record FoodSimulationRules
{
    /// <summary>The surplus rations that buy one new person.</summary>
    public long FoodPerNewPerson { get; init; } = SettlementGrowthCalculator.FOOD_PER_NEW_PERSON;

    /// <summary>The growth cap outside a golden age.</summary>
    public int GrowthRatePerThousand { get; init; } = SettlementGrowthCalculator.MAX_GROWTH_RATE_PER_THOUSAND;

    /// <summary>The share who fall sick or die in a Round with no food at all.</summary>
    public long StarvationSeverityPerThousand { get; init; } = StarvationCasualtyCalculator.STARVATION_SEVERITY_PER_THOUSAND;

    public RationEffectValues Rations { get; init; } = RationEffectValues.Default;

    public RiverBonusValues Rivers { get; init; } = RiverBonusValues.Default;

    /// <summary>The share of what a patch held when first worked that is stripped each Round, for each method a village works.</summary>
    public IReadOnlyDictionary<ExtractionMethod, ScaledPercent> StripRates { get; init; } = ExtractionRateCalculator.BASE_STRIP_RATES;

    /// <summary>The share of the village's sick who recover each Round.</summary>
    public decimal VillageHealingRate { get; init; } = NaturalHealing.OWN_SETTLEMENT_RATE;

    /// <summary>The share of the Settler's injured who recover each Round, on land nobody owns.</summary>
    public decimal WildHealingRate { get; init; } = NaturalHealing.UNOWNED_TILE_RATE;

    public int GoldenAgeLengthInRounds { get; init; } = GoldenAge.LENGTH_IN_ROUNDS;

    public int GoldenAgeGrowthRatePerThousand { get; init; } = GoldenAge.GROWTH_RATE_PER_THOUSAND;

    public int GoldenAgeNewcomersPerRound { get; init; } = GoldenAge.NEWCOMERS_PER_ROUND;
}
