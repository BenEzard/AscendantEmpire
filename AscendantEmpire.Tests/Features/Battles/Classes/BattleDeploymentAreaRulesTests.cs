using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Battles.Classes;

/// <summary>
/// Tests for <see cref="BattleDeploymentAreaRules"/>: which edge an attacker's step puts it on, and where that puts the defenders.
/// </summary>
[TestFixture]
internal class BattleDeploymentAreaRulesTests
{
    private const long _GAME_SEED = 42;
    private const int _TILE_ID = 112;

    [TestCase(MoveDirection.North, BattleDeploymentArea.South, BattleDeploymentArea.North, Description = "Stepping North entered from the south.")]
    [TestCase(MoveDirection.East, BattleDeploymentArea.West, BattleDeploymentArea.East, Description = "Stepping East entered from the west.")]
    [TestCase(MoveDirection.South, BattleDeploymentArea.North, BattleDeploymentArea.South, Description = "Stepping South entered from the north.")]
    [TestCase(MoveDirection.West, BattleDeploymentArea.East, BattleDeploymentArea.West, Description = "Stepping West entered from the east.")]
    public void ShouldFaceTheSidesAcrossTheMapWhenTheStepIsStraight(MoveDirection stepDirection, BattleDeploymentArea attackerArea, BattleDeploymentArea defenderArea)
    {
        BattleDeploymentArea area = BattleDeploymentAreaRules.ForAttacker(stepDirection, _GAME_SEED, _TILE_ID, roundNumber: 1);

        Assert.That((area, BattleDeploymentAreaRules.ForDefenders([area])), Is.EqualTo((attackerArea, defenderArea)));
    }

    [TestCase(MoveDirection.NorthEast, BattleDeploymentArea.South, BattleDeploymentArea.West, Description = "Came through the south-west corner.")]
    [TestCase(MoveDirection.SouthEast, BattleDeploymentArea.North, BattleDeploymentArea.West, Description = "Came through the north-west corner.")]
    [TestCase(MoveDirection.SouthWest, BattleDeploymentArea.North, BattleDeploymentArea.East, Description = "Came through the north-east corner.")]
    [TestCase(MoveDirection.NorthWest, BattleDeploymentArea.South, BattleDeploymentArea.East, Description = "Came through the south-east corner.")]
    public void ShouldRollEitherEdgeBesideTheCornerWhenTheStepIsDiagonal(MoveDirection stepDirection, BattleDeploymentArea firstEdge, BattleDeploymentArea secondEdge)
    {
        BattleDeploymentArea[] RollRounds() => [.. Enumerable.Range(1, 50).Select(round => BattleDeploymentAreaRules.ForAttacker(stepDirection, _GAME_SEED, _TILE_ID, round))];

        BattleDeploymentArea[] areas = RollRounds();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(areas.Distinct(), Is.EquivalentTo(new[] { firstEdge, secondEdge }));
            Assert.That(RollRounds(), Is.EqualTo(areas), "The game seed decides, so the same battle always gives the same edge.");
        }
    }

    [TestCase(BattleDeploymentArea.North, BattleDeploymentArea.South, Description = "Opposite edges leave the defenders no edge to face them from.")]
    [TestCase(BattleDeploymentArea.South, BattleDeploymentArea.West, Description = "Neighbouring edges surround the defenders too.")]
    public void ShouldPutTheDefendersInTheCentreWhenAttackersHaveSeveralEdges(BattleDeploymentArea firstEdge, BattleDeploymentArea secondEdge)
    {
        Assert.That(BattleDeploymentAreaRules.ForDefenders([firstEdge, secondEdge, firstEdge]), Is.EqualTo(BattleDeploymentArea.Centre));
    }

    [TestCase(BattleDeploymentArea.North, 2, 2, 17, 2, Description = "The first row inside the red border.")]
    [TestCase(BattleDeploymentArea.East, 17, 2, 17, 17, Description = "The last column inside the red border.")]
    [TestCase(BattleDeploymentArea.South, 2, 17, 17, 17, Description = "The last row inside the red border.")]
    [TestCase(BattleDeploymentArea.West, 2, 2, 2, 17, Description = "The first column inside the red border.")]
    [TestCase(BattleDeploymentArea.Centre, 6, 6, 13, 13, Description = "The middle third both ways, kept symmetrical when the map does not divide by three.")]
    public void ShouldCoverOnlyTheAreaItself(BattleDeploymentArea area, int left, int top, int right, int bottom)
    {
        const int size = 20;

        IEnumerable<(int X, int Y)> tiles = Enumerable.Range(-1, size + 2).SelectMany(y => Enumerable.Range(-1, size + 2).Select(x => (x, y)));

        Assert.That(
            tiles.Where(tile => BattleDeploymentAreaRules.Contains(area, size, tile.X, tile.Y)),
            Is.EqualTo(tiles.Where(tile => tile.X >= left && tile.X <= right && tile.Y >= top && tile.Y <= bottom)));
    }
}
