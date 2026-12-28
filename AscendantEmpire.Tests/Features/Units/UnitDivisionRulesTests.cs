using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Unit tests for <see cref="UnitDivisionRules"/>.
/// </summary>
internal class UnitDivisionRulesTests
{
    private const string _UNIT_NAME = "Rifles";

    /// <summary>The sizes of a company, a platoon and a battalion.</summary>
    private static readonly int[] _INFANTRY_SIZES = [10, 50, 100];

    private static readonly Tag _INFANTRY = new()
    {
        Code = "infantry",
        DisplayName = "Infantry",
        TagType = TagType.MilitaryOrganisationalGroup,
        LeadershipModel = LeadershipModel.Commissioned
    };

    private static readonly Tag _SETTLERS = new()
    {
        Code = OrganisationTagCodes.SETTLER,
        DisplayName = "Settler",
        TagType = TagType.MilitaryOrganisationalGroup,
        LeadershipModel = LeadershipModel.Unled,
        UnledBaseSize = 25,
        UnledDefaultSize = 200,
        UnledMaxSize = 5_000
    };

    [Test, Description("A commissioned Unit keeps its full size through losses, because its formations carry on under strength.")]
    public void ShouldMeasureACommissionedUnitByItsInitialStrength()
    {
        var unit = new UnitInstance { InitialStrength = 50, HealthyCount = 35, InjuredCount = 5 };

        Assert.That(UnitDivisionRules.GetSize(unit, _INFANTRY), Is.EqualTo(50));
    }

    [Test, Description("An unled Unit is measured by the troops it has left, so each base group cut from it is a full one.")]
    public void ShouldMeasureAnUnledUnitByItsCurrentTroops()
    {
        var unit = new UnitInstance { InitialStrength = 200, HealthyCount = 140, InjuredCount = 10 };

        Assert.That(UnitDivisionRules.GetSize(unit, _SETTLERS), Is.EqualTo(150));
    }

    [TestCase(10, false, Description = "The smallest formation has nothing under it to cut.")]
    [TestCase(30, true, Description = "A platoon under strength still has companies.")]
    [TestCase(50, true, Description = "A full platoon has companies.")]
    [TestCase(90, true, Description = "A battalion under strength still has formations.")]
    [TestCase(100, true, Description = "The largest tier can be cut.")]
    [TestCase(55, false, Description = "A size that is not a multiple of the smallest tier can only move whole.")]
    [TestCase(200, false, Description = "A size above every tier can only move whole.")]
    public void ShouldTellWhetherAUnitHasSeveralFormations(int size, bool expected)
    {
        Assert.That(UnitDivisionRules.HasSeveralFormations(size, _INFANTRY_SIZES), Is.EqualTo(expected));
    }

    [Test, Description("With no tiers the Player can field, a Unit has no formations to cut.")]
    public void ShouldFindNoFormationsWhenThereAreNoTiers()
    {
        Assert.That(UnitDivisionRules.HasSeveralFormations(size: 50, tierSizes: []), Is.False);
    }

    [Test, Description("Unled base groups of one Unit in the same Force are one Unit, and stay the original if any of them was.")]
    public void ShouldJoinUnledPiecesOfOneUnitInTheSameGroup()
    {
        List<List<UnitPiece>> groups = UnitDivisionRules.JoinPieces([[new UnitPiece(1, 25, false), new UnitPiece(1, 25, true)]], new HashSet<int> { 1 });

        Assert.That(groups.Single(), Is.EqualTo(new[] { new UnitPiece(1, 50, true) }));
    }

    [Test, Description("A formation put back beside the Unit it was cut from rejoins it.")]
    public void ShouldRejoinAFormationToItsOriginalUnit()
    {
        List<List<UnitPiece>> groups = UnitDivisionRules.JoinPieces([[new UnitPiece(1, 30, true), new UnitPiece(1, 10, false)]], new HashSet<int>());

        Assert.That(groups.Single(), Is.EqualTo(new[] { new UnitPiece(1, 40, true) }));
    }

    [Test, Description("Two formations cut from one commissioned Unit stay two Units when their original is elsewhere.")]
    public void ShouldKeepFormationsApartWithoutTheirOriginalUnit()
    {
        List<List<UnitPiece>> groups = UnitDivisionRules.JoinPieces(
            [[new UnitPiece(1, 30, true)], [new UnitPiece(1, 10, false), new UnitPiece(1, 10, false)]],
            new HashSet<int>());

        Assert.That(groups[1], Is.EqualTo(new[] { new UnitPiece(1, 10, false), new UnitPiece(1, 10, false) }));
    }

    [Test, Description("Companies can be cut from a platoon in any number, leaving the rest under its commander.")]
    public void ShouldAcceptFormationsCutFromACommissionedUnit()
    {
        List<string> errors = Validate(size: 50, new UnitPiece(1, 30, true), new UnitPiece(1, 10, false), new UnitPiece(1, 10, false));

        Assert.That(errors, Is.Empty);
    }

