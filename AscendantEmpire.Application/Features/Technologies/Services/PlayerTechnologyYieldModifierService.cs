using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using System.Linq.Expressions;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <inheritdoc cref="IPlayerTechnologyYieldModifierService"/>
internal sealed class PlayerTechnologyYieldModifierService(
    ILogger<PlayerTechnologyYieldModifierService> logger
    ) : IPlayerTechnologyYieldModifierService
{
    public async Task<int> ReconcileAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        CancellationToken cancellationToken)
    {
        GrantRow[] grants = await LoadGrantsAsync(context, cancellationToken);

        List<PlayerTechnology> technologyRows = await LoadTechnologyRowsAsync(context, row => row.PlayerId == playerId, cancellationToken);

        List<PlayerYieldModifier> held = await LoadHeldAsync(context, modifier => modifier.PlayerId == playerId, cancellationToken);

        return Reconcile(context, grants, DiscoveredIn(technologyRows), gameId, playerId, held);
    }

    public async Task<int> ReconcileGameAsync(
        AscendantEmpireContext context,
        int gameId,
        CancellationToken cancellationToken)
    {
        GrantRow[] grants = await LoadGrantsAsync(context, cancellationToken);

        int[] playerIds = await context.Players
            .Where(player => player.GameId == gameId)
            .Select(player => player.Id)
            .ToArrayAsync(cancellationToken);

        List<PlayerTechnology> technologyRows = await LoadTechnologyRowsAsync(context, row => row.GameId == gameId, cancellationToken);

        List<PlayerYieldModifier> held = await LoadHeldAsync(context, modifier => modifier.GameId == gameId, cancellationToken);

        int changed = 0;

        foreach (int playerId in playerIds)
        {
            changed += Reconcile(
                context,
                grants,
                DiscoveredIn([.. technologyRows.Where(row => row.PlayerId == playerId)]),
                gameId,
                playerId,
                [.. held.Where(modifier => modifier.PlayerId == playerId)]);
        }

        return changed;
    }

    /// <summary>
    /// Diffs one Player's held rows against the grants their discovered technologies carry.
    /// </summary>
    /// <remarks>
    /// The key is (<c>SourceId</c>, <c>Resource</c>, <c>BiomeTypeId</c>), matching the table's own unique index with <c>SourceType</c> fixed to Technology.
    /// Two technologies granting the same resource and biome therefore keep separate rows, which is what lets one of them be lost on its own.
    /// </remarks>
    private int Reconcile(
        AscendantEmpireContext context,
        GrantRow[] grants,
        HashSet<int> discovered,
        int gameId,
        int playerId,
        List<PlayerYieldModifier> held)
    {
        Dictionary<ModifierKey, GrantRow> wanted = grants
            .Where(grant => discovered.Contains(grant.TechnologyId))
            .ToDictionary(grant => new ModifierKey(grant.TechnologyId, grant.Resource, grant.BiomeTypeId));

        Dictionary<ModifierKey, PlayerYieldModifier> current = held
            .Where(modifier => modifier.SourceType == ModifierSourceType.Technology)
            .ToDictionary(modifier => new ModifierKey(modifier.SourceId, modifier.Resource, modifier.BiomeTypeId));

        int added = 0;
        int updated = 0;
        int removed = 0;

        foreach ((ModifierKey key, GrantRow grant) in wanted)
        {
            if (!current.TryGetValue(key, out PlayerYieldModifier? modifier))
            {
                context.PlayerYieldModifiers.Add(new PlayerYieldModifier
                {
                    GameId = gameId,
                    PlayerId = playerId,
                    SourceType = ModifierSourceType.Technology,
                    SourceId = grant.TechnologyId,
                    Resource = grant.Resource,
                    BiomeTypeId = grant.BiomeTypeId,
                    FlatValue = grant.FlatValue,
                    PercentValue = grant.PercentValue
                });

                added++;

                continue;
            }

            if (modifier.FlatValue == grant.FlatValue && modifier.PercentValue == grant.PercentValue)
            {
                continue;
            }

            modifier.FlatValue = grant.FlatValue;
            modifier.PercentValue = grant.PercentValue;

            updated++;
        }

        foreach ((ModifierKey key, PlayerYieldModifier modifier) in current)
        {
            if (wanted.ContainsKey(key))
            {
                continue;
            }

            context.PlayerYieldModifiers.Remove(modifier);

            removed++;
        }

        if (added + updated + removed > 0)
        {
            logger.LogInformation(
                "Reconciled technology yield modifiers for player {PlayerId} in game {GameId}: {AddedCount} added, {UpdatedCount} updated, {RemovedCount} removed.",
                playerId,
                gameId,
                added,
                updated,
                removed);
        }

        return added + updated + removed;
    }

    /// <summary>
    /// Loads the whole grant catalogue, which is a handful of rows per technology and the same for every Player in the game.
    /// </summary>
    private static async Task<GrantRow[]> LoadGrantsAsync(AscendantEmpireContext context, CancellationToken cancellationToken)
    {
        return await context.TechnologyYieldModifierGrants
            .AsNoTracking()
            .Select(grant => new GrantRow(grant.TechnologyId, grant.Resource, grant.BiomeTypeId, grant.FlatValue, grant.PercentValue))
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>
    /// Loads the technology rows in scope, tracked and with no status filter.
    /// </summary>
    /// <remarks>
    /// <b>Both of those matter.</b> The callers reconcile inside their own unit of work, with the discovery that triggered them still pending - the status is
    /// set on a tracked entity and saved afterwards. A filter in the <c>Where</c> is evaluated by the database, which has not seen that change yet, so the
    /// Technology just discovered would be missing and the Player would hold nothing until their next discovery committed this one. Filtering in memory reads
    /// the tracked entity instead. This is the same shape <c>PlayerTechnologyAvailabilityService</c> uses, for the same reason.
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

    /// <summary>
    /// Loads the Player's modifier rows tracked, since the reconcile updates and removes them.
    /// </summary>
    /// <remarks>
    /// Read back from the tracker, because a query never returns a row that has been added but not saved. A Turn that discovers by experience and by directed
    /// research reconciles twice before its one save, and the second pass would otherwise add the first's rows again and the unique index would refuse the save.
    /// <c>Local</c> leaves out rows already marked for deletion.
    /// </remarks>
    private static async Task<List<PlayerYieldModifier>> LoadHeldAsync(
        AscendantEmpireContext context,
        Expression<Func<PlayerYieldModifier, bool>> scope,
        CancellationToken cancellationToken)
    {
        await context.PlayerYieldModifiers
            .Where(scope)
            .Where(modifier => modifier.SourceType == ModifierSourceType.Technology)
            .LoadAsync(cancellationToken);

        return [.. context.PlayerYieldModifiers.Local
            .Where(scope.Compile())
            .Where(modifier => modifier.SourceType == ModifierSourceType.Technology)];
    }

    private readonly record struct ModifierKey(int TechnologyId, TileResource Resource, BiomeType? BiomeTypeId);

    private sealed record GrantRow(int TechnologyId, TileResource Resource, BiomeType? BiomeTypeId, long FlatValue, long PercentValue);
}
