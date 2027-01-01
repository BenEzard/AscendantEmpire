using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.BackendContracts.Settlements.CreateCommand;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <summary>
/// Recruits a Command in one of a Player's finished Settlements, standing on the Settlement's own tile.
/// </summary>
/// <remarks>
/// <para>
/// Its Units cannot move until the Player's next Turn. They are raised from the Player's own civilians, but cost nothing yet: neither the Settlement's population nor its
/// stockpile changes.
/// </para>
/// <para>The troops are held to <see cref="Military.CommandTroopLimits"/>.</para>
/// <para>A camp cannot recruit, and a ship can only be recruited where it could sail away.</para>
/// </remarks>
internal interface ISettlementRecruitmentService
{
    /// <summary>Recruits one or more Units under one new Command. If any of them is refused, none is recruited.</summary>
    /// <remarks>
    /// The Units must share a movement domain, as <see cref="Units.Classes.CommandDomainRules"/> judges it.
    /// </remarks>
    Task<ServiceResult<CreateCommandResult>> RecruitCommandAsync(int gameId, int playerId, int settlementId, IReadOnlyCollection<UnitToRecruit> units, CancellationToken cancelToken);
}
