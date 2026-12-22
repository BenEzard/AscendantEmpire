using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Domestic.Classes;

namespace AscendantEmpire.Application.Features.Domestic.Services;

/// <summary>
/// Reads the rations Players have set on the Domestic Advisor's Edicts page.
/// </summary>
internal interface IPlayerRationReader
{
    /// <summary>
    /// The rations of each Player asked for, one entry per id whether or not they have set any.
    /// </summary>
    Task<IReadOnlyDictionary<int, PlayerRations>> GetRationsAsync(AscendantEmpireContext context, IReadOnlyCollection<int> playerIds, CancellationToken cancelToken = default);
}
