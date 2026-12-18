using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Records what a Player's Settlements produced and what the Player used in a Round.
/// </summary>
/// <remarks>
/// Adds to the Round's row and never saves, so the record commits or rolls back with the balance change it describes. An amount that is not above zero writes
/// nothing.
/// </remarks>
internal interface IAssetRoundRecorder
{
    /// <param name="produced">The whole amount produced, including what was lost.</param>
    /// <param name="lost">The part of <paramref name="produced"/> that no store had room for.</param>
    Task AddProductionAsync(
        AscendantEmpireContext context,
        int playerId,
        int roundNumber,
        int settlementId,
        int assetId,
        ScaledAmount produced,
        ScaledAmount lost,
        CancellationToken cancelToken = default);

    Task AddUsageAsync(
        AscendantEmpireContext context,
        int playerId,
        int roundNumber,
        int assetId,
        ScaledAmount used,
        CancellationToken cancelToken = default);
}
