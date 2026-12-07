using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Reads one Player's Carrying Capacity modifiers, summed.
/// </summary>
/// <remarks>
/// <para>
/// Player-global: a grant raises every Unit the Player fields, whatever its domain, so there is no per-Asset or per-biome axis to key on - unlike
/// <see cref="IPlayerExtractionEfficiencyReader"/>.
/// </para>
/// <para>
/// The seam exists before anything fills it. T-19 adds the catalogue grant, the reconciled modifier rows and the real reader behind this interface, and does
/// it without reopening the take paths, which already hold the interface rather than a hard-coded zero.
/// </para>
/// </remarks>
internal interface IPlayerCarryingCapacityReader
{
    Task<PlayerCarryingCapacityModifiers> GetModifiersAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default);
}
