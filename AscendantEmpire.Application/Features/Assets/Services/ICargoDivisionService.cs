using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Domain.Entities.Units;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Shares a Unit's cargo with the new Units cut from it, by the rules in <see cref="CargoShareRules"/>.
/// </summary>
internal interface ICargoDivisionService
{
    /// <summary>
    /// Moves each new Unit's share out of the original's cargo.
    /// </summary>
    /// <remarks>
    /// Stages its changes on the caller's context and does not save.
    /// </remarks>
    /// <param name="original">The Unit that was divided, already reduced to the troops it kept.</param>
    /// <param name="newUnits">The Units cut from it. They must already be saved, since a cargo bank needs their ids.</param>
    Task<ServiceResultBase> DivideAsync(
        AscendantEmpireContext context,
        UnitInstance original,
        IReadOnlyCollection<UnitInstance> newUnits,
        CancellationToken cancelToken = default);
}
