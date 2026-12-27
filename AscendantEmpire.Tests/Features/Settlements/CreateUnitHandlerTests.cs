using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="CreateUnitHandler"/> and <see cref="CreateCommandHandler"/>, through the one service both recruit with: what a settlement recruits, and what it refuses.
/// </summary>
/// <remarks>
/// On the containerised tier, because the real <see cref="ForceLifecycleWriter"/> allocates its sequence numbers with raw SQL.
/// </remarks>
[TestFixture]
internal class CreateUnitHandlerTests : GameSqlServerTestBase
{
    private const int _MAP_WIDTH = 4;
    private const int _MAP_HEIGHT = 4;
    private const int _ROUND_NUMBER = 1;

    /// <summary>A legal size for the settler, whose organisation is unled in multiples of 25.</summary>
    private const int _TROOPS = 100;

    private int _gameId;
    private int _playerId;
    private int _otherPlayerId;
    private int _playerTurnId;
    private int _tileId;
    private int _eastTileId;
    private int _southTileId;
    private int _settlerTemplateId;

    private ICampaignTurnService _campaignTurnService = null!;
    private IMediator _mediator = null!;

    [SetUp]
    public async Task SetUpGameAsync()
    {
        await SeedGameAsync(mapWidth: _MAP_WIDTH, mapHeight: _MAP_HEIGHT, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Create Unit Game", NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;
        _playerTurnId = await OpenFirstPlayerTurnAsync(_gameId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await context.Players.Where(p => p.GameId == _gameId).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();
        _playerId = playerIds[0];
        _otherPlayerId = playerIds[1];

        int[] tileIds = await context.CampaignMaps.Where(t => t.GameId == _gameId).OrderBy(t => t.CampaignMapId).Select(t => t.CampaignMapId).ToArrayAsync();
        _tileId = tileIds[0];
        _eastTileId = tileIds[1];
        _southTileId = tileIds[_MAP_WIDTH];

        _settlerTemplateId = await context.UnitTemplates.Where(t => t.Code == "SETTLER").Select(t => t.Id).SingleAsync();

        _campaignTurnService = Substitute.For<ICampaignTurnService>();
        _mediator = Substitute.For<IMediator>();

        ItIsTheTurnOf(_playerId);
    }

    [Test, Description("A recruited Unit is the player's own people, stands on the settlement's tile with that settlement as its home, and cannot march until next turn.")]
    public async Task ShouldCreateTheUnitOnTheSettlementsTileAsync()
    {
        int settlementId = await SeedSettlementAsync();

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created), () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance unit = await context.UnitInstances.AsNoTracking().SingleAsync(u => u.HomeSettlementId == settlementId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(unit.PlayerId, Is.EqualTo(_playerId));
            Assert.That(unit.CampaignMapTileId, Is.EqualTo(_tileId));
            Assert.That(unit.UnitTemplateId, Is.EqualTo(_settlerTemplateId));
            Assert.That(unit.HealthyCount, Is.EqualTo(_TROOPS));
            Assert.That(unit.InitialStrength, Is.EqualTo(_TROOPS));
            Assert.That(unit.PopulationAssetId, Is.EqualTo(_civiliansAssetId));
            Assert.That(unit.NationalityPlayerId, Is.EqualTo(_playerId));
            Assert.That(unit.CampaignMovementRemaining, Is.Zero);
            Assert.That(unit.CampaignMovementReplenishedOnRound, Is.EqualTo(_ROUND_NUMBER), "Unstamped, this Round's replenishment would grant it movement after all.");
        }
    }

    [Test, Description("A camp is refused, because only a village or larger recruits.")]
    public async Task ShouldRefuseACampAsync()
    {
        int settlementId = await SeedSettlementAsync(tier: SettlementTier.Camp);

        await AssertRefusedAsync(settlementId, _TROOPS, "A camp cannot recruit");
    }

    [Test, Description("A rival's settlement reads as not found rather than forbidden, so the endpoint cannot be used to find where rivals have settled.")]
    public async Task ShouldNotFindARivalsSettlementAsync()
    {
        int settlementId = await SeedSettlementAsync(ownerPlayerId: _otherPlayerId);

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A settlement still being built is not yet one that can recruit.")]
    public async Task ShouldNotFindAnUnfinishedSettlementAsync()
    {
        int settlementId = await SeedSettlementAsync(isComplete: false);

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("Recruiting is an order, so it is refused while another player is taking their turn.")]
    public async Task ShouldRefuseOnAnotherPlayersTurnAsync()
    {
        int settlementId = await SeedSettlementAsync();
        ItIsTheTurnOf(_otherPlayerId);

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
    }

    [Test, Description("A template the player has not unlocked cannot be recruited by naming its id, whatever the dialog offers.")]
    public async Task ShouldNotFindATemplateThePlayerHasNotUnlockedAsync()
    {
        int settlementId = await SeedSettlementAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.PlayerUnlockedTemplates.Where(unlock => unlock.PlayerId == _playerId && unlock.UnitTemplateId == _settlerTemplateId).ExecuteDeleteAsync();
        }

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("An unled Unit must be a multiple of its organisation's base size, the rule splitting one also keeps.")]
    public async Task ShouldRefuseAnUnledSizeOffTheBaseAsync()
    {
        int settlementId = await SeedSettlementAsync();

        await AssertRefusedAsync(settlementId, troops: 30, "25");
    }

    [TestCase(10, true, Description = "The lowest tier's formation is legal.")]
    [TestCase(50, true, Description = "A higher tier multiplies up from the one below it.")]
    [TestCase(20, false, Description = "A size between tiers is no formation at all.")]
    [TestCase(100, false, Description = "A tier beyond those the player's ranks allow cannot be fielded, though it is laid out.")]
    public async Task ShouldOnlyAllowTheSizesOfACommissionedOrganisationsTiersAsync(int troops, bool isAllowed)
    {
        int settlementId = await SeedSettlementAsync();
        await CommissionTheSettlerAsync();

        ServiceResultBase result = await HandleAsync(settlementId, troops);

        Assert.That(result.HasSucceeded, Is.EqualTo(isAllowed), () => string.Join("; ", result.Errors));
    }

    [Test, Description("A ship is refused at an inland settlement, where it could never leave the tile.")]
    public async Task ShouldRefuseAShipInlandAsync()
    {
        int settlementId = await SeedSettlementAsync();
        await MakeTheSettlerAShipAsync();

        await AssertRefusedAsync(settlementId, _TROOPS, "Ships can only be recruited");
    }

    [Test, Description("A ship can be recruited at a settlement with water beside it.")]
    public async Task ShouldAllowAShipBesideWaterAsync()
    {
        int settlementId = await SeedSettlementAsync();
        await MakeTheSettlerAShipAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            CampaignMap eastTile = await context.CampaignMaps.SingleAsync(t => t.GameId == _gameId && t.CampaignMapId == _eastTileId);
            eastTile.BiomeTypeId = BiomeType.Ocean;
            await context.SaveChangesAsync();
        }

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    [TestCase(RiverWidth.Large, true, Description = "A Large river carries ships, so a settlement on one can recruit them.")]
    [TestCase(RiverWidth.Medium, false, Description = "A Medium river is too small to sail, so it gives a ship no way out.")]
    public async Task ShouldJudgeAShipOnARiverByItsWidthAsync(RiverWidth width, bool isAllowed)
    {
        int settlementId = await SeedSettlementAsync();
        await MakeTheSettlerAShipAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            List<CampaignMap> riverTiles = await context.CampaignMaps
                .Where(t => t.GameId == _gameId && (t.CampaignMapId == _tileId || t.CampaignMapId == _southTileId))
                .ToListAsync();

            foreach (CampaignMap tile in riverTiles)
            {
                tile.EastRiver = width;
            }

            await context.SaveChangesAsync();
        }

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.HasSucceeded, Is.EqualTo(isAllowed), () => string.Join("; ", result.Errors));
    }

    [Test, Description("Nothing is recruited onto a tile being fought over, because a Unit cannot yet join a Battle already under way.")]
    public async Task ShouldRefuseWhileABattleIsUnderWayAsync()
    {
        int settlementId = await SeedSettlementAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Battles.Add(new Battle
            {
                GameId = _gameId,
                CampaignMapTileId = _tileId,
                CommencedAtRoundNumber = _ROUND_NUMBER,
                OriginalTileStatus = TileOwnershipStatus.Unclaimed
            });

            await context.SaveChangesAsync();
        }

        await AssertRefusedAsync(settlementId, _TROOPS, "A battle is under way");
    }

    [TestCase(true, false, Description = "A spotted enemy on the tile stops recruiting, because two Forces that can see each other cannot share a tile without fighting.")]
    [TestCase(false, true, Description = "An enemy the player has not spotted does not, because refusing would give away that it is there.")]
    public async Task ShouldOnlyRefuseForAnEnemyThePlayerHasSpottedAsync(bool isSpotted, bool isAllowed)
    {
        int settlementId = await SeedSettlementAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var enemy = new UnitInstance
            {
                GameId = _gameId,
                PlayerId = _otherPlayerId,
                PopulationAssetId = _civiliansAssetId,
                NationalityPlayerId = _otherPlayerId,
                CampaignMapTileId = _tileId,
                UnitTemplateId = _settlerTemplateId,
                InitialStrength = _TROOPS,
                HealthyCount = _TROOPS
            };

            context.UnitInstances.Add(enemy);
            await context.SaveChangesAsync();

            if (isSpotted)
            {
                context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _gameId, PlayerId = _playerId, UnitInstanceId = enemy.Id, SpottedAtRound = _ROUND_NUMBER });
                await context.SaveChangesAsync();
            }
        }

        ServiceResultBase result = await HandleAsync(settlementId);

        Assert.That(result.HasSucceeded, Is.EqualTo(isAllowed), () => string.Join("; ", result.Errors));
    }

    [TestCase(10, 49, 10, true, Description = "A tier within its officer's limit is still legal when the one above is not.")]
    [TestCase(10, 49, 50, false, Description = "A tier larger than its officer can lead cannot be recruited.")]
    [TestCase(9, 220, 50, false, Description = "Nor can a tier made of formations that are themselves too large.")]
    public async Task ShouldRefuseAFormationLargerThanItsOfficerCanLeadAsync(int firstRankMaximum, int secondRankMaximum, int troops, bool isAllowed)
    {
        int settlementId = await SeedSettlementAsync();
        await CommissionTheSettlerAsync(rankMaxSoldiers: [firstRankMaximum, secondRankMaximum]);

        ServiceResultBase result = await HandleAsync(settlementId, troops);

        Assert.That(result.HasSucceeded, Is.EqualTo(isAllowed), () => string.Join("; ", result.Errors));
    }

    [Test, Description("A size too large for an int is refused rather than wrapping round to one that looks legal.")]
    public async Task ShouldNotWrapAnOversizedFormationAsync()
    {
        int settlementId = await SeedSettlementAsync();
        await CommissionTheSettlerAsync(firstMultiplier: 100_000, secondMultiplier: 100_000);

        await AssertRefusedAsync(settlementId, troops: 1_410_065_408, "can only be recruited at these sizes");
    }

    [Test, Description("Recruiting a Command creates each Unit asked for, the same template twice included, all in one Command on the settlement's tile.")]
    public async Task ShouldCreateACommandHoldingEveryUnitAsync()
    {
        int settlementId = await SeedSettlementAsync();

        ServiceResultBase result = await HandleCommandAsync(settlementId, _TROOPS, 50, 50);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created), () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Command command = await context.Commands.AsNoTracking().Include(c => c.Units).SingleAsync(c => c.GameId == _gameId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(command.OwnerPlayerId, Is.EqualTo(_playerId));
            Assert.That(command.CampaignMapTileId, Is.EqualTo(_tileId));
            Assert.That(command.Units.Select(unit => unit.HealthyCount), Is.EquivalentTo(new[] { _TROOPS, 50, 50 }));
            Assert.That(command.Units.Select(unit => unit.CampaignMapTileId), Has.All.EqualTo(_tileId));
            Assert.That(command.Units.Select(unit => unit.HomeSettlementId), Has.All.EqualTo(settlementId));
        }
    }

    [Test, Description("One Unit refused refuses the whole Command, so the player is never left with half of what they asked for.")]
    public async Task ShouldRecruitNoneOfACommandWhenOneUnitIsRefusedAsync()
    {
        int settlementId = await SeedSettlementAsync();

        ServiceResultBase result = await HandleCommandAsync(settlementId, _TROOPS, 30);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(result.Errors, Has.All.StartsWith("Settler: "), "The refusal names the Unit at fault.");
            Assert.That(await context.UnitInstances.AnyAsync(u => u.HomeSettlementId == settlementId), Is.False);
            Assert.That(await context.Commands.AnyAsync(c => c.GameId == _gameId), Is.False);
        }
    }

    [Test, Description("A Command of land Units and ships is refused whole, because it could barely move.")]
    public async Task ShouldRefuseACommandOfMixedMovementDomainsAsync()
    {
        int settlementId = await SeedSettlementAsync();
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int scoutTemplateId = await context.UnitTemplates.Where(t => t.Code == "SCOUT").Select(t => t.Id).SingleAsync();
        await context.CompiledUnitTemplates
            .Where(c => c.UnitTemplateId == scoutTemplateId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.MovementDomain, DomainType.Water));

        var handler = new CreateCommandHandler(NullLogger<CreateCommandHandler>.Instance, BuildRecruitmentService());
        UnitToRecruit[] units = [new UnitToRecruit(_settlerTemplateId, _TROOPS), new UnitToRecruit(scoutTemplateId, _TROOPS)];

        ServiceResultBase result = await handler.Handle(new CreateCommandRequest(_gameId, _playerId, settlementId, units), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Errors, Is.EqualTo(new[] { CommandDomainRules.REFUSAL }));
            Assert.That(await context.UnitInstances.AnyAsync(u => u.HomeSettlementId == settlementId), Is.False);
        }
    }

    [Test, Description("A Command with nobody in it is refused, because nothing could ever select or remove it.")]
    public async Task ShouldRefuseAnEmptyCommandAsync()
    {
        int settlementId = await SeedSettlementAsync();

        ServiceResultBase result = await HandleCommandAsync(settlementId);

        Assert.That(result.Errors, Does.Contain("A command needs at least one unit."));
    }

    [Test, Description("A Command over the request limit is refused, so one request cannot create an unbounded number of Units.")]
    public async Task ShouldRefuseACommandOverTheRequestLimitAsync()
    {
        int settlementId = await SeedSettlementAsync();
        int[] troops = [.. Enumerable.Repeat(_TROOPS, CreateCommandRequestValidator.MAX_UNITS + 1)];

        ServiceResultBase result = await HandleCommandAsync(settlementId, troops);

        Assert.That(result.Errors, Has.Some.Contains("at most"));
    }

    private async Task AssertRefusedAsync(int settlementId, int troops, string reason)
    {
        ServiceResultBase result = await HandleAsync(settlementId, troops);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join("; ", result.Errors), Does.Contain(reason));
            Assert.That(await context.UnitInstances.AnyAsync(u => u.HomeSettlementId == settlementId), Is.False);
        }
    }

    private Task<ServiceResultBase> HandleAsync(int settlementId, int troops = _TROOPS)
    {
        var handler = new CreateUnitHandler(NullLogger<CreateUnitHandler>.Instance, BuildRecruitmentService());

        return handler.Handle(new CreateUnitRequest(_gameId, _playerId, settlementId, _settlerTemplateId, troops), CancellationToken.None);
    }

    private Task<ServiceResultBase> HandleCommandAsync(int settlementId, params int[] troops)
    {
        var handler = new CreateCommandHandler(NullLogger<CreateCommandHandler>.Instance, BuildRecruitmentService());
        UnitToRecruit[] units = [.. troops.Select(unitTroops => new UnitToRecruit(_settlerTemplateId, unitTroops))];

        return handler.Handle(new CreateCommandRequest(_gameId, _playerId, settlementId, units), CancellationToken.None);
    }

    private SettlementRecruitmentService BuildRecruitmentService()
    {
        return new SettlementRecruitmentService(
            NullLogger<SettlementRecruitmentService>.Instance,
            _mediator,
            DbFactory,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService),
            new SightDataReader(),
            new SpottedForceReader(),
            new ForceLifecycleWriter(
                NullLogger<ForceLifecycleWriter>.Instance,
                new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory),
                new AssetBankProvisioningService(
                    NullLogger<AssetBankProvisioningService>.Instance,
                    new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance))));
    }

    private void ItIsTheTurnOf(int playerId)
    {
        _campaignTurnService
            .GetCurrentCampaignTurnAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn
            {
                PlayerId = playerId,
                PlayerTurnId = _playerTurnId,
                CurrentRoundNumber = _ROUND_NUMBER,
                FactionName = "Us"
            }));
    }

    private async Task<int> SeedSettlementAsync(int? ownerPlayerId = null, SettlementTier tier = SettlementTier.Village, bool isComplete = true)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var structure = new Structure
        {
            Code = "test-settlement",
            Name = "Settlement",
            RecordTypeId = (int)Domain.Enums.RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 1_000,
            SightRange = 1,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "test.png",
            FullImagePath = "test.png"
        };

        context.Structures.Add(structure);
        await context.SaveChangesAsync();

        var structureInstance = new StructureInstance
        {
            GameId = _gameId,
            CampaignMapTileId = _tileId,
            StructureId = structure.Id,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = ownerPlayerId ?? _playerId,
            CreatedOnTurnId = _playerTurnId,
            CompletedOnTurnId = isComplete ? _playerTurnId : null
        };

        context.StructureInstances.Add(structureInstance);
        await context.SaveChangesAsync();

        var settlement = new Settlement
        {
            GameId = _gameId,
            StructureInstanceId = structureInstance.Id,
            FoundingPlayerId = ownerPlayerId ?? _playerId,
            Name = tier == SettlementTier.Camp ? null : "Ravenhold",
            Tier = tier,
            FoundedOnRoundNumber = _ROUND_NUMBER,
            FoundedOnTurnId = _playerTurnId
        };

        context.Settlements.Add(settlement);
        await context.SaveChangesAsync();

        return settlement.Id;
    }

    /// <summary>Gives the settler a commissioned organisation laid out by default as formations of 10, 50 and 100, of which the player may field the first two.</summary>
    /// <param name="rankMaxSoldiers">The most troops each rank may lead, lowest first. No limits when omitted.</param>
    private async Task CommissionTheSettlerAsync(int?[]? rankMaxSoldiers = null, int firstMultiplier = 10, int secondMultiplier = 5)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var tag = await context.CompiledUnitTemplates.Where(c => c.UnitTemplateId == _settlerTemplateId).Select(c => c.OrganisationTag!).SingleAsync();
        tag.LeadershipModel = LeadershipModel.Commissioned;
        tag.UnledBaseSize = null;
        tag.UnledDefaultSize = null;
        tag.UnledMaxSize = null;
        await context.SaveChangesAsync();

        _mediator
            .Send(new GetOrganisationStructureRequest(_playerId, tag.Id), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OrganisationStructureView>.Succeed(new OrganisationStructureView
            {
                TagId = tag.Id,
                TagCode = tag.Code,
                TagDisplayName = tag.DisplayName,
                MaxTiers = 2,
                RankTitles = [],
                RankMaxSoldiers = rankMaxSoldiers ?? [],
                IsDefault = true,
                Tiers =
                [
                    new OrganisationTierView { TierIndex = 1, Name = "Company", NamePlural = null, Multiplier = firstMultiplier },
                    new OrganisationTierView { TierIndex = 2, Name = "Platoon", NamePlural = null, Multiplier = secondMultiplier },
                    new OrganisationTierView { TierIndex = 3, Name = "Battalion", NamePlural = null, Multiplier = 2 }
                ]
            }));
    }

    private async Task MakeTheSettlerAShipAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.CompiledUnitTemplates
            .Where(c => c.UnitTemplateId == _settlerTemplateId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.MovementDomain, DomainType.Water));
    }
}
