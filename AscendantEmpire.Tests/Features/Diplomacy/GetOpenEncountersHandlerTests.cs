using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Handlers;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.BackendContracts.ForceOrders.Encounters;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Enums.Diplomacy;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="GetOpenEncountersHandler"/>: which shared tiles a Player is asked about, and what they are told.
/// </summary>
[TestFixture]
internal class GetOpenEncountersHandlerTests : EncounterTestBase
{
    private ICoalitionResolver _coalitionResolver = null!;
    private GetOpenEncountersHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _coalitionResolver = Substitute.For<ICoalitionResolver>();
        GivenCoalitions(new VisionCoalition(1, [PLAYER_ID]), new VisionCoalition(2, [ENEMY_PLAYER_ID]), new VisionCoalition(3, [SECOND_ENEMY_PLAYER_ID]));

        _handler = new GetOpenEncountersHandler(
            NullLogger<GetOpenEncountersHandler>.Instance,
            DbFactory,
            CampaignTurnService,
            _coalitionResolver,
            new SpottedForceReader(),
            new PlayerRelationshipReader());
    }

    [Test, Description("The dialog has to say where it happened and which Forces could act, so everything it needs comes with the encounter.")]
    public async Task ShouldOpenAnEncounterForASpottedEnemyOnASharedTileAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        Encounter encounter = (await GetEncountersAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encounter.CampaignMapTileId, Is.EqualTo(TILE_ID));
            Assert.That((encounter.XCoord, encounter.YCoord), Is.EqualTo((3, 7)));
            Assert.That(encounter.OwnUnitInstanceIds, Is.EqualTo(new[] { OWN_FORCE_ID }));
            Assert.That(encounter.AttackingUnitInstanceIds, Is.EqualTo(new[] { OWN_FORCE_ID }));
            Assert.That(encounter.EnemyPlayerIds, Is.EqualTo(new[] { ENEMY_PLAYER_ID }));
            Assert.That(encounter.IsSpottedByEnemy, Is.False);
            Assert.That(encounter.Options, Is.EqualTo(new[] { EncounterOption.MakeContact, EncounterOption.Attack, EncounterOption.RemainHidden }));
        }
    }

    [Test, Description("A dialog about a hidden Force would be the surest way to give it away.")]
    public async Task ShouldNotOpenAnEncounterForAnUnspottedEnemyAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);

        Assert.That(await GetEncountersAsync(), Is.Empty);
    }

    [Test, Description("An enemy on another tile is a sighting, not an encounter.")]
    public async Task ShouldNotOpenAnEncounterForASpottedEnemyOnAnotherTileAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID, OTHER_TILE_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        Assert.That(await GetEncountersAsync(), Is.Empty);
    }

    [Test, Description("A Player who has answered for a Force is not asked again every Turn.")]
    public async Task ShouldNotOpenAnEncounterAlreadyAnsweredAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID, answeredAtRound: 2);

        Assert.That(await GetEncountersAsync(), Is.Empty);
    }

    [Test, Description("An answer covers the Forces it was given for, so a newcomer is a fresh question about everybody there.")]
    public async Task ShouldReopenWhenAnotherEnemyForceIsSpottedOnTheTileAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID, answeredAtRound: 2);
        await AddForceAsync(SECOND_ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, SECOND_ENEMY_FORCE_ID);

        Assert.That(await GetEncountersAsync(), Has.Count.EqualTo(1));
    }

    [Test, Description("Once a battle has begun on the tile there is no choice left to offer.")]
    public async Task ShouldNotOpenAnEncounterWhereABattleIsUnderWayAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Battles.Add(new Battle { GameId = GAME_ID, CampaignMapTileId = TILE_ID, CommencedAtRoundNumber = 1, OriginalTileStatus = TileOwnershipStatus.Unclaimed, RowVersion = [] });
            await context.SaveChangesAsync();
        }

        Assert.That(await GetEncountersAsync(), Is.Empty);
    }

    [Test, Description("Allies share vision and tiles as a matter of course, so meeting one is not an encounter.")]
    public async Task ShouldNotOpenAnEncounterWithAnAllyAsync()
    {
        GivenCoalitions(new VisionCoalition(1, [PLAYER_ID, ENEMY_PLAYER_ID]));
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        Assert.That(await GetEncountersAsync(), Is.Empty);
    }

    [Test, Description("The client asks on every load, so waiting for somebody else's Turn is an ordinary empty answer and not an error.")]
    public async Task ShouldReturnNothingOutsideThePlayersOwnTurnAsync()
    {
        GivenTurnOf(ENEMY_PLAYER_ID);
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        Assert.That(await GetEncountersAsync(), Is.Empty);
    }

    [Test, Description("One dialog per tile, and it offers Make Contact when any of the peoples there is still unknown.")]
    public async Task ShouldCombineEveryEnemyOnATileIntoOneEncounterAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);
        await MeetAsync(ENEMY_PLAYER_ID);
        await AddForceAsync(SECOND_ENEMY_FORCE_ID, SECOND_ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, SECOND_ENEMY_FORCE_ID);

        Encounter encounter = (await GetEncountersAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encounter.EnemyPlayerIds, Is.EqualTo(new[] { ENEMY_PLAYER_ID, SECOND_ENEMY_PLAYER_ID }));
            Assert.That(encounter.Options, Does.Contain(EncounterOption.MakeContact));
        }
    }

    [Test, Description("The dialog lists who was found, so a second people still hiding there must not be among them.")]
    public async Task ShouldNotNameAHiddenEnemyBesideASpottedOneAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);
        await MeetAsync(ENEMY_PLAYER_ID);
        await AddForceAsync(SECOND_ENEMY_FORCE_ID, SECOND_ENEMY_PLAYER_ID);
        await SpotAsync(SECOND_ENEMY_PLAYER_ID, OWN_FORCE_ID);

        Encounter encounter = (await GetEncountersAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encounter.EnemyPlayerIds, Is.EqualTo(new[] { ENEMY_PLAYER_ID }));
            Assert.That(encounter.Options, Does.Not.Contain(EncounterOption.MakeContact));
            Assert.That(encounter.IsSpottedByEnemy, Is.False, "Saying somebody has seen the Player would reveal the watcher they have not found.");
        }
    }

    [Test, Description("Being seen by the people found there is what takes Remain Hidden away.")]
    public async Task ShouldSayWhenTheEnemyHasSpottedThePlayerAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);
        await SpotAsync(ENEMY_PLAYER_ID, OWN_FORCE_ID);

        Encounter encounter = (await GetEncountersAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encounter.IsSpottedByEnemy, Is.True);
            Assert.That(encounter.Options, Is.EqualTo(new[] { EncounterOption.MakeContact, EncounterOption.Attack }));
        }
    }

    [Test, Description("A builder cannot attack but can still make contact, so it is left out of the one list and not the other.")]
    public async Task ShouldLeaveBuildersOutOfTheAttackAsync()
    {
        await AddForceAsync(51, PLAYER_ID, buildingStructureInstanceId: 40);
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        Encounter encounter = (await GetEncountersAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encounter.OwnUnitInstanceIds, Is.EqualTo(new[] { OWN_FORCE_ID, 51 }));
            Assert.That(encounter.AttackingUnitInstanceIds, Is.EqualTo(new[] { OWN_FORCE_ID }));
        }
    }

    private async Task<IReadOnlyCollection<Encounter>> GetEncountersAsync()
    {
        ServiceResult<IReadOnlyCollection<Encounter>> result = await _handler.Handle(new GetOpenEncountersRequest(GAME_ID, PLAYER_ID), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private void GivenCoalitions(params VisionCoalition[] coalitions)
    {
        _coalitionResolver.ResolveAsync(Arg.Any<AscendantEmpireContext>(), GAME_ID, Arg.Any<CancellationToken>()).Returns(coalitions);
    }
}
