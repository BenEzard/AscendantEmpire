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
    /// The share of a patch's ceiling the Player's Settlements strip each Round, or <see langword="null"/> for a method no Settlement works.
    /// </summary>
    public ScaledPercent? GetStripRate(ExtractionMethod method)
    {
        return stripRates.TryGetValue(method, out ScaledPercent rate) ? rate : null;
    }
}
