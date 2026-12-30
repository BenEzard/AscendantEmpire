using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

/// <summary>
/// One Player's strip rate for every extraction method their Settlements work, as read by <c>IPlayerExtractionRateReader</c>.
/// </summary>
/// <remarks>A snapshot: it does not change if the Player's modifiers do after it was read.</remarks>
internal sealed class PlayerExtractionRates(int playerId, IReadOnlyDictionary<ExtractionMethod, ScaledPercent> stripRates)
{
    public int PlayerId { get; } = playerId;

    /// <summary>
    /// The rates once every modifier for a method, or for every method, is summed and applied to the base.
    /// </summary>
    public static PlayerExtractionRates FromModifiers(int playerId, IReadOnlyDictionary<ExtractionMethod, ScaledPercent> baseRates, IReadOnlyCollection<ExtractionModifier> modifiers)
    {
        return new PlayerExtractionRates(playerId, baseRates.ToDictionary(
            entry => entry.Key,
            entry =>
            {
                ExtractionModifier[] applicable = [.. modifiers.Where(modifier => modifier.Method is null || modifier.Method == entry.Key)];

                return ExtractionRateCalculator.CalculateStripRate(
                    entry.Value,
                    flatTotal: ScaledPercent.FromRaw(applicable.Sum(modifier => modifier.FlatValue)),
                    percentTotal: ScaledPercent.FromRaw(applicable.Sum(modifier => modifier.PercentValue)));
            }));
    }

    /// <summary>
    /// The share of what a patch held when first worked that the Player's Settlements strip each Round, or <see langword="null"/> for a method no Settlement works.
    /// </summary>
    public ScaledPercent? GetStripRate(ExtractionMethod method)
    {
        return stripRates.TryGetValue(method, out ScaledPercent rate) ? rate : null;
    }
}
