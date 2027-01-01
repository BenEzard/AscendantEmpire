using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="SplitForceStrategy"/> — no database required, because the strategy reads only the context handed to it.
/// </summary>
/// <remarks>
/// The numbers mirror the settler in the ticket: an unled organisation with a base size of 25, and a template allowing 1.0 campaign movement
/// point (1,000 raw, on the Scale 1,000 fixed-point convention).
/// </remarks>
[TestFixture]
internal class SplitForceStrategyTests
{
    private const int _UNLED_BASE_SIZE = 25;
    private const int _UNLED_MAX_SIZE = 200;
    private const long _FULL_CAMPAIGN_MOVEMENT = 1_000;

    private static readonly ForceActionOfficer _commander = new(IsCommander: true, MaxSoldiers: 220);

    private SplitForceStrategy _strategy = null!;

    [SetUp]
    public void SetUp()
    {
        _strategy = new SplitForceStrategy();
    }

    /// <summary>Builds an organisation tag; defaults to the unled settler shape from the ticket.</summary>
    private static ForceActionOrganisation Organisation(
        LeadershipModel? leadershipModel = LeadershipModel.Unled,
        int? unledBaseSize = _UNLED_BASE_SIZE)
    {
        return new ForceActionOrganisation
        {
            TagId = 9,
            Code = OrganisationTagCodes.SETTLER,
            DisplayName = "Settler",
            LeadershipModel = leadershipModel,
            UnledBaseSize = unledBaseSize,
            UnledMaxSize = _UNLED_MAX_SIZE
        };
    }

    /// <summary>Builds the selected Force, defaulting to a 100-strong settler that has not yet moved.</summary>
    private static ForceActionForce Force(
        int healthyCount = 100,
        int injuredCount = 0,
        long campaignMovementRemaining = _FULL_CAMPAIGN_MOVEMENT,
        ForceActionOrganisation? organisation = null)
    {
        return new ForceActionForce
        {
            UnitInstanceId = 5,
            PlayerId = 1,
            CampaignMapTileId = 112,
            CommandId = 7,
            DisplayName = "Settler",
            HealthyCount = healthyCount,
            InjuredCount = injuredCount,
            CampaignMovementRemaining = campaignMovementRemaining,
            CampaignMovementPoints = _FULL_CAMPAIGN_MOVEMENT,
            Organisation = organisation ?? Organisation(),
            // Splitting reads none of these; they are here because the record requires them. The settlement strategies are what exercise them.
            CapabilityTagCodes = [],
            TileIsWater = false,
            TileGeographyIsTraversable = true,
            TileGeographyName = "Flat",
            IsInBattle = false
        };
    }

    private static ForceActionContext Context(ForceActionForce force)
    {
        return new ForceActionContext { SelectedForce = force, OtherForcesOnTile = [], TakeableMapResourcesOnTile = [], TileAssetsOnTile = [] };
    }

    [Test, Description("The action type doubles as display order, so a wrong one would move the button as well as mislabel it.")]
    public void ShouldIdentifyItselfAsTheSplitForceAction()
    {
        Assert.That(_strategy.ActionType, Is.EqualTo(ForceActionType.SplitForce));
    }

