using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <inheritdoc cref="IPlayerTechnologyAvailabilityService"/>
internal sealed class PlayerTechnologyAvailabilityService(
    ILogger<PlayerTechnologyAvailabilityService> logger
    ) : IPlayerTechnologyAvailabilityService
{
    public async Task<AvailabilityReconcileResult> ReconcileAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        CancellationToken cancellationToken)
    {
        TechnologyGraph graph = await LoadGraphAsync(context, cancellationToken);

        ILookup<int, QualifyingSettlement> settlements = await LoadSettlementsAsync(
            context.Settlements.Where(settlement => settlement.FoundingPlayerId == playerId),
            cancellationToken);

        await context.PlayerTechnologies
            .Where(row => row.PlayerId == playerId)
            .LoadAsync(cancellationToken);

        // Read back from the tracker, so rows an earlier unsaved pass backfilled are not added again.
        List<PlayerTechnology> rows = [.. context.PlayerTechnologies.Local.Where(row => row.PlayerId == playerId)];

        return Reconcile(context, graph, gameId, playerId, rows, [.. settlements[playerId]]);
    }

    public async Task<AvailabilityReconcileResult> ReconcileGameAsync(
        AscendantEmpireContext context,
        int gameId,
        CancellationToken cancellationToken)
    {
        TechnologyGraph graph = await LoadGraphAsync(context, cancellationToken);

        int[] playerIds = await context.Players
            .Where(player => player.GameId == gameId)
            .Select(player => player.Id)
            .ToArrayAsync(cancellationToken);

        ILookup<int, QualifyingSettlement> settlements = await LoadSettlementsAsync(
            context.Settlements.Where(settlement => settlement.GameId == gameId),
            cancellationToken);

        await context.PlayerTechnologies
            .Where(row => row.GameId == gameId)
            .LoadAsync(cancellationToken);

        ILookup<int, PlayerTechnology> rows = context.PlayerTechnologies.Local
            .Where(row => row.GameId == gameId)
            .ToLookup(row => row.PlayerId);

        int changed = 0;
        HashSet<int> newlyAvailable = [];

        foreach (int playerId in playerIds)
        {
            AvailabilityReconcileResult result = Reconcile(context, graph, gameId, playerId, [.. rows[playerId]], [.. settlements[playerId]]);

            changed += result.ChangedCount;
            newlyAvailable.UnionWith(result.NewlyAvailableTechnologyIds);
        }

        return new AvailabilityReconcileResult(changed, newlyAvailable);
    }

    /// <summary>
    /// Backfills and recomputes one Player's rows against an already-loaded graph.
    /// </summary>
    private AvailabilityReconcileResult Reconcile(
        AscendantEmpireContext context,
        TechnologyGraph graph,
        int gameId,
        int playerId,
        List<PlayerTechnology> rows,
        QualifyingSettlement[] settlements)
    {
        Dictionary<int, PlayerTechnology> byTechnologyId = rows.ToDictionary(row => row.TechnologyId);

        int changed = 0;

        // Rows this call created, so the recompute below can tell a technology the Player has just reached from one that only appeared in the catalogue. Both end
        // the pass Available; only the first is news.
        HashSet<int> backfilledTechnologyIds = [];

        // --- Backfill ---
        // A technology seeded after this game was set up has no row for this Player at all. Its requirements come from the catalogue with no multiplier
        // applied, because the game's settings were consumed at setup and are not re-read here - which is a known limitation rather than a decision: a
        // technology added mid-game is cheaper than its neighbours by exactly the game's multiplier.
        foreach (TechnologyNode node in graph.Nodes.Values)
        {
            if (byTechnologyId.ContainsKey(node.Id))
            {
                continue;
            }

            var backfilled = new PlayerTechnology
            {
                PlayerId = playerId,
                TechnologyId = node.Id,
                GameId = gameId,
                Status = TechnologyStatus.Locked,
                DirectedRequired = node.DirectedRequired,
                ExperienceRequired = node.ExperienceRequired,
                DiffusionRequired = node.DiffusionRequired,
                DirectedPoints = 0,
                ExperiencePoints = 0,
                DiffusionPoints = 0
            };

            context.PlayerTechnologies.Add(backfilled);
            byTechnologyId[node.Id] = backfilled;
            backfilledTechnologyIds.Add(node.Id);
            changed++;

            logger.LogInformation(
                "Backfilled PlayerTechnology for technology {TechnologyId} and player {PlayerId}: it was seeded after the game was set up.",
                node.Id,
                playerId);
        }

        // --- Recompute ---
        HashSet<int> discovered = [.. byTechnologyId.Values
            .Where(row => row.Status == TechnologyStatus.Discovered)
            .Select(row => row.TechnologyId)];

        List<int> newlyAvailableTechnologyIds = [];

        foreach (PlayerTechnology row in byTechnologyId.Values)
        {
            // Unlocked and Discovered are facts about what the Player did, not derivations. A technology does not become unreachable again because somebody
            // re-authored its prerequisites.
            if (row.Status is TechnologyStatus.Unlocked or TechnologyStatus.Discovered)
            {
                continue;
            }

            TechnologyStatus wanted = IsAvailable(graph, row.TechnologyId, discovered, settlements)
                ? TechnologyStatus.Available
                : TechnologyStatus.Locked;

            if (row.Status == wanted)
            {
                continue;
            }

            // Reported before the assignment, because what makes this news is that the Player did not have it a moment ago. A backfilled row was Locked only
            // because this same call created it that way, so it is left out.
            if (wanted == TechnologyStatus.Available && backfilledTechnologyIds.Contains(row.TechnologyId) == false)
            {
                newlyAvailableTechnologyIds.Add(row.TechnologyId);
            }

            row.Status = wanted;
            changed++;
        }

        return new AvailabilityReconcileResult(changed, newlyAvailableTechnologyIds);
    }

    /// <summary>
    /// Whether a technology's prerequisites are satisfied by what the Player has discovered, and its requirements by the Settlements they have founded.
    /// </summary>
    /// <remarks>
    /// All mandatory edges must be met. Optional edges are a choice, so at least one must be met - but only where the technology has any at all, since
    /// "at least one of none" would otherwise lock everything with no optional prerequisites. Every requirement must be met.
    /// </remarks>
    private static bool IsAvailable(TechnologyGraph graph, int technologyId, HashSet<int> discovered, QualifyingSettlement[] settlements)
    {
        if (!graph.Nodes.TryGetValue(technologyId, out TechnologyNode? node))
        {
            // The technology has gone from the catalogue. Leave the orphaned row locked rather than guessing; the catalogue is the authority on what exists.
            return false;
        }

        bool everyMandatoryMet = node.Mandatory.All(discovered.Contains);
        bool anyOptionalMet = node.Optional.Count == 0 || node.Optional.Any(discovered.Contains);

        return everyMandatoryMet && anyOptionalMet && node.Requirements.All(requirement => IsMet(requirement, settlements));
    }

    private static bool IsMet(RequirementRule requirement, QualifyingSettlement[] settlements)
    {
        return requirement.Kind switch
        {
            TechnologyRequirementKind.SettlementCount => settlements.Count(settlement => Matches(requirement, settlement)) >= requirement.RequiredCount,
            _ => throw new InvalidOperationException($"Technology requirement kind {requirement.Kind} has no counter.")
        };
    }

    private static bool Matches(RequirementRule requirement, QualifyingSettlement settlement)
    {
        return (requirement.BiomeTypeId is null || requirement.BiomeTypeId == settlement.BiomeTypeId)
            && (requirement.GeographyTypeId is null || requirement.GeographyTypeId == settlement.GeographyTypeId);
    }

    /// <summary>
    /// Loads the Settlements that count towards a requirement, by the Player who founded them.
    /// </summary>
    /// <remarks>
    /// Neither the current owner nor a razing is looked at, so an earned technology does not disappear when its Settlement is lost.
    /// </remarks>
    private static async Task<ILookup<int, QualifyingSettlement>> LoadSettlementsAsync(IQueryable<Settlement> settlements, CancellationToken cancellationToken)
    {
        List<QualifyingSettlement> qualifying = await settlements
            .AsNoTracking()
            .WhereComplete()
            .Where(settlement => settlement.Tier != SettlementTier.Camp)
            .Select(settlement => new QualifyingSettlement(
                settlement.FoundingPlayerId,
                settlement.StructureInstance.CampaignMap.BiomeTypeId,
                settlement.StructureInstance.CampaignMap.CampaignMapGeographyTypeId))
            .ToListAsync(cancellationToken);

        return qualifying.ToLookup(settlement => settlement.FoundingPlayerId);
    }

    /// <summary>
    /// Loads the whole prerequisite graph, with each technology's requirements.
    /// </summary>
    /// <remarks>
    /// The catalogue is a few hundred technologies with a handful of edges each, and every Player in the game is reconciled against the same graph, so it is
    /// read once and walked in memory rather than queried per technology.
    /// </remarks>
    private static async Task<TechnologyGraph> LoadGraphAsync(AscendantEmpireContext context, CancellationToken cancellationToken)
    {
        var technologies = await context.Technologies
            .AsNoTracking()
            .Select(technology => new
            {
                technology.Id,
                technology.DirectedRequired,
                technology.ExperienceRequired,
                technology.DiffusionRequired
            })
            .ToArrayAsync(cancellationToken);

        var edges = await context.TechnologyPrerequisites
            .AsNoTracking()
            .Select(prerequisite => new
            {
                prerequisite.TechnologyId,
                prerequisite.PrerequisiteTechnologyId,
                prerequisite.PrerequisiteKind
            })
            .ToArrayAsync(cancellationToken);

        Dictionary<int, TechnologyNode> nodes = technologies.ToDictionary(
            technology => technology.Id,
            technology => new TechnologyNode(
                technology.Id,
                technology.DirectedRequired,
                technology.ExperienceRequired,
                technology.DiffusionRequired));

        foreach (var edge in edges)
        {
            if (!nodes.TryGetValue(edge.TechnologyId, out TechnologyNode? node))
            {
                continue;
            }

            if (edge.PrerequisiteKind == TechnologyPrerequisiteKind.Optional)
            {
                node.Optional.Add(edge.PrerequisiteTechnologyId);
            }
            else
            {
                node.Mandatory.Add(edge.PrerequisiteTechnologyId);
            }
        }

        var requirements = await context.TechnologyRequirements
            .AsNoTracking()
            .Select(requirement => new
            {
                requirement.TechnologyId,
                Rule = new RequirementRule(
                    requirement.Kind,
                    requirement.RequiredCount,
                    requirement.BiomeTypeId,
                    requirement.CampaignMapGeographyTypeId)
            })
            .ToArrayAsync(cancellationToken);

        foreach (var requirement in requirements)
        {
            if (nodes.TryGetValue(requirement.TechnologyId, out TechnologyNode? node))
            {
                node.Requirements.Add(requirement.Rule);
            }
        }

        return new TechnologyGraph(nodes);
    }

    private sealed record TechnologyGraph(Dictionary<int, TechnologyNode> Nodes);

    private sealed record TechnologyNode(int Id, int? DirectedRequired, int? ExperienceRequired, int? DiffusionRequired)
    {
        public List<int> Mandatory { get; } = [];

        public List<int> Optional { get; } = [];

        public List<RequirementRule> Requirements { get; } = [];
    }

    private sealed record RequirementRule(
        TechnologyRequirementKind Kind,
        int RequiredCount,
        BiomeType? BiomeTypeId,
        CampaignMapGeographyType? GeographyTypeId);

    /// <summary>
    /// A completed Settlement that is not a Camp, reduced to who founded it and the ground it stands on.
    /// </summary>
    private sealed record QualifyingSettlement(int FoundingPlayerId, BiomeType BiomeTypeId, CampaignMapGeographyType GeographyTypeId);
}
