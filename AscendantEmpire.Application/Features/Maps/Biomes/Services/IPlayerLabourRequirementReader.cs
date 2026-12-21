using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Services;

/// <summary>
/// Reads a Player's labour requirement for every biome: each biome's <c>LabourRequirement</c> with the Player's <c>PlayerLabourModifier</c> rows applied.
/// </summary>
/// <remarks>
/// The only way to get a Player's labour requirement, so the formula (<see cref="LabourRequirementCalculator"/>) cannot drift between consumers. Reads through the
/// caller's context, so a read made during the pipeline sees that pipeline's uncommitted writes.
/// </remarks>
internal interface IPlayerLabourRequirementReader
{
    /// <summary>
    /// The Player's labour requirement in every biome. A Player with no modifiers, or no such Player, gets the base requirements.
    /// </summary>
    Task<PlayerLabourRequirements> GetRequirementsAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken = default);
}
