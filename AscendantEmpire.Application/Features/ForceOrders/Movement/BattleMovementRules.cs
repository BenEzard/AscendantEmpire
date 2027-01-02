using System.Text.RegularExpressions;

using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// The single answer to "what does this step on the battle map cost this Unit, or why can't it take it?".
/// </summary>
/// <remarks>
/// <para>
/// Every number of battle map movement lives here. The rules are described in <c>docs/design/units/unit-movement.md</c>, under Tile cost and Terrain.
/// </para>
/// <para>
/// It judges the ground and the Unit's movement only. Whose turn it is, the red border and the Forces standing on the tiles are the caller's to check.
/// </para>
/// </remarks>
internal static partial class BattleMovementRules
{
    /// <summary>The height difference, in levels, at which a slope becomes a cliff.</summary>
    private const int _CLIFF_LEVELS = 3;

    private const decimal _OPEN_GROUND_COST = 1m;

    private const decimal _COST_PER_LEVEL_CLIMBED = 1m;

    private const decimal _FORCED_MARCH_COST_MULTIPLIER = 0.75m;

    private const decimal _STEALTH_EXTRA_COST = 1m;

    /// <summary>
    /// How one movement class copes with the ground.
    /// </summary>
    /// <param name="TreeCost">What a tile with a tree costs at least, or null when trees are closed to it.</param>
    /// <param name="SteepestSlope">The most levels it can go up or down in one step, short of a cliff.</param>
    /// <param name="CanUseCliffs">Whether the right training gets it up or down a cliff.</param>
    /// <param name="GroundCosts">What the ground that is not open to everyone costs it, or null where that ground is closed to it.</param>
    private sealed record MovementClassRules(decimal? TreeCost, int SteepestSlope, bool CanUseCliffs, IReadOnlyDictionary<BattleMapBiomeType, decimal?> GroundCosts);

    /// <summary>
    /// What a river or lake costs by the Unit's tags, or null where it is closed.
    /// </summary>
    private sealed record WaterCosts(decimal? Untagged, decimal? WaterBorne, decimal? Amphibious);

    /// <summary>Ground that costs every movement class the same as a plain.</summary>
    private static readonly HashSet<BattleMapBiomeType> _OPEN_GROUND =
    [
        BattleMapBiomeType.Desert,
        BattleMapBiomeType.Arid,
        BattleMapBiomeType.Ice,
        BattleMapBiomeType.Tundra,
        BattleMapBiomeType.Grassland,
        BattleMapBiomeType.Forest,
        BattleMapBiomeType.Jungle,
        BattleMapBiomeType.Woodland,
        BattleMapBiomeType.SaltFlat,
        BattleMapBiomeType.Oasis,
        BattleMapBiomeType.TallGrass,
        BattleMapBiomeType.Clearing,
        BattleMapBiomeType.Stream,
    ];

    private static readonly HashSet<BattleMapBiomeType> _SEA = [BattleMapBiomeType.Coastal, BattleMapBiomeType.Ocean, BattleMapBiomeType.Shallows, BattleMapBiomeType.Reef];

    private static readonly HashSet<BattleMapBiomeType> _NOT_GROUND = [BattleMapBiomeType.Void, BattleMapBiomeType.Unknown];

    private static readonly IReadOnlyDictionary<BattleMapBiomeType, WaterCosts> _WATER_COSTS = new Dictionary<BattleMapBiomeType, WaterCosts>
    {
        [BattleMapBiomeType.Ford] = new(Untagged: 1m, WaterBorne: 1m, Amphibious: 1m),
        [BattleMapBiomeType.MediumRiver] = new(Untagged: null, WaterBorne: 2m, Amphibious: 1m),
        [BattleMapBiomeType.WaterBody] = new(Untagged: null, WaterBorne: 2m, Amphibious: 1m),
        [BattleMapBiomeType.MajorRiver] = new(Untagged: null, WaterBorne: null, Amphibious: 1m),
    };

