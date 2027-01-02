using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// What a Unit's template says about how it moves on a battle map, and how it is organised.
/// </summary>
internal sealed record BattleMovementProfile(string TemplateName, DomainType Domain, MovementClass? MovementClass, long AllowanceRaw, List<string> TagCodes, Tag? OrganisationTag);

/// <summary>
/// One Unit's reason for holding its group back.
/// </summary>
/// <param name="Message">The player-facing explanation, which names the Unit.</param>
internal sealed record BattleGroupStepRefusal(int BattleUnitId, string Message, bool IsRuleFault, bool IsShortOfMovement, bool HasInsufficientRemaining);

/// <summary>
/// The answer to a step by a whole group. It can be taken only when nothing is refused.
/// </summary>
internal sealed record BattleGroupStepOutcome(IReadOnlyDictionary<int, ScaledAmount> CostsByBattleUnitId, IReadOnlyList<BattleGroupStepRefusal> Refusals)
{
    /// <summary>
    /// Why the group cannot step as one Force. Units with too little movement left share a single message, and any other reason names its Unit.
    /// </summary>
    internal string[] DescribeForForce()
    {
        return [.. Refusals.Select(refusal => refusal.HasInsufficientRemaining ? BattleGroupStepRules.INSUFFICIENT_MOVEMENT_MESSAGE : refusal.Message).Distinct()];
    }
}

/// <summary>
/// Judges a step by a whole group, for both the step itself and what the battle map shows beforehand, so that the two always agree.
/// </summary>
internal static class BattleGroupStepRules
{
    internal const string OUTSIDE_BATTLEFIELD_MESSAGE = "Forces cannot move outside of the battlefield unless a retreat has been declared.";
    internal const string OCCUPIED_MESSAGE = "Another force is already on that tile.";
    internal const string INSUFFICIENT_MOVEMENT_MESSAGE = "This force has insufficient movement points remaining.";

    /// <summary>
    /// Whether a tile is inside the red border.
    /// </summary>
    internal static bool IsInsideBorder(int mapSize, int x, int y)
    {
        const int first = BattleMapGenerator.BORDER_WIDTH;
        int last = mapSize - 1 - first;

        return x >= first && x <= last && y >= first && y <= last;
    }

    /// <param name="playerId">The Player who owns every one of the Units, whose discoveries decide what they have learned.</param>
    /// <returns>How each template moves. One without a compiled snapshot is left out.</returns>
    internal static async Task<Dictionary<int, BattleMovementProfile>> ReadProfilesAsync(
        AscendantEmpireContext context,
        int playerId,
        IEnumerable<BattleUnit> units,
        CancellationToken cancelToken)
    {
        int[] templateIds = [.. units.Select(unit => unit.UnitInstance.UnitTemplateId).Distinct()];
        bool hasDiscoveredSwimming = await SwimmingRules.HasDiscoveredSwimmingAsync(context, playerId, cancelToken);

        // Scalars only: the in-memory provider cannot read back the snapshot's damage profiles.
        return await context.CompiledUnitTemplates
            .Where(compiled => templateIds.Contains(compiled.UnitTemplateId))
            .Select(compiled => new
            {
                compiled.UnitTemplateId,
                compiled.DisplayName,
                compiled.MovementDomain,
                compiled.MovementClass,
                compiled.BattlefieldMovementPoints,
                compiled.OrganisationTag,
                TagCodes = compiled.Capabilities.Select(capability => capability.TagCode).ToList()
            })
            .ToDictionaryAsync(
                compiled => compiled.UnitTemplateId,
                compiled => new BattleMovementProfile(
                    compiled.DisplayName,
                    compiled.MovementDomain,
                    compiled.MovementClass,
                    compiled.BattlefieldMovementPoints,
                    SwimmingRules.AddLearnedTags(compiled.TagCodes, hasDiscoveredSwimming),
                    compiled.OrganisationTag),
                cancelToken);
    }

