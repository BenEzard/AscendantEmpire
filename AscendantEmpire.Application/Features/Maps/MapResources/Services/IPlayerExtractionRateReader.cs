using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <summary>
/// Reads a Player's strip rate for every extraction method: each method's base with the Player's <c>PlayerExtractionModifier</c> rows applied.
/// </summary>
/// <remarks>
/// The only way to get a Player's strip rate, so the formula (<see cref="ExtractionRateCalculator"/>) cannot drift between consumers. Reads through the caller's
/// context, so a read made during the pipeline sees that pipeline's uncommitted writes.
/// </remarks>
internal interface IPlayerExtractionRateReader
{
    /// <summary>
    /// The Player's strip rate for every method a Settlement works. A Player with no modifiers, or no such Player, gets the base rates.
    /// </summary>
    Task<PlayerExtractionRates> GetRatesAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default);
}
