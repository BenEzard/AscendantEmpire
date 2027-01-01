using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Features.Settlements.Classes;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <summary>
/// Recruits Units in one of a Player's finished Settlements, standing on the Settlement's own tile.
/// </summary>
/// <remarks>
/// <para>
/// The Units cannot move until the Player's next Turn. They are raised from the Player's own civilians, but cost nothing yet: neither the Settlement's population nor its
/// stockpile changes.
/// </para>
/// <para>Whether recruited alone or as a Command, the troops are held to <see cref="Military.CommandTroopLimits"/>.</para>
/// <para>A camp cannot recruit, and a ship can only be recruited where it could sail away.</para>
/// </remarks>
internal interface ISettlementRecruitmentService
{
    /// <summary>Recruits one Unit, in no Command.</summary>
    Task<ServiceResultBase> RecruitUnitAsync(int gameId, int playerId, int settlementId, UnitToRecruit unit, CancellationToken cancelToken);

    /// <summary>Recruits the Units under one new Command. If any of them is refused, none is recruited.</summary>
    /// <remarks>
    /// The Units must share a movement domain, as <see cref="Units.Classes.CommandDomainRules"/> judges it.
    /// </remarks>
    Task<ServiceResultBase> RecruitCommandAsync(int gameId, int playerId, int settlementId, IReadOnlyCollection<UnitToRecruit> units, CancellationToken cancelToken);
}
