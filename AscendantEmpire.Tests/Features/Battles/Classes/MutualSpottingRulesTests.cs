using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Enums;

namespace AscendantEmpire.Tests.Features.Battles.Classes;

/// <summary>
/// Tests for <see cref="MutualSpottingRules"/>, which decides whether opposing Forces on a tile have spotted each other and who attacks.
/// </summary>
[TestFixture]
internal class MutualSpottingRulesTests
{
    private const int _PLAYER_A = 1;
    private const int _PLAYER_B = 2;
    private const int _PLAYER_C = 3;

    private static readonly ForceKey _UNIT_A = new(RecordType.Unit, 10);
    private static readonly ForceKey _UNIT_B = new(RecordType.Unit, 20);
    private static readonly ForceKey _UNIT_C = new(RecordType.Unit, 30);
    private static readonly ForceKey _COMMAND_B = new(RecordType.Command, 5);

    private static ForceSpotting Spotted(int byPlayerId, ForceKey force, int round, int? playerTurnId = null, int turnSequence = 0)
    {
        return new ForceSpotting(byPlayerId, force, round, playerTurnId, turnSequence);
    }

    [Test, Description("A one-sided spotting starts nothing on its own; the spotter's Player decides (CM-82).")]
    public void ShouldFindNoBattleWhenOnlyOneSideHasSpottedTheOther()
    {
        MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_UNIT_B, _PLAYER_B)],
            [Spotted(_PLAYER_A, _UNIT_B, round: 1)]);

        Assert.That(battle, Is.Null);
    }

    [Test, Description("Two Forces of one Player are never at war with each other, however they are recorded.")]
    public void ShouldFindNoBattleBetweenForcesOfOnePlayer()
    {
        MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_UNIT_B, _PLAYER_A)],
            [Spotted(_PLAYER_A, _UNIT_B, round: 1), Spotted(_PLAYER_A, _UNIT_A, round: 1)]);

        Assert.That(battle, Is.Null);
    }

    [Test, Description("Mutual spotting starts a battle, and the Force spotted first defends while the one that spotted it attacks.")]
    public void ShouldMakeTheForceSpottedFirstTheDefender()
    {
        MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_UNIT_B, _PLAYER_B)],
            [Spotted(_PLAYER_A, _UNIT_B, round: 2), Spotted(_PLAYER_B, _UNIT_A, round: 3)]);

        Assert.That(battle, Is.EqualTo(new MutualSpottingBattle(_UNIT_A, _PLAYER_A, _UNIT_B, _PLAYER_B)));
    }

    [Test, Description("Within a Round the start-of-Round roll comes before any Turn, then Turn, then sequence, as the spotted rows are ordered.")]
    public void ShouldOrderSpottingsWithinARoundByTurnThenSequence()
    {
        MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_UNIT_B, _PLAYER_B)],
            [Spotted(_PLAYER_A, _UNIT_B, round: 2, playerTurnId: 7, turnSequence: 9), Spotted(_PLAYER_B, _UNIT_A, round: 2, playerTurnId: 7, turnSequence: 4)]);

        Assert.That(battle!.DefendingForce, Is.EqualTo(_UNIT_A), "Spotted at sequence 4, before B at 9.");
    }

    [Test, Description("Forces spotted at the same moment, as by one start-of-Round roll, are settled by key so the answer never depends on read order.")]
    public void ShouldBreakATieByTheLowerForceKey()
    {
        MutualSpottingBattle? forwards = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_UNIT_B, _PLAYER_B)],
            [Spotted(_PLAYER_A, _UNIT_B, round: 2), Spotted(_PLAYER_B, _UNIT_A, round: 2)]);

        MutualSpottingBattle? backwards = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_B, _PLAYER_B), new TileForce(_UNIT_A, _PLAYER_A)],
            [Spotted(_PLAYER_B, _UNIT_A, round: 2), Spotted(_PLAYER_A, _UNIT_B, round: 2)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(forwards!.DefendingForce, Is.EqualTo(_UNIT_A));
            Assert.That(backwards, Is.EqualTo(forwards));
        }
    }

    [Test, Description("A Command is one Force, so its Units appearing several times on the tile still make one pair.")]
    public void ShouldTreatACommandAsOneForce()
    {
        MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_COMMAND_B, _PLAYER_B), new TileForce(_COMMAND_B, _PLAYER_B)],
            [Spotted(_PLAYER_A, _COMMAND_B, round: 1), Spotted(_PLAYER_B, _UNIT_A, round: 2)]);

        Assert.That(battle, Is.EqualTo(new MutualSpottingBattle(_UNIT_A, _PLAYER_A, _COMMAND_B, _PLAYER_B)));
    }

    [Test, Description("Of several mutual pairs on one tile, the pair holding the earliest-spotted Force decides who defends and who attacks.")]
    public void ShouldChooseThePairWithTheEarliestSpottedForce()
    {
        MutualSpottingBattle? battle = MutualSpottingRules.FindBattle(
            [new TileForce(_UNIT_A, _PLAYER_A), new TileForce(_UNIT_B, _PLAYER_B), new TileForce(_UNIT_C, _PLAYER_C)],
            [
                Spotted(_PLAYER_A, _UNIT_B, round: 3),
                Spotted(_PLAYER_B, _UNIT_A, round: 3),
                Spotted(_PLAYER_C, _UNIT_A, round: 4),
                Spotted(_PLAYER_A, _UNIT_C, round: 1)
            ]);

        Assert.That(battle, Is.EqualTo(new MutualSpottingBattle(_UNIT_A, _PLAYER_A, _UNIT_C, _PLAYER_C)));
    }
}