    /// <summary>
    /// The step from one tile to a neighbour of it, with the tiles beside a diagonal.
    /// </summary>
    internal static BattleStep GetStep(BattleMapTerrain terrain, int fromX, int fromY, int toX, int toY)
    {
        return new BattleStep(TileAt(fromX, fromY), TileAt(toX, toY), Beside: (TileAt(toX, fromY), TileAt(fromX, toY)));

        BattleMapTerrainTile TileAt(int x, int y) => terrain.Tiles[(y * terrain.Grid.Size) + x];
    }

    /// <summary>
    /// Asks the battle movement rules what the step costs each Unit, and names every Unit that cannot take it.
    /// </summary>
    /// <param name="members">The group, with each <see cref="BattleUnit.UnitInstance"/> loaded.</param>
    /// <param name="surcharge">What each Unit pays on top of the step itself.</param>
    internal static BattleGroupStepOutcome Evaluate(
        IEnumerable<BattleUnit> members,
        IReadOnlyDictionary<int, BattleMovementProfile> profilesByTemplateId,
        BattleStep step,
        ScaledAmount surcharge = default)
    {
        Dictionary<int, ScaledAmount> costsByBattleUnitId = [];
        List<BattleGroupStepRefusal> refusals = [];

        foreach (BattleUnit member in members)
        {
            if (!profilesByTemplateId.TryGetValue(member.UnitInstance.UnitTemplateId, out BattleMovementProfile? profile))
            {
                string unknownMessage = $"{StepForceHandler.DescribeUnit(member.UnitInstance, templateName: "Unit")}: How it moves is unknown.";
                refusals.Add(new BattleGroupStepRefusal(member.Id, unknownMessage, IsRuleFault: true, IsShortOfMovement: false, HasInsufficientRemaining: false));

                continue;
            }

            BattleMover mover = new(
                profile.Domain,
                profile.MovementClass,
                profile.TagCodes,
                Allowance: ScaledAmount.FromRaw(profile.AllowanceRaw),
                Remaining: ScaledAmount.FromRaw(member.BattleMovementRemaining),
                member.MovementMode);

            BattleStepOutcome outcome = BattleMovementRules.EvaluateStep(mover, step, surcharge);

            if (outcome.IsAllowed)
            {
                costsByBattleUnitId[member.Id] = outcome.Cost.Value;

                continue;
            }

            string message = $"{StepForceHandler.DescribeUnit(member.UnitInstance, profile.TemplateName)}: {outcome.Refusal.Reason}";
            refusals.Add(new BattleGroupStepRefusal(member.Id, message, outcome.Refusal.IsRuleFault, outcome.IsShortOfMovement, outcome.HasInsufficientRemaining));
        }

        return new BattleGroupStepOutcome(costsByBattleUnitId, refusals);
    }

    /// <summary>
    /// The group as the split rules see it, each Unit named as a refused step would name it.
    /// </summary>
    /// <param name="tierSizesByTagId">The formation sizes of each commissioned organisation.</param>
    internal static BattleSplitMember[] DescribeForSplit(
        IEnumerable<BattleUnit> members,
        IReadOnlyDictionary<int, BattleMovementProfile> profilesByTemplateId,
        IReadOnlyDictionary<int, IReadOnlyCollection<int>> tierSizesByTagId)
    {
        return
        [
            .. members.Select(member =>
            {
                BattleMovementProfile? profile = profilesByTemplateId.GetValueOrDefault(member.UnitInstance.UnitTemplateId);
                bool hasFormations = profile?.OrganisationTag is Tag tag
                    && tierSizesByTagId.TryGetValue(tag.Id, out IReadOnlyCollection<int>? tierSizes)
                    && UnitDivisionRules.HasSeveralFormations(member.Size, tierSizes);

                return new BattleSplitMember(StepForceHandler.DescribeUnit(member.UnitInstance, profile?.TemplateName ?? "Unit"), member.BattleMovementRemaining, hasFormations);
            })
        ];
    }
}
