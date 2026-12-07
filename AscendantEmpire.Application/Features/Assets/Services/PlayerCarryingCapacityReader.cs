using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <inheritdoc cref="IPlayerCarryingCapacityReader" />
/// <remarks>
/// Answers with no modifiers, and queries nothing to do it: no technology grants Carrying Capacity until T-19 authors one, so there is no table to read yet.
/// Registered all the same, so the cap's three call sites are written against the reader from the start.
/// </remarks>
internal sealed class PlayerCarryingCapacityReader : IPlayerCarryingCapacityReader
{
    public Task<PlayerCarryingCapacityModifiers> GetModifiersAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default)
    {
        return Task.FromResult(PlayerCarryingCapacityModifiers.None);
    }
}
