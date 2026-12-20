using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <summary>
/// One Player introducing themselves to others.
/// </summary>
/// <param name="RevealedForces">The Forces that made contact, which each of the others can see from now on.</param>
/// <param name="PlayerTurnId">The initiator's open Turn.</param>
internal sealed record FirstContact(
    int GameId,
    int InitiatorPlayerId,
    IReadOnlyCollection<int> OtherPlayerIds,
    IReadOnlyCollection<ForceKey> RevealedForces,
    int RoundNumber,
    int PlayerTurnId);

/// <summary>
/// The one writer of first contact between two Players.
/// </summary>
internal interface IFirstContactService
{
    /// <summary>
    /// Stages an introduction on the caller's context: both relationships, both Players' experience, the spotting of the Forces that made contact, and the others' notifications.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Saves nothing</b>, so everything commits together or not at all. Whether the Players are close enough to meet is the caller's decision.
    /// </para>
    /// <para>
    /// The caller's save throws a <c>DbUpdateException</c> when another request introduced the same Players first. That is the guard against paying twice, so it must be reported as a refusal
    /// rather than retried.
    /// </para>
    /// </remarks>
    /// <returns>The Players introduced, leaving out any already met. Fails, staging nothing, when that is nobody or the experience cannot be accrued.</returns>
    Task<ServiceResult<IReadOnlyCollection<int>>> IntroduceAsync(AscendantEmpireContext context, FirstContact contact, CancellationToken cancelToken = default);
}
