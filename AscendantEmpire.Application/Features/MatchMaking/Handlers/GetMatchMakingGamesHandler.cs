using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.MatchMaking;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.MatchMaking.Handlers;

/// <summary>
/// Lists the games a user can join, with every active slot flagged as claimed or free.
/// </summary>
/// <remarks>
/// <para>
/// <paramref name="UserId"/> comes from the caller's bearer token, not the request body. It marks which slots the caller already controls
/// and which games are waiting on their turn; it does not filter the results.
/// </para>
/// <para>
/// A game reports two separate waits, because filling a lobby takes two steps: <c>IsClaimed</c> says whether a seat is taken, and <c>IsDefined</c>
/// whether the player in it has said who they are. A game only starts once every active slot has both, so <c>HasStarted</c> can be false on a lobby
/// with no free seats left.
/// </para>
/// </remarks>
public record GetMatchMakingGamesRequest(int UserId) : IRequest<ServiceResult<IReadOnlyCollection<MatchMakingGame>>>;

internal class GetMatchMakingGamesRequestValidator : Validator<GetMatchMakingGamesRequest>
{
    public GetMatchMakingGamesRequestValidator()
    {
        RuleFor(x => x.UserId)
            .GreaterThan(0).WithMessage("User Id is required.");
    }
}

internal sealed class GetMatchMakingGamesHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetMatchMakingGamesRequest, ServiceResult<IReadOnlyCollection<MatchMakingGame>>>
{
    public async Task<ServiceResult<IReadOnlyCollection<MatchMakingGame>>> Handle(GetMatchMakingGamesRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Games that have finished setup, whether they are still filling up or already under way.
        // Started games have to stay in this list.
        // Every active slot is returned (claimed and unclaimed) so the UI can show taken vs free seats.
        var rows = await context.Players
            .AsNoTracking()
            .Where(p => p.Status == PlayerStatus.Active)
            .Where(p => p.Game.CreationStatus == GameCreationStatus.SetupComplete)
            .Where(p => p.Game.PlayStatus == GamePlayStatus.AwaitingPlayers || p.Game.PlayStatus == GamePlayStatus.InProgress)
            .Select(p => new
            {
                p.GameId,
                p.Game.GameName,
                p.Game.NumberOfPlayers,
                p.Game.MapWidth,
                p.Game.MapHeight,
                p.Game.PlayStatus,

                PlayerId = p.Id,
                p.RulerTitle,
                p.RulerName,
                p.FactionName,
                p.FactionColour,
                p.UserId,

                // The "has this player completed setup?" signal - see Player.RulerGender. Needed here because a full
                // lobby is no longer a started game: the last definition to land is what starts play.
                p.RulerGender,

                // The same predicate CampaignTurnService.GetCurrentCampaignTurnAsync uses, inlined to keep the listing to one round trip.
                IsTakingCampaignTurn = context.TurnQueueParticipants
                    .Where(tqp => tqp.PlayerId == p.Id)
                    .Where(tqp => tqp.TurnQueue.GameId == p.GameId)
                    .Where(tqp => tqp.TurnQueue.QueueType == TurnQueueType.Campaign)
                    .Where(tqp => tqp.TurnQueue.BattleId == null)
                    .Where(tqp => tqp.TurnQueue.IsCompleted == false)
                    .Where(tqp => tqp.IsActiveInLane)
                    .Any(tqp => tqp.Status == TurnQueueParticipantStatus.TakingTurn)
            })
            .ToListAsync(cancelToken);

        // Group the flat rows into "game -> slots", deriving the claim flags per slot.
        List<MatchMakingGame> games = [.. rows
            .GroupBy(r => new
            {
                r.GameId,
                r.GameName,
                r.NumberOfPlayers,
                r.MapWidth,
                r.MapHeight,
                r.PlayStatus
            })
            .Select(g => new MatchMakingGame
            {
                GameId = g.Key.GameId,
                GameName = g.Key.GameName,
                NumberOfPlayers = g.Key.NumberOfPlayers,
                MapWidth = g.Key.MapWidth,
                MapHeight = g.Key.MapHeight,
                // A full lobby is not a started game: it starts when the last player defines themselves, which IsDefined below is what shows.
                HasStarted = g.Key.PlayStatus == GamePlayStatus.InProgress,
                IsYourTurn = g.Key.PlayStatus == GamePlayStatus.InProgress && g.Any(s => s.UserId == request.UserId && s.IsTakingCampaignTurn),
                Slots = [.. g
                    .Select(s => new MatchMakingSlot
                    {
                        PlayerId = s.PlayerId,
                        RulerTitle = s.RulerTitle,
                        RulerName = s.RulerName,
                        FactionName = s.FactionName,
                        FactionColour = s.FactionColour,
                        RulerLabel = $"{s.RulerTitle} {s.RulerName} ({s.FactionName})",
                        // A slot with a UserId is taken; if that UserId is ours, it's our seat.
                        IsClaimed = s.UserId != null,
                        IsClaimedByCurrentUser = s.UserId == request.UserId,
                        // Claimed is not the same as ready: a seated player who has not filled the setup form in is still
                        // carrying the placeholders their slot was seeded with, and the game is still waiting on them.
                        IsDefined = s.RulerGender != null
                    })
                    // Ordered by id, not by label: players rename themselves once they claim a seat, and ordering by the label would make the rows jump about between refreshes while a lobby fills.
                    .OrderBy(s => s.PlayerId)]
            })
            .OrderBy(g => g.GameName)];

        return ServiceResult<IReadOnlyCollection<MatchMakingGame>>.Succeed(games);
    }
}
