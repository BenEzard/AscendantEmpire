using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <summary>
/// The one writer of a Player's answer for the enemies sharing a tile with them.
/// </summary>
internal interface IEncounterAnswerWriter
{
    /// <summary>
    /// Stages an answer for every enemy Force the Player has spotted on the tile. <b>Saves nothing</b>, so a caller can commit it with whatever the answer was.
    /// </summary>
    /// <remarks>
    /// The answer lives on the spotting record, so it lasts as long as the spotting does.
    /// </remarks>
    /// <returns>How many Forces were answered for, which is zero when none there has been spotted.</returns>
    Task<int> AnswerAsync(AscendantEmpireContext context, int gameId, int playerId, int campaignMapTileId, int roundNumber, CancellationToken cancelToken = default);
}