    private static readonly IReadOnlyDictionary<MovementClass, MovementClassRules> _RULES_BY_CLASS = new Dictionary<MovementClass, MovementClassRules>
    {
        [MovementClass.Foot] = new(TreeCost: 1.5m, SteepestSlope: 2, CanUseCliffs: true, new Dictionary<BattleMapBiomeType, decimal?>
        {
            [BattleMapBiomeType.Wadi] = 1m,
            [BattleMapBiomeType.Beach] = 1m,
            [BattleMapBiomeType.Scrub] = 1m,
            [BattleMapBiomeType.RockyShore] = 1.5m,
            [BattleMapBiomeType.DuneSea] = 1.5m,
            [BattleMapBiomeType.DeepSnow] = 2m,
            [BattleMapBiomeType.Marsh] = 2m,
            [BattleMapBiomeType.SaltMarsh] = 2m,
            [BattleMapBiomeType.Bog] = 2m,
            [BattleMapBiomeType.Thicket] = 2m,
            [BattleMapBiomeType.Mangrove] = 3m,
            [BattleMapBiomeType.CrevasseField] = 3m,
        }),
        [MovementClass.Mounted] = new(TreeCost: 2m, SteepestSlope: 2, CanUseCliffs: true, new Dictionary<BattleMapBiomeType, decimal?>
        {
            [BattleMapBiomeType.Wadi] = 1m,
            [BattleMapBiomeType.Beach] = 1.5m,
            [BattleMapBiomeType.Scrub] = 1.5m,
            [BattleMapBiomeType.RockyShore] = 2m,
            [BattleMapBiomeType.DuneSea] = 1.5m,
            [BattleMapBiomeType.DeepSnow] = 2m,
            [BattleMapBiomeType.Marsh] = null,
            [BattleMapBiomeType.SaltMarsh] = null,
            [BattleMapBiomeType.Bog] = null,
            [BattleMapBiomeType.Thicket] = 3m,
            [BattleMapBiomeType.Mangrove] = null,
            [BattleMapBiomeType.CrevasseField] = null,
        }),
        [MovementClass.Wheeled] = new(TreeCost: null, SteepestSlope: 1, CanUseCliffs: false, new Dictionary<BattleMapBiomeType, decimal?>
        {
            [BattleMapBiomeType.Wadi] = 1.5m,
            [BattleMapBiomeType.Beach] = 2m,
            [BattleMapBiomeType.Scrub] = 1.5m,
            [BattleMapBiomeType.RockyShore] = null,
            [BattleMapBiomeType.DuneSea] = 3m,
            [BattleMapBiomeType.DeepSnow] = 3m,
            [BattleMapBiomeType.Marsh] = null,
            [BattleMapBiomeType.SaltMarsh] = null,
            [BattleMapBiomeType.Bog] = null,
            [BattleMapBiomeType.Thicket] = null,
            [BattleMapBiomeType.Mangrove] = null,
            [BattleMapBiomeType.CrevasseField] = null,
        }),
    };

    /// <summary>
    /// Judges one Unit's step and prices it.
    /// </summary>
    /// <remarks>
    /// Closed ground is reported ahead of a lack of movement, so a Player is never told to wait for a step that would still be refused.
    /// </remarks>
    /// <param name="surcharge">What the Unit pays on top of the step itself, whatever its Movement Mode.</param>
    /// <returns>What the Unit pays from its own movement, or why the step is refused.</returns>
    /// <exception cref="ArgumentException">The step is diagonal and the tiles beside it are missing.</exception>
    internal static BattleStepOutcome EvaluateStep(BattleMover unit, BattleStep step, ScaledAmount surcharge = default)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(step);

        if (step.IsDiagonal && step.Beside is null)
        {
            throw new ArgumentException("A diagonal step needs the two tiles beside it.", nameof(step));
        }

        if (unit.Domain != DomainType.Land)
        {
            return BattleStepOutcome.Refuse("Only land units can move on the battle map for now.");
        }

        if (unit.MovementClass is not MovementClass movementClass || !_RULES_BY_CLASS.TryGetValue(movementClass, out MovementClassRules? rules))
        {
            return BattleStepOutcome.Fault($"No battle movement rules exist for the movement class '{unit.MovementClass}'.");
        }

        BattleStepOutcome entry = EvaluateEntry(unit, rules, step.Origin, step.Target);