    [Test, Description("Pieces that do not add up would create or lose troops.")]
    public void ShouldRefusePiecesThatDoNotAddUp()
    {
        List<string> errors = Validate(size: 50, new UnitPiece(1, 30, true), new UnitPiece(1, 10, false));

        Assert.That(errors, Is.EqualTo(new[] { "The pieces of Rifles must add up to its full size of 50." }));
    }

    [TestCase(true, true, Description = "Two pieces cannot both be the original Unit.")]
    [TestCase(false, false, Description = "Without an original piece the Unit would vanish from its own split.")]
    public void ShouldRequireExactlyOnePieceToKeepTheOriginal(bool firstKeeps, bool secondKeeps)
    {
        List<string> errors = Validate(size: 50, new UnitPiece(1, 40, firstKeeps), new UnitPiece(1, 10, secondKeeps));

        Assert.That(errors, Is.EqualTo(new[] { "Exactly one piece of Rifles must keep the original unit." }));
    }

    [Test, Description("A cut through the smallest formation is refused.")]
    public void ShouldRefusePiecesThatAreNotWholeFormations()
    {
        List<string> errors = Validate(size: 50, new UnitPiece(1, 45, true), new UnitPiece(1, 5, false));

        Assert.That(errors, Is.EqualTo(new[] { "Rifles can only be divided into formations of 10." }));
    }

    [Test, Description("A Unit that no longer fits the Player's tiers can still move whole into another Force.")]
    public void ShouldAcceptAnUncutUnitThatFitsNoTier()
    {
        Assert.That(Validate(size: 55, new UnitPiece(1, 55, true)), Is.Empty);
    }

    [Test, Description("A Unit that no longer fits the Player's tiers has no formations to cut along.")]
    public void ShouldRefuseToCutAUnitThatFitsNoTier()
    {
        List<string> errors = Validate(size: 55, new UnitPiece(1, 45, true), new UnitPiece(1, 10, false));

        Assert.That(errors, Is.EqualTo(new[] { "Rifles does not fit your military organisation, so it can only move whole." }));
    }

    [Test, Description("An unled Unit divides into whole base groups.")]
    public void ShouldAcceptUnledPiecesOfWholeBaseGroups()
    {
        List<string> errors = UnitDivisionRules.ValidatePieces(_UNIT_NAME, 150, _SETTLERS, [], [new UnitPiece(1, 50, true), new UnitPiece(1, 100, false)]);

        Assert.That(errors, Is.Empty);
    }

    [Test, Description("Unled pieces follow the same rules as today's unled split.")]
    public void ShouldRefuseAnUnledPieceSmallerThanABaseGroup()
    {
        List<string> errors = UnitDivisionRules.ValidatePieces(_UNIT_NAME, 150, _SETTLERS, [], [new UnitPiece(1, 140, true), new UnitPiece(1, 10, false)]);

        Assert.That(errors, Has.One.Contains("at least 25"));
    }

    [Test, Description("Losses are shared across formations in proportion to their size.")]
    public void ShouldShareLossesEvenlyAcrossEqualPieces()
    {
        List<PieceTroops> troops = UnitDivisionRules.ShareTroops([10, 10, 10, 10, 10], healthyCount: 40, injuredCount: 0);

        Assert.That(troops, Is.EqualTo(Enumerable.Repeat(new PieceTroops(8, 0), 5)));
    }

    [Test, Description("Sharing the wounded by size instead of by troops would leave the smallest piece with more wounded than troops.")]
    public void ShouldNeverGiveAPieceMoreWoundedThanTroops()
    {
        List<PieceTroops> troops = UnitDivisionRules.ShareTroops([60, 60, 20], healthyCount: 1, injuredCount: 10);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(troops.Select(piece => piece.Healthy + piece.Injured), Is.EqualTo(new[] { 5, 5, 1 }));
            Assert.That(troops.Sum(piece => piece.Injured), Is.EqualTo(10));
            Assert.That(troops.Select(piece => piece.Healthy), Is.All.GreaterThanOrEqualTo(0));
        }
    }

    [Test, Description("A piece can come out with no troops, which the caller has to be able to see and refuse.")]
    public void ShouldReportAPieceLeftWithNoTroops()
    {
        List<PieceTroops> troops = UnitDivisionRules.ShareTroops([40, 10], healthyCount: 1, injuredCount: 0);

        Assert.That(troops, Is.EqualTo(new[] { new PieceTroops(1, 0), new PieceTroops(0, 0) }));
    }

    private static List<string> Validate(int size, params UnitPiece[] pieces)
    {
        return UnitDivisionRules.ValidatePieces(_UNIT_NAME, size, _INFANTRY, _INFANTRY_SIZES, pieces);
    }
}