    [Test, Description("With no organisation tag there is no base size to divide along, so the action is hidden rather than disabled.")]
    public void ShouldHideTheActionWhenTheForceHasNoOrganisationTag()
    {
        // The builder defaults to a settler organisation, so the tagless case is expressed by stripping it back off.
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force() with { Organisation = null }));

        Assert.That(result, Is.Null, "A force with no organisation tag should not be offered the split action at all.");
    }

    [Test, Description("Splitting a Command costs every Unit in it a full turn, so one Unit short of movement blocks it.")]
    public void ShouldBlockTheSplitOfACommandWhenAUnitHasMoved()
    {
        ForceActionForce force = CommissionedForce(initialStrength: 10) with { CampaignMovementRemaining = _FULL_CAMPAIGN_MOVEMENT - 1 };

        ForceActionAvailability? result = _strategy.Evaluate(CommandContext(force));

        Assert.That(result!.DisabledReasons, Is.EqualTo(new[] { "Settler has already moved this turn. Splitting requires a full turn." }));
    }

    [Test, Description("A Unit in battle cannot reorganise, and nor can the Command it belongs to.")]
    public void ShouldBlockTheSplitOfACommandWhenAUnitIsInBattle()
    {
        ForceActionAvailability? result = _strategy.Evaluate(CommandContext(CommissionedForce(initialStrength: 10) with { IsInBattle = true }));

        Assert.That(result!.DisabledReasons, Is.EqualTo(new[] { "Settler is in battle." }));
    }

    [Test, Description("Soldiers can only leave under a junior officer, so the split needs one who can lead the smallest part there is to cut: a company of 10, or a Unit of 15 that has none.")]
    public void ShouldNeedAJuniorWhoCanLeadTheSmallestPart([Values] bool isPlatoon, [Values] bool hasComrades, [Values(null, 9, 10, 14, 15)] int? juniorLimit)
    {
        ForceActionContext context = Context(CommissionedForce(initialStrength: isPlatoon ? 50 : 15)) with
        {
            OtherForcesOnTile = hasComrades ? [CommissionedForce(initialStrength: 15) with { UnitInstanceId = 6 }] : [],
            CommandOfficers = juniorLimit is null ? [_commander] : [_commander, new ForceActionOfficer(IsCommander: false, juniorLimit)]
        };

        ForceActionAvailability? result = _strategy.Evaluate(context);

        string[] expectedReasons = juniorLimit >= (isPlatoon ? 10 : 15) ? [] : ["This force has no junior officer who can lead a second one."];
        bool isHidden = isPlatoon == false && hasComrades == false;
        Assert.That(result?.DisabledReasons, Is.EqualTo(isHidden ? null : expectedReasons));
    }

    [Test, Description("Settlers need no officer to leave, but any soldiers they leave behind need their commander.")]
    public void ShouldLetUnledUnitsLeaveWithoutAJunior([Values] bool hasSoldiers, [Values] bool hasCommander)
    {
        ForceActionContext context = CommandContext(hasSoldiers ? CommissionedForce(initialStrength: 10) : Force()) with { CommandOfficers = hasCommander ? [_commander] : [] };

        Assert.That(_strategy.Evaluate(context)!.IsEnabled, Is.EqualTo(hasCommander || hasSoldiers == false));
    }

    [Test, Description("A company alone is a single formation, and nothing the Player does this turn will change that, so the action is hidden.")]
    public void ShouldHideTheActionForALoneSmallestFormation()
    {
        Assert.That(_strategy.Evaluate(Context(CommissionedForce(initialStrength: 10))), Is.Null);
    }

    [Test, Description("An unled Unit in battle cannot reorganise either.")]
    public void ShouldBlockTheSplitOfALoneUnledUnitInBattle()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force() with { IsInBattle = true }));

        Assert.That(result!.DisabledReasons, Is.EqualTo(new[] { "Settler is in battle." }));
    }

    [Test, Description("The only Unit in its Command has nobody to be split from, so it is judged as though it were alone.")]
    public void ShouldJudgeTheOnlyUnitInACommandByItsOwnSize()
    {
        ForceActionForce neighbour = Force() with { UnitInstanceId = 6, CommandId = 8 };
        ForceActionContext context = Context(Force(healthyCount: _UNLED_BASE_SIZE) with { CommandId = 7 }) with { OtherForcesOnTile = [neighbour] };

        ForceActionAvailability? result = _strategy.Evaluate(context);

        Assert.That(result!.DisabledReasons, Is.EqualTo(new[] { "Settler is too small to split." }));
    }

    private static ForceActionForce CommissionedForce(int initialStrength)
    {
        return Force(healthyCount: initialStrength, organisation: Organisation(LeadershipModel.Commissioned, unledBaseSize: null) with { TierSizes = [10, 50, 100] }) with
        {
            InitialStrength = initialStrength
        };
    }

    /// <summary>The Force beside settlers of its own Command, under a commander.</summary>
    private static ForceActionContext CommandContext(ForceActionForce force)
    {
        return Context(force with { CommandId = 7 }) with { OtherForcesOnTile = [Force() with { UnitInstanceId = 6, CommandId = 7 }], CommandOfficers = [_commander] };
    }

    [Test, Description("A commissioned Unit whose tier sizes are unknown has no formations to cut along, so the action is hidden rather than greyed out.")]
    public void ShouldHideTheActionWhenTheOrganisationIsCommissioned()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(organisation: Organisation(LeadershipModel.Commissioned))));

        Assert.That(result, Is.Null, "A commissioned force should not be offered the unled split action.");
    }

    [Test, Description("An unspecified leadership model reads as commissioned here too, so with no tier sizes it is hidden, not permitted by absence.")]
    public void ShouldHideTheActionWhenTheLeadershipModelIsUnspecified()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(organisation: Organisation(leadershipModel: null))));

        Assert.That(result, Is.Null, "An unspecified leadership model should be treated as commissioned, and so hidden.");
    }

    [Test, Description("The ordinary success case: an unled force of two whole groups with a full turn comes back enabled, no reasons.")]
    public void ShouldAllowTheSplitWhenTheForceIsUnledLargeEnoughAndUnmoved()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force()));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.True, "A full-strength, unmoved unled force should be splittable.");
            Assert.That(result.DisabledReasons, Is.Empty);
        }
    }

    [Test, Description("Two whole groups is the inclusive floor; an off-by-one would block the most common split there is.")]
    public void ShouldAllowTheSplitWhenTheForceIsExactlyTwoWholeGroups()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(healthyCount: _UNLED_BASE_SIZE * 2)));

        Assert.That(result!.IsEnabled, Is.True, "A force of exactly two whole groups is at the boundary and should be splittable.");
    }

    [Test, Description("Injured soldiers still move with the force, so they count towards the size a split is measured against.")]
    public void ShouldAllowTheSplitWhenHealthyAndInjuredTogetherMakeTwoGroups()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(healthyCount: _UNLED_BASE_SIZE, injuredCount: _UNLED_BASE_SIZE)));

        Assert.That(result!.IsEnabled, Is.True, "Healthy and injured together make two whole groups, so the force should be splittable.");
    }

    [Test, Description("Too small to yield two groups is fixable by reinforcing, so the action is disabled with a reason, not hidden.")]
    public void ShouldBlockTheSplitWhenTheForceCannotYieldTwoWholeGroups()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(healthyCount: (_UNLED_BASE_SIZE * 2) - 1)));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons, Has.Exactly(1).Items);
            Assert.That(result.DisabledReasons.Single(), Does.Contain("too small to split").And.Contain("Settler"),
                "The reason should name the force it is about, so it still reads correctly with several forces on a tile.");
        }
    }

    [Test, Description("Splitting costs a whole turn, so a force even one movement point down has already gone somewhere.")]
    public void ShouldBlockTheSplitWhenAnyMovementHasAlreadyBeenSpent()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(campaignMovementRemaining: _FULL_CAMPAIGN_MOVEMENT - 1)));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons, Has.Exactly(1).Items);
            Assert.That(result.DisabledReasons.Single(), Does.Contain("already moved this turn"));
        }
    }

    [Test, Description("A Force carrying more than a full allowance still counts as having full movement, which is what the Split gate asks for — it is no longer proof the Force has not moved this turn.")]
    public void ShouldAllowTheSplitWhenAForceIsCarryingMoreThanAFullAllowance()
    {
        // Movement left unspent is carried into the next turn on top of the allowance, so a Force can open its turn
        // above it — and, having moved, still sit at or above it. The Split gate cannot tell the two apart without
        // knowing what was actually granted this turn, which is not stored. Pinned here so the loosening is visible
        // rather than discovered later.
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(campaignMovementRemaining: _FULL_CAMPAIGN_MOVEMENT + 1_000)));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.IsEnabled, Is.True);
    }

    [Test, Description("Every failing rule is reported at once, so fixing one problem does not simply reveal the next.")]
    public void ShouldReportEveryFailingRuleWhenBothSizeAndMovementFail()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(healthyCount: 10, campaignMovementRemaining: 0)));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons, Has.Exactly(2).Items, "Both broken rules should be reported at once.");
            Assert.That(result.DisabledReasons, Has.One.Contains("too small to split"));
            Assert.That(result.DisabledReasons, Has.One.Contains("already moved this turn"));
        }
    }

    [Test, Description("An unled tag missing its sizes is bad data, surfaced rather than disguised as a commissioned force.")]
    public void ShouldBlockTheSplitWhenAnUnledTagHasNoAuthoredBaseSize()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(organisation: Organisation(unledBaseSize: null))));

        Assert.That(result, Is.Not.Null, "A misconfigured unled tag should be reported, not hidden as though it were commissioned.");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons.Single(), Does.Contain("no authored base size"));
        }
    }
}
