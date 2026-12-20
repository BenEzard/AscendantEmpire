using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <summary>
/// The one read path for which other Players somebody has met.
/// </summary>
/// <remarks>
/// Neither answer ever holds the Player themselves.
/// </remarks>
internal interface IPlayerRelationshipReader
{
    Task<IReadOnlySet<int>> GetMetPlayerIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default);

    /// <summary>
    /// Every other Player in the Game the Player has not been introduced to, including one with no relationship row at all.
    /// </summary>
    Task<IReadOnlySet<int>> GetUnmetPlayerIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default);
}