        if (!entry.IsAllowed)
        {
            return entry;
        }

        if (step.IsDiagonal
            && step.Beside is (BattleMapTerrainTile first, BattleMapTerrainTile second)
            && !EvaluateEntry(unit, rules, step.Origin, first).IsAllowed
            && !EvaluateEntry(unit, rules, step.Origin, second).IsAllowed)
        {
            return BattleStepOutcome.Refuse("Cannot squeeze between two tiles that are both closed.");
        }

        return Charge(unit.Allowance, unit.Remaining, ApplyMovementMode(entry.Cost.Value, unit.MovementMode) + surcharge);
    }

    /// <summary>
    /// Whether a Unit has the movement for a step onto level, open ground, the cheapest there is.
    /// </summary>
    internal static bool CanAffordOpenGround(ScaledAmount allowance, ScaledAmount remaining, MovementMode movementMode)
    {
        return Charge(allowance, remaining, ApplyMovementMode(ScaledAmount.FromDecimal(_OPEN_GROUND_COST), movementMode)).IsAllowed;
    }

    /// <summary>
    /// Adjusts the cost of the ground and the climb together for the mode the step is taken in.
    /// </summary>
    private static ScaledAmount ApplyMovementMode(ScaledAmount cost, MovementMode movementMode)
    {
        return movementMode switch
        {
            MovementMode.ForcedMarch => ScaledAmount.FromDecimal(cost.ToDecimal() * _FORCED_MARCH_COST_MULTIPLIER),
            MovementMode.Stealth => cost + ScaledAmount.FromDecimal(_STEALTH_EXTRA_COST),
            _ => cost
        };
    }

    /// <summary>
    /// Prices going from one tile to the next by ground and height alone, whatever movement the Unit has left.
    /// </summary>
    private static BattleStepOutcome EvaluateEntry(BattleMover unit, MovementClassRules rules, BattleMapTerrainTile origin, BattleMapTerrainTile target)
    {
        BattleStepOutcome ground = EvaluateGround(unit, rules, target);

        if (!ground.IsAllowed)
        {
            return ground;
        }

        int levelsClimbed = GetHeight(target) - GetHeight(origin);
        string? slopeRefusal = GetSlopeRefusal(unit, rules, levelsClimbed, hasStream: IsStream(origin) || IsStream(target));

        if (slopeRefusal is not null)
        {
            return BattleStepOutcome.Refuse(slopeRefusal);
        }

        return BattleStepOutcome.Allow(ground.Cost.Value + ScaledAmount.FromDecimal(Math.Max(0, levelsClimbed) * _COST_PER_LEVEL_CLIMBED));
    }

    private static BattleStepOutcome EvaluateGround(BattleMover unit, MovementClassRules rules, BattleMapTerrainTile tile)
    {
        BattleMapBiomeType ground = tile.BattleMapBiomeTypeId;

        if (_NOT_GROUND.Contains(ground))
        {
            return BattleStepOutcome.Refuse("This ground cannot be entered.");
        }

        if (_SEA.Contains(ground))
        {
            return BattleStepOutcome.Refuse("Cannot enter the sea.");
        }

        decimal? cost;

        if (_WATER_COSTS.TryGetValue(ground, out WaterCosts? waterCosts))
        {
            cost = GetWaterCost(unit, waterCosts);

            if (cost is null)
            {
                return BattleStepOutcome.Refuse(GetWaterRefusal(unit, ground, waterCosts));
            }
        }
        else if (_OPEN_GROUND.Contains(ground))
        {
            cost = _OPEN_GROUND_COST;
        }
        else if (!rules.GroundCosts.TryGetValue(ground, out cost))
        {
            return BattleStepOutcome.Fault($"The movement class '{unit.MovementClass}' has no battle movement cost for the ground '{ground}'.");
        }

        if (cost is null)
        {
            return BattleStepOutcome.Refuse($"Cannot enter {Describe(ground)}.");
        }

        if (!tile.HasTree)
        {
            return BattleStepOutcome.Allow(ScaledAmount.FromDecimal(cost.Value));
        }

        return rules.TreeCost is decimal treeCost
            ? BattleStepOutcome.Allow(ScaledAmount.FromDecimal(Math.Max(cost.Value, treeCost)))
            : BattleStepOutcome.Refuse("Cannot pass through trees.");
    }

    private static decimal? GetWaterCost(BattleMover unit, WaterCosts costs)
    {
        if (HasTag(unit, CapabilityTagCodes.AMPHIBIOUS))
        {
            return costs.Amphibious;
        }

        bool canSwim = HasTag(unit, CapabilityTagCodes.WATER_BORNE) && !HasTag(unit, CapabilityTagCodes.DROWNABLE);

        return canSwim ? costs.WaterBorne : costs.Untagged;
    }

    private static string GetWaterRefusal(BattleMover unit, BattleMapBiomeType water, WaterCosts costs)
    {
        if (costs.WaterBorne is null)
        {
            return $"Cannot cross a {Describe(water)}.";
        }

        // Only a load can have stopped a swimmer here, because the water itself can be swum.
        if (HasTag(unit, CapabilityTagCodes.WATER_BORNE))
        {
            return "Carrying too much to swim.";
        }

        return HasTag(unit, CapabilityTagCodes.CAN_LEARN_SWIMMING) ? SwimmingRules.NOT_LEARNED_MESSAGE : $"Cannot swim across a {Describe(water)}.";
    }

    /// <param name="levelsClimbed">How far up the step goes, negative when it goes down.</param>
    /// <param name="hasStream">Whether either tile is a stream, which makes a cliff a waterfall.</param>
    private static string? GetSlopeRefusal(BattleMover unit, MovementClassRules rules, int levelsClimbed, bool hasStream)
    {
        int steepness = Math.Abs(levelsClimbed);

        if (steepness < _CLIFF_LEVELS)
        {
            return steepness > rules.SteepestSlope ? $"This slope is too steep for {unit.MovementClass.ToString()!.ToLowerInvariant()} units." : null;
        }

        if (hasStream)
        {
            return "A waterfall cannot be climbed or descended.";
        }

        if (!rules.CanUseCliffs)
        {
            return $"{unit.MovementClass} units cannot climb or descend cliffs.";
        }

        if (levelsClimbed > 0)
        {
            return HasTag(unit, CapabilityTagCodes.ROCK_CLIMBER) ? null : "Cannot climb this cliff without rock climbing training.";
        }

        return HasTag(unit, CapabilityTagCodes.ABSEILER) ? null : "Cannot descend this cliff without abseiling training.";
    }

    /// <summary>
    /// Settles what the Unit pays for a step it is able to take.
    /// </summary>
    /// <remarks>
    /// A Unit that has not moved yet this Round can always take one step, for everything it has. Without that, one with an allowance of 1 could never climb.
    /// </remarks>
    private static BattleStepOutcome Charge(ScaledAmount allowance, ScaledAmount remaining, ScaledAmount cost)
    {
        if (allowance <= ScaledAmount.Zero)
        {
            return BattleStepOutcome.RefuseForMovement("Carrying too much to move.");
        }

        if (remaining >= cost)
        {
            return BattleStepOutcome.Allow(cost);
        }

        return remaining >= allowance
            ? BattleStepOutcome.Allow(remaining)
            : BattleStepOutcome.RefuseForRemaining(cost, remaining);
    }

    /// <summary>
    /// The tile's height for climbing, where water is level with the ground. A lake on high ground keeps its own height, as it does for sight.
    /// </summary>
    private static int GetHeight(BattleMapTerrainTile tile)
    {
        return Math.Max(0, tile.AltitudeLevel);
    }

    private static bool IsStream(BattleMapTerrainTile tile)
    {
        return tile.BattleMapBiomeTypeId == BattleMapBiomeType.Stream;
    }

    private static bool HasTag(BattleMover unit, string tagCode)
    {
        return SwimmingRules.HasTag(unit.TagCodes, tagCode);
    }

    /// <summary>The ground's name as it reads in the middle of a sentence.</summary>
    private static string Describe(BattleMapBiomeType ground)
    {
        return ground == BattleMapBiomeType.WaterBody ? "lake" : WordBreak().Replace(ground.ToString(), " ").ToLowerInvariant();
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordBreak();
}
