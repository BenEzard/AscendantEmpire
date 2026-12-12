using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using System.Linq.Expressions;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <inheritdoc cref="IPlayerOfficerRankUnlockService"/>
internal sealed class PlayerOfficerRankUnlockService(ILogger<PlayerOfficerRankUnlockService> logger) : IPlayerOfficerRankUnlockService
{
    private const int _BOTTOM_LEVEL = 1;

    public async Task<int> ReconcileAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancellationToken)
    {
        GrantRow[] grants = await LoadGrantsAsync(context, cancellationToken);

        HashSet<int> discovered = DiscoveredIn(await LoadTechnologyRowsAsync(context, row => row.PlayerId == playerId, cancellationToken));

        List<PlayerOfficerRank> ranks = await LoadRanksAsync(context, rank => rank.PlayerId == playerId, cancellationToken);

        return Reconcile(grants, discovered, gameId, playerId, ranks);
    }

    public async Task<int> ReconcileGameAsync(AscendantEmpireContext context, int gameId, CancellationToken cancellationToken)
    {
        GrantRow[] grants = await LoadGrantsAsync(context, cancellationToken);

        int[] playerIds = await context.Players
            .Where(player => player.GameId == gameId)
            .Select(player => player.Id)
            .ToArrayAsync(cancellationToken);

        List<PlayerTechnology> technologyRows = await LoadTechnologyRowsAsync(context, row => row.GameId == gameId, cancellationToken);

        List<PlayerOfficerRank> ranks = await LoadRanksAsync(context, rank => playerIds.Contains(rank.PlayerId), cancellationToken);

        int changed = 0;

        foreach (int playerId in playerIds)
        {
            changed += Reconcile(
                grants,
                DiscoveredIn([.. technologyRows.Where(row => row.PlayerId == playerId)]),
                gameId,
                playerId,
                [.. ranks.Where(rank => rank.PlayerId == playerId)]);
        }

        return changed;
    }

    /// <summary>
    /// Unlocks each of one Player's rank rows that their discovered technologies grant.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An unlock is permanent: only the locked-to-unlocked transition is ever written, and an unlocked row is left alone whatever the catalogue says afterwards. The
    /// bottom level is always unlocked, so a Player can always field something.
    /// </para>
    /// <para>
    /// <c>InUse</c> is written only on the unlock, and only to extend the in-use run: the level is ticked when it is the bottom level or every lower level in the same
    /// domain is already in use. A level opened above a gap the Player left stays unticked, since the in-use set must stay contiguous from level 1, and a gapped set
    /// would make every later save for that domain fail until the player closed it themselves. Levels are visited lowest first per domain, so a run of newly granted levels all tick.
    /// </para>
    /// </remarks>
    private int Reconcile(GrantRow[] grants, HashSet<int> discovered, int gameId, int playerId, List<PlayerOfficerRank> ranks)
    {
        HashSet<(DomainType Domain, int Level)> granted = [.. grants
            .Where(grant => discovered.Contains(grant.TechnologyId))
            .Select(grant => (grant.MovementDomain, grant.Level))];

        int changed = 0;

        foreach (PlayerOfficerRank rank in ranks.OrderBy(rank => rank.Level))
        {
            bool earned = rank.Level == _BOTTOM_LEVEL || granted.Contains((rank.MovementDomain, rank.Level));

            if (rank.IsUnlocked || !earned)
            {
                continue;
            }

            rank.IsUnlocked = true;

            if (!ranks.Any(lower => lower.MovementDomain == rank.MovementDomain && lower.Level < rank.Level && !lower.InUse))
            {
                rank.InUse = true;
            }

            changed++;
        }

        if (changed > 0)
        {
            logger.LogInformation(
                "Reconciled officer rank unlocks for player {PlayerId} in game {GameId}: {ChangedCount} rank row(s) changed.",
                playerId,
                gameId,
                changed);
        }

        return changed;
    }

    private static async Task<GrantRow[]> LoadGrantsAsync(AscendantEmpireContext context, CancellationToken cancellationToken)
    {
        return await context.TechnologyOfficerRankGrants
            .AsNoTracking()
            .Select(grant => new GrantRow(grant.TechnologyId, grant.MovementDomain, grant.Level))
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>
    /// Loads the technology rows in scope, tracked and with no status filter.
    /// </summary>
    /// <remarks>
    /// The callers reconcile with the discovery that triggered them still pending on a tracked entity, so the Discovered filter is applied in memory, where that
    /// change is visible - see <c>PlayerTechnologyYieldModifierService</c>, which has the same shape for the same reason.
    /// </remarks>
    private static async Task<List<PlayerTechnology>> LoadTechnologyRowsAsync(
        AscendantEmpireContext context,
        Expression<Func<PlayerTechnology, bool>> scope,
        CancellationToken cancellationToken)
    {
        await context.PlayerTechnologies
            .Where(scope)
            .LoadAsync(cancellationToken);

        // Read back from the tracker, so a row backfilled and discovered in the same unsaved work is included.
        return [.. context.PlayerTechnologies.Local.Where(scope.Compile())];
    }

    private static HashSet<int> DiscoveredIn(List<PlayerTechnology> technologyRows)
    {
        return [.. technologyRows
            .Where(row => row.Status == TechnologyStatus.Discovered)
            .Select(row => row.TechnologyId)];
    }

    private static async Task<List<PlayerOfficerRank>> LoadRanksAsync(
        AscendantEmpireContext context,
        Expression<Func<PlayerOfficerRank, bool>> scope,
        CancellationToken cancellationToken)
    {
        return await context.PlayerOfficerRanks
            .Where(scope)
            .ToListAsync(cancellationToken);
    }

    private sealed record GrantRow(int TechnologyId, DomainType MovementDomain, int Level);
}
