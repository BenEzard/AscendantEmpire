using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Battles.Classes;

/// <summary>
/// Decides which area of the battle map each side starts a Battle in, and which tiles that is.
/// </summary>
internal static class BattleDeploymentAreaRules
{
    /// <summary>
    /// Whether a tile is in the area: the first row or column inside the border on its edge, or the middle third of the map both ways for the centre.
    /// </summary>
    /// <remarks>
    /// The client draws the same area in <c>deploymentArea.ts</c>, so change both together.
    /// </remarks>
    public static bool Contains(BattleDeploymentArea area, int mapSize, int x, int y)
    {
        const int first = BattleMapGenerator.BORDER_WIDTH;
        int last = mapSize - 1 - first;
        int centreFirst = mapSize / 3;
        int centreLast = mapSize - 1 - centreFirst;

        return area switch
        {
            BattleDeploymentArea.North => y == first && x >= first && x <= last,
            BattleDeploymentArea.East => x == last && y >= first && y <= last,
            BattleDeploymentArea.South => y == last && x >= first && x <= last,
            BattleDeploymentArea.West => x == first && y >= first && y <= last,
            BattleDeploymentArea.Centre => x >= centreFirst && x <= centreLast && y >= centreFirst && y <= centreLast,
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, "The area must be an edge or the centre.")
        };
    }

    /// <summary>
    /// The edge an attacker entered by, which is the one behind the direction it stepped.
    /// </summary>
    /// <remarks>
    /// A diagonal step came in through a corner, so one of the two edges beside it is rolled. The roll is per direction rather than per Unit, so Units that stepped the same way start together.
    /// </remarks>
    public static BattleDeploymentArea ForAttacker(MoveDirection stepDirection, long gameSeed, int campaignMapTileId, int roundNumber)
    {
        return stepDirection switch
        {
            MoveDirection.North => BattleDeploymentArea.South,
            MoveDirection.East => BattleDeploymentArea.West,
            MoveDirection.South => BattleDeploymentArea.North,
            MoveDirection.West => BattleDeploymentArea.East,
            MoveDirection.NorthEast => RollEdge(BattleDeploymentArea.South, BattleDeploymentArea.West),
            MoveDirection.SouthEast => RollEdge(BattleDeploymentArea.North, BattleDeploymentArea.West),
            MoveDirection.SouthWest => RollEdge(BattleDeploymentArea.North, BattleDeploymentArea.East),
            MoveDirection.NorthWest => RollEdge(BattleDeploymentArea.South, BattleDeploymentArea.East),
            _ => throw new ArgumentOutOfRangeException(nameof(stepDirection), stepDirection, "The step direction must be one of the eight compass directions.")
        };

        BattleDeploymentArea RollEdge(BattleDeploymentArea first, BattleDeploymentArea second)
        {
            Random random = GameRandom.Create(gameSeed, RandomPurpose.DiagonalAttackEdge, campaignMapTileId, roundNumber, (long)stepDirection);

            return random.Next(2) == 0 ? first : second;
        }
    }

    /// <summary>
    /// The edge opposite the attackers when they share one, or the centre when they start from several.
    /// </summary>
    public static BattleDeploymentArea ForDefenders(IEnumerable<BattleDeploymentArea> attackerAreas)
    {
        BattleDeploymentArea[] edges = [.. attackerAreas.Distinct()];

        if (edges.Length > 1)
        {
            return BattleDeploymentArea.Centre;
        }

        return edges.Single() switch
        {
            BattleDeploymentArea.North => BattleDeploymentArea.South,
            BattleDeploymentArea.East => BattleDeploymentArea.West,
            BattleDeploymentArea.South => BattleDeploymentArea.North,
            BattleDeploymentArea.West => BattleDeploymentArea.East,
            _ => throw new ArgumentOutOfRangeException(nameof(attackerAreas), edges[0], "Attackers start from an edge.")
        };
    }
}
