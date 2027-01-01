using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Tests for <see cref="ForceActionContextBuilder"/> — the one part of the context-action pipeline that reads the database.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately on the in-memory tier. <see cref="CompiledUnitTemplate"/> owns EF complex types (<c>Attack</c>/<c>Resistance</c>) which the
/// in-memory provider cannot materialise, but this builder only ever projects <b>scalar</b> columns off that entity and never touches those
/// two — so, per <c>testing.md</c>'s "a query that never pulls in the owning entity is unaffected", it stays on the lighter tier. If a future
/// change makes the builder read a damage profile, these tests will start failing in the query shaper and must move to
/// <see cref="SqlServerTestBase"/>.
/// </para>
/// </remarks>
[TestFixture]
internal class ForceActionContextBuilderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _TILE_ID = 112;
    private const int _OTHER_TILE_ID = 113;
    private const int _WATER_TILE_ID = 114;
    private const int _MOUNTAIN_TILE_ID = 115;
    private const int _UNLED_TEMPLATE_ID = 1;
    private const int _UNTAGGED_TEMPLATE_ID = 7;
    private const int _ORGANISATION_TAG_ID = 9;
    private const long _CAMPAIGN_MOVEMENT_POINTS = 1_000;

    /// <summary>Three Turns' food per individual, as the seeded body grants.</summary>
    private const long _CARRYING_CAPACITY_PER_INDIVIDUAL = 3_000;

    private IMediator _mediator = null!;
    private IContactReachReader _contactReachReader = null!;
    private ForceActionContextBuilder _builder = null!;

    [SetUp]
    public async Task SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _contactReachReader = Substitute.For<IContactReachReader>();
        GivenPlayersInReach(new Dictionary<int, IReadOnlySet<int>>());

        // The real reader rather than a substitute: it is ordinary EF, so the in-memory provider serves it, and the alternative would leave nothing
        // asserting that the builder actually puts a tile's takeable resources on the context.
        _builder = new ForceActionContextBuilder(
            DbFactory,
            new TakeableMapResourceReader(NullLogger<TakeableMapResourceReader>.Instance),
            new ForceCarryingCapacityReader(new PlayerCarryingCapacityReader()),
            new TileAssetReader(),
            new SpottedForceReader(),
            new PlayerRelationshipReader(),
            _contactReachReader,
            _mediator);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        // The unled settler organisation from the ticket.
        context.Tags.Add(new Tag
        {
            Id = _ORGANISATION_TAG_ID,
            Code = OrganisationTagCodes.SETTLER,
            DisplayName = "Settler",
            TagType = TagType.MilitaryOrganisationalGroup,
            LeadershipModel = LeadershipModel.Unled,
            UnledBaseSize = 25,
            UnledDefaultSize = 100,
            UnledMaxSize = 200
        });

        AddTemplate(context, _UNLED_TEMPLATE_ID, "Settler", _ORGANISATION_TAG_ID, "found-settlement", "found-camp");
        AddTemplate(context, _UNTAGGED_TEMPLATE_ID, "Scout", organisationTagId: null);

        AddTiles(context);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Adds the handful of tiles the Forces stand on, plus the biomes and geographies they draw on.
    /// </summary>
    /// <remarks>
    /// Real tiles are needed now that the builder projects the tile's water flag and geography off the Force's <c>CampaignMap</c> navigation — a
    /// Force pointing at a tile row that does not exist is a shape the game can never produce, and leaving it that way here would only test the
    /// provider's tolerance for it. Costs and flags are copied from the seeded catalogue.
    /// </remarks>
    private static void AddTiles(AscendantEmpireContext context)
    {
        var flat = new CampaignGeography
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Name = "Flat",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        var mountainous = new CampaignGeography
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Mountainous,
            Name = "Mountainous",
            MovementCost = CampaignGeography.IMPASSABLE_MOVEMENT_COST,
            IsWater = false,
            IsTraversable = false,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        var grassland = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Grassland,
            Name = "Grassland",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorHtmlColor = "#7cb342"
        };

        var ocean = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Ocean,
            Name = "Ocean",
            MovementCost = 1m,
            IsWater = true,
            IsTraversable = true,
            MapEditorHtmlColor = "#1565c0"
        };

        context.CampaignGeographies.AddRange(flat, mountainous);
        context.CampaignBiomes.AddRange(grassland, ocean);

        AddTile(_TILE_ID, xCoord: 1, flat, grassland);
        AddTile(_OTHER_TILE_ID, xCoord: 2, flat, grassland);
        AddTile(_WATER_TILE_ID, xCoord: 3, flat, ocean);
        AddTile(_MOUNTAIN_TILE_ID, xCoord: 4, mountainous, grassland);

        void AddTile(int tileId, int xCoord, CampaignGeography geography, CampaignBiome biome)
        {
            context.CampaignMaps.Add(new CampaignMap
            {
                CampaignMapId = tileId,
                GameId = _GAME_ID,
                XCoord = xCoord,
                YCoord = 1,
                BiomeTypeId = biome.BiomeTypeId,
                CampaignMapGeographyTypeId = geography.CampaignMapGeographyTypeId,
                Biome = biome,
                Geography = geography,
                Game = null!,
                FirstVisitor = null,
                LastVisitor = null,
                OwnedBy = null
            });
        }
    }

    /// <summary>Adds a template plus the compiled snapshot every runtime read goes through, optionally granting capabilities.</summary>
    private static void AddTemplate(
        AscendantEmpireContext context,
        int templateId,
        string displayName,
        int? organisationTagId,
        params string[] capabilityTagCodes)
    {
        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = templateId,
            DisplayName = displayName,
            MapImagePath = $"{displayName.ToLowerInvariant()}.png",
            BodyComponentId = 1
        });

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = templateId,
            DisplayName = displayName,
            MapImagePath = $"{displayName.ToLowerInvariant()}.png",
            BodyComponentId = 1,
            CampaignMovementPoints = _CAMPAIGN_MOVEMENT_POINTS,
            CarryingCapacity = _CARRYING_CAPACITY_PER_INDIVIDUAL,
            OrganisationTagId = organisationTagId,
            Capabilities = [.. capabilityTagCodes.Select(code => new CompiledUnitTemplateCapability
            {
                TagCode = code,
                DisplayName = code
            })]
        });
    }

    /// <summary>Adds a Force, defaulting to the player's own full-strength, unmoved settler on the shared tile.</summary>
    private static async Task AddForceAsync(
        AscendantEmpireContext context,
        int unitInstanceId,
        int playerId = _PLAYER_ID,
        int campaignMapTileId = _TILE_ID,
        int unitTemplateId = _UNLED_TEMPLATE_ID,
        int healthyCount = 100,
        int injuredCount = 0,
        long campaignMovementRemaining = _CAMPAIGN_MOVEMENT_POINTS,
        string? name = null,
        int? battleId = null,
        int? buildingStructureInstanceId = null,
        int? commandId = null,
        int? initialStrength = null)
    {
        UnitInstance unit = new()
        {
            Id = unitInstanceId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = campaignMapTileId,
            BattleId = battleId,
            UnitTemplateId = unitTemplateId,
            Name = name,
            InitialStrength = initialStrength ?? healthyCount + injuredCount,
            HealthyCount = healthyCount,
            InjuredCount = injuredCount,
            CampaignMovementRemaining = campaignMovementRemaining,
            BuildingStructureInstanceId = buildingStructureInstanceId
        };

        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Builds for a selection of one and unwraps it, since most of what this builder does is per-Force and reads better without the collection.
    /// </summary>
    private async Task<ForceActionContext?> BuildSingleAsync(int forceId)
    {
        IReadOnlyCollection<ForceActionContext>? contexts = await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [forceId], CancellationToken.None);

        return contexts?.SingleOrDefault();
    }

    [Test, Description("The force and its organisation tag are flattened off the snapshot, so no EF entity reaches the pure rule layer.")]
    public async Task ShouldFlattenTheForceAndItsOrganisationTagWhenTheForceIsLoadedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.UnitInstanceId, Is.EqualTo(5));
            Assert.That(result.SelectedForce.TotalStrength, Is.EqualTo(100));
            Assert.That(result.SelectedForce.CampaignMovementPoints, Is.EqualTo(_CAMPAIGN_MOVEMENT_POINTS),
                "The per-turn allowance should come off the compiled snapshot.");
            Assert.That(result.SelectedForce.HasFullMovement, Is.True);
            Assert.That(result.SelectedForce.Organisation, Is.Not.Null);
            Assert.That(result.SelectedForce.Organisation!.IsUnled, Is.True);
            Assert.That(result.SelectedForce.Organisation.UnledBaseSize, Is.EqualTo(25));
        }
    }

    [Test, Description("The split rules need to know which Command a Unit is in and its full size, not only the troops it has left.")]
    public async Task ShouldCarryTheCommandAndInitialStrengthAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Commands.Add(new Command { Id = 30, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID });
            await AddForceAsync(context, unitInstanceId: 5, commandId: 30, initialStrength: 200);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.CommandId, Is.EqualTo(30));
            Assert.That(result.SelectedForce.InitialStrength, Is.EqualTo(200));
        }
    }

    [Test, Description("A split can cut any Unit of the Command and needs officers to lead the parts, so every comrade's tier sizes are read, and the limits of the Command's own officers.")]
    public async Task ShouldReadTheTierSizesAndOfficersOfTheSelectedCommandAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            Tag tag = await context.Tags.SingleAsync(t => t.Id == _ORGANISATION_TAG_ID);
            tag.LeadershipModel = LeadershipModel.Commissioned;
            context.Commands.Add(new Command { Id = 30, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _TILE_ID });
            await AddForceAsync(context, unitInstanceId: 5, commandId: 30);
            await AddForceAsync(context, unitInstanceId: 6, commandId: 30);
            await AddForceAsync(context, unitInstanceId: 7);

            var commander = new CommandOfficer { CommandId = 30, Level = 2 };
            context.CommandOfficers.AddRange(commander, new CommandOfficer { CommandId = 30, Level = 1, SuperiorOfficer = commander }, new CommandOfficer { CommandId = TestUnits.OwnCommandIdOf(7), Level = 3 });
            context.PlayerOfficerRanks.Add(new PlayerOfficerRank { PlayerId = _PLAYER_ID, Level = 2, Title = "Captain", MaxSoldiers = 150, InUse = false });
            await context.SaveChangesAsync();
        }

        _mediator
            .Send(new GetOrganisationStructureRequest(_PLAYER_ID, _ORGANISATION_TAG_ID), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OrganisationStructureView>.Succeed(new OrganisationStructureView
            {
                TagId = _ORGANISATION_TAG_ID,
                TagCode = "infantry",
                TagDisplayName = "Infantry",
                MaxTiers = 2,
                RankTitles = [],
                RankMaxSoldiers = [],
                IsDefault = true,
                Tiers =
                [
                    new OrganisationTierView { TierIndex = 1, Name = "Company", NamePlural = null, Multiplier = 10 },
                    new OrganisationTierView { TierIndex = 2, Name = "Platoon", NamePlural = null, Multiplier = 5 }
                ]
            }));

        ForceActionContext? result = await BuildSingleAsync(5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.Organisation!.TierSizes, Is.EqualTo(new[] { 10, 50 }));
            Assert.That(result.OtherForcesOnTile.Single(force => force.UnitInstanceId == 6).Organisation!.TierSizes, Is.EqualTo(new[] { 10, 50 }));
            Assert.That(
                result.CommandOfficers,
                Is.EquivalentTo(new[] { new ForceActionOfficer(IsCommander: true, MaxSoldiers: 150), new ForceActionOfficer(IsCommander: false, MaxSoldiers: 44) }),
                "A rank no longer in use keeps its limit, and one never saved has the default.");
        }
    }

    [Test, Description("An unled Unit has no tiers, so nothing is read for it.")]
    public async Task ShouldNotReadAnOrganisationForAnUnledUnitAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
        }

        await BuildSingleAsync(5);

        Assert.That(_mediator.ReceivedCalls(), Is.Empty);
    }

    [Test, Description("A builder carries the name of what it is building and a free Force carries none, which is what the service blocks every action on.")]
    public async Task ShouldCarryTheNameOfWhatABuilderIsBuildingAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Structures.Add(new Domain.Entities.Structures.Structure
            {
                Id = 30,
                Code = "village",
                Name = "Village",
                RecordTypeId = (int)Domain.Enums.RecordType.Structure,
                RequiresSlotType = Domain.Enums.Structures.TileSlotType.Primary,
                AllowedPositions = Domain.Enums.Structures.PositionOnTile.WholeTile,
                CanBeBuiltOnCampaignMap = true,
                CanBeBuiltOnBattleMap = false,
                DualMapBuildTrigger = false,
                BuildPointsRequired = 1_000,
                SightRange = 1,
                SightDirection = DetectionDirection.FullRadius,
                Asserts = Domain.Enums.Structures.StructureAssertion.Owned,
                MapImagePath = "village.png",
                FullImagePath = "village.png"
            });

            context.StructureInstances.Add(new StructureInstance
            {
                Id = 40,
                GameId = _GAME_ID,
                CampaignMapTileId = _TILE_ID,
                StructureId = 30,
                SlotType = Domain.Enums.Structures.TileSlotType.Primary,
                Position = Domain.Enums.Structures.PositionOnTile.WholeTile,
                OwnedByPlayerId = _PLAYER_ID,
                CreatedOnTurnId = 1
            });

            await context.SaveChangesAsync();

            await AddForceAsync(context, unitInstanceId: 5, buildingStructureInstanceId: 40);
            await AddForceAsync(context, unitInstanceId: 6);
        }

        IReadOnlyCollection<ForceActionContext>? result = await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 6], CancellationToken.None);

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            ForceActionForce builder = result!.Single(context => context.SelectedForce.UnitInstanceId == 5).SelectedForce;
            ForceActionForce free = result!.Single(context => context.SelectedForce.UnitInstanceId == 6).SelectedForce;

            Assert.That(builder.BuildingStructureName, Is.EqualTo("Village"));
            Assert.That(builder.BuildingStructureCode, Is.EqualTo("village"));
            Assert.That(builder.IsBuilding, Is.True);
            Assert.That(free.BuildingStructureName, Is.Null);
            Assert.That(free.BuildingStructureCode, Is.Null);
            Assert.That(free.IsBuilding, Is.False);
        }
    }

    [Test, Description("A Force on a battle map tile is in battle and one without is not, which is what shows or hides its Battle button.")]
    public async Task ShouldReportWhetherEachForceIsInBattleAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, battleId: 42);
            await AddForceAsync(context, unitInstanceId: 6);
        }

        IReadOnlyCollection<ForceActionContext>? result = await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 6], CancellationToken.None);

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.Single(context => context.SelectedForce.UnitInstanceId == 5).SelectedForce.IsInBattle, Is.True);
            Assert.That(result!.Single(context => context.SelectedForce.UnitInstanceId == 6).SelectedForce.IsInBattle, Is.False);
        }
    }

    [TestCase(false, Description = "An enemy the Player has not spotted is left out, or the toolbar would give it away.")]
    [TestCase(true, Description = "A spotted enemy sharing the tile is reported, which is what offers Initiate Battle.")]
    public async Task ShouldReportAnEnemyOnTheTileOnlyOnceSpottedAsync(bool isSpotted)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6, playerId: _OTHER_PLAYER_ID);

            if (isSpotted)
            {
                context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = _PLAYER_ID, CommandId = TestUnits.OwnCommandIdOf(6), SpottedAtRound = 1 });
                await context.SaveChangesAsync();
            }
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result?.HasSpottedEnemyOnTile, Is.EqualTo(isSpotted));
    }

    [Test, Description("A spotted enemy on another tile is not one this Force can attack where it stands.")]
    public async Task ShouldNotReportASpottedEnemyOnAnotherTileAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6, playerId: _OTHER_PLAYER_ID, campaignMapTileId: _OTHER_TILE_ID);

            context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = _PLAYER_ID, CommandId = TestUnits.OwnCommandIdOf(6), SpottedAtRound = 1 });
            await context.SaveChangesAsync();
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result?.HasSpottedEnemyOnTile, Is.False);
    }

    [TestCase(null, true, Description = "An open battle holds the tile.")]
    [TestCase(2, false, Description = "A concluded battle leaves the tile free for another.")]
    public async Task ShouldReportWhetherABattleIsUnderWayOnTheTileAsync(int? concludedAtRoundNumber, bool expected)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);

            context.Battles.Add(new Battle
            {
                GameId = _GAME_ID,
                CampaignMapTileId = _TILE_ID,
                CommencedAtRoundNumber = 1,
                ConcludedAtRoundNumber = concludedAtRoundNumber,
                OriginalTileStatus = TileOwnershipStatus.Unclaimed,
                RowVersion = []
            });

            await context.SaveChangesAsync();
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result?.IsBattleUnderWayOnTile, Is.EqualTo(expected));
    }

    [Test, Description("Each Force is judged from its own tile, so one standing apart from a stranger is not offered Make Contact because another is beside them.")]
    public async Task ShouldReportWhetherAnUnmetPeopleIsInReachOfEachForcesTileAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6, campaignMapTileId: _OTHER_TILE_ID);
        }

        GivenPlayersInReach(new Dictionary<int, IReadOnlySet<int>> { [_OTHER_TILE_ID] = new HashSet<int> { _OTHER_PLAYER_ID } });

        IReadOnlyCollection<ForceActionContext>? result = await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 6], CancellationToken.None);

        Assert.That(result?.Select(context => context.CanMakeContact), Is.EqualTo(new[] { false, true }));
    }

    private void GivenPlayersInReach(IReadOnlyDictionary<int, IReadOnlySet<int>> playersInReachByTileId)
    {
        _contactReachReader
            .GetPlayersInReachAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, _PLAYER_ID, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns(playersInReachByTileId);
    }

    [Test, Description("An action gated on a piece of equipment can only be judged if the template's capabilities reach the rule layer at all.")]
    public async Task ShouldFlattenTheTemplatesCapabilitiesWhenTheForceIsLoadedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.CapabilityTagCodes, Is.EquivalentTo(["found-settlement", "found-camp"]));
            Assert.That(result.SelectedForce.HasCapability("found-camp"), Is.True);
            Assert.That(result.SelectedForce.HasCapability("hunting"), Is.False,
                "A capability the template does not grant must not be reported, however many others it has.");
        }
    }

    [Test, Description("A template granting nothing must arrive as an empty collection, so a strategy can ask about a capability without null-checking first.")]
    public async Task ShouldReportNoCapabilitiesWhenTheTemplateGrantsNoneAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, unitTemplateId: _UNTAGGED_TEMPLATE_ID);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.CapabilityTagCodes, Is.Empty);
            Assert.That(result.SelectedForce.HasCapability("found-camp"), Is.False);
        }
    }

    [Test, Description("Terrain rules are judged against the tile the Force is standing on, so its water flag, traversability and geography name have to be projected onto the Force.")]
    public async Task ShouldFlattenTheTilesTerrainWhenTheForceIsLoadedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6, campaignMapTileId: _WATER_TILE_ID);
            await AddForceAsync(context, unitInstanceId: 7, campaignMapTileId: _MOUNTAIN_TILE_ID);
        }

        ForceActionContext? onLand = await BuildSingleAsync(5);
        ForceActionContext? onWater = await BuildSingleAsync(6);
        ForceActionContext? onMountain = await BuildSingleAsync(7);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(onLand!.SelectedForce.TileIsWater, Is.False);
            Assert.That(onLand.SelectedForce.TileGeographyIsTraversable, Is.True);
            Assert.That(onLand.SelectedForce.TileGeographyName, Is.EqualTo("Flat"));

            Assert.That(onWater!.SelectedForce.TileIsWater, Is.True,
                "The flag comes off the biome, so an ocean tile over flat geography still counts as water.");
            Assert.That(onWater.SelectedForce.TileGeographyName, Is.EqualTo("Flat"));

            Assert.That(onMountain!.SelectedForce.TileIsWater, Is.False);
            Assert.That(onMountain.SelectedForce.TileGeographyIsTraversable, Is.False,
                "The settling rules read this rather than the geography type, so it has to come off the catalogue row and not be inferred here.");
            Assert.That(onMountain.SelectedForce.TileGeographyName, Is.EqualTo("Mountainous"),
                "The refusal names the terrain, so the display name has to be the catalogue's and not the enum member's.");
        }
    }

    [TestCase(3, "The Northmarch", Description = "The founding rules name the rival whose ground they refuse, once the Player has met them.")]
    [TestCase(null, "An Unknown People", Description = "Naming a rival the Player has not met would introduce them through a tooltip.")]
    public async Task ShouldProjectTheTilesOwnerWhenTheForceIsLoadedAsync(int? firstContactRound, string expectedOwnerName)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Players.Add(new Player
            {
                Id = _OTHER_PLAYER_ID,
                GameId = _GAME_ID,
                RulerTitle = "King",
                RulerName = "Aldric",
                FactionName = "The Northmarch",
                RulerPortraitPath = string.Empty,
                PeopleName = "Northmen",
                Demonym = "Northern",
                Language = "Common"
            });

            context.PlayerRelationships.Add(new PlayerRelationship { GameId = _GAME_ID, PlayerId = _PLAYER_ID, OtherPlayerId = _OTHER_PLAYER_ID, FirstContactRound = firstContactRound });

            CampaignMap ownedTile = await context.CampaignMaps.SingleAsync(t => t.CampaignMapId == _OTHER_TILE_ID);
            ownedTile.OwnedByPlayerId = _OTHER_PLAYER_ID;
            await context.SaveChangesAsync();

            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6, campaignMapTileId: _OTHER_TILE_ID);
        }

        ForceActionContext? onUnowned = await BuildSingleAsync(5);
        ForceActionContext? onOwned = await BuildSingleAsync(6);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(onUnowned!.SelectedForce.TileOwnedByPlayerId, Is.Null);
            Assert.That(onUnowned.SelectedForce.TileOwnerFactionName, Is.Null);
            Assert.That(onOwned!.SelectedForce.TileOwnedByPlayerId, Is.EqualTo(_OTHER_PLAYER_ID));
            Assert.That(onOwned.SelectedForce.TileOwnerFactionName, Is.EqualTo(expectedOwnerName));
        }
    }

    [Test, Description("An unnamed force falls back to its template's name, so player-facing reasons never show a blank.")]
    public async Task ShouldFallBackToTheTemplateNameWhenTheForceIsUnnamedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, name: null);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result!.SelectedForce.DisplayName, Is.EqualTo("Settler"));
    }

    [Test, Description("The template-name fallback must not override a name the player has actually set.")]
    public async Task ShouldUseTheForcesOwnNameWhenItHasOneAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, name: "First Wagon Train");
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result!.SelectedForce.DisplayName, Is.EqualTo("First Wagon Train"));
    }

    [Test, Description("A template with no organisation tag yields a null organisation, so strategies hide rather than the query failing.")]
    public async Task ShouldLeaveOrganisationNullWhenTheTemplateHasNoOrganisationTagAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 6, unitTemplateId: _UNTAGGED_TEMPLATE_ID, healthyCount: 1);
        }

        ForceActionContext? result = await BuildSingleAsync(6);

        Assert.That(result!.SelectedForce.Organisation, Is.Null);
    }

    [Test, Description("Friendly forces on the tile are gathered, excluding the selection itself so it cannot be mistaken for a partner.")]
    public async Task ShouldGatherTheOwnersOtherForcesWhenTheyShareTheTileAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6, unitTemplateId: _UNTAGGED_TEMPLATE_ID, healthyCount: 1);
            await AddForceAsync(context, unitInstanceId: 7, campaignMapTileId: _OTHER_TILE_ID);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result!.OtherForcesOnTile.Select(t => t.UnitInstanceId), Is.EquivalentTo([6]),
            "Only the player's other forces on the same tile should be gathered.");
    }

    [Test, Description("Enemy forces stay excluded, since gathering them would leak what the vision rules are meant to withhold.")]
    public async Task ShouldExcludeForcesWhenTheyBelongToAnotherPlayerAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 8, playerId: _OTHER_PLAYER_ID);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result!.OtherForcesOnTile, Is.Empty);
    }

    [Test, Description("A force with no soldiers left is excluded, so the player cannot act through a formation that no longer exists.")]
    public async Task ShouldExcludeForcesWhenTheyHaveNoSoldiersLeftAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 9, healthyCount: 0, injuredCount: 0);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result!.OtherForcesOnTile, Is.Empty);
    }

    [Test, Description("Another player's force reports exactly as a missing one, or the response would let ids be probed for.")]
    public async Task ShouldReturnNullWhenTheSelectedForceBelongsToAnotherPlayerAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 8, playerId: _OTHER_PLAYER_ID);
        }

        ForceActionContext? result = await BuildSingleAsync(8);

        Assert.That(result, Is.Null);
    }

    [Test, Description("A force id that matches nothing yields no context, which the service turns into a 404 rather than an empty toolbar.")]
    public async Task ShouldReturnNullWhenTheSelectedForceDoesNotExistAsync()
    {
        ForceActionContext? result = await BuildSingleAsync(999);

        Assert.That(result, Is.Null);
    }

    [Test, Description("The split rule turns on spent movement, so a partly spent force reports its real remaining points.")]
    public async Task ShouldCarrySpentMovementThroughWhenTheForceHasMovedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, campaignMovementRemaining: _CAMPAIGN_MOVEMENT_POINTS / 2);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.CampaignMovementRemaining, Is.EqualTo(500));
            Assert.That(result.SelectedForce.HasFullMovement, Is.False);
        }
    }

    [Test, Description("A selection yields one context per force, ordered by id so the disabled reasons cannot reshuffle between requests.")]
    public async Task ShouldBuildOneContextPerForceInIdOrderWhenSeveralAreSelectedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6);
            await AddForceAsync(context, unitInstanceId: 7);
        }

        // Deliberately passed out of order: the ordering must come from the builder, not from however the client listed the ids.
        IReadOnlyCollection<ForceActionContext>? result =
            await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [7, 5, 6], CancellationToken.None);

        Assert.That(result!.Select(c => c.SelectedForce.UnitInstanceId), Is.EqualTo([5, 6, 7]));
    }

    [Test, Description("Each selected force sees its own tile-mates, including the other selected forces standing beside it.")]
    public async Task ShouldGiveEachSelectedForceItsOwnTileMatesWhenSeveralAreSelectedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6);
            await AddForceAsync(context, unitInstanceId: 7, campaignMapTileId: _OTHER_TILE_ID);
        }

        List<ForceActionContext> result = [.. (await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 6], CancellationToken.None))!];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result[0].OtherForcesOnTile.Select(f => f.UnitInstanceId), Is.EquivalentTo([6]),
                "Being selected alongside a force does not remove it from the tile.");
            Assert.That(result[1].OtherForcesOnTile.Select(f => f.UnitInstanceId), Is.EquivalentTo([5]));
        }
    }

    [Test, Description("Only the tile-mates that are in the selection are marked selected, since Manage Cargo counts cargo across the selection and not the whole tile.")]
    public async Task ShouldMarkOnlySelectedTileMatesAsSelectedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6);
            await AddForceAsync(context, unitInstanceId: 7);
        }

        List<ForceActionContext> result = [.. (await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 6], CancellationToken.None))!];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result[0].OtherForcesOnTile.Select(f => f.UnitInstanceId), Is.EquivalentTo([6, 7]));
            Assert.That(result[0].OtherSelectedForcesOnTile.Select(f => f.UnitInstanceId), Is.EquivalentTo([6]));
            Assert.That(result[1].OtherSelectedForcesOnTile.Select(f => f.UnitInstanceId), Is.EquivalentTo([5]));
        }
    }

    [Test, Description("A selection spanning tiles still resolves, so nothing here has to change if cross-tile selection is ever allowed.")]
    public async Task ShouldResolveEachForcesTileSeparatelyWhenTheSelectionSpansTilesAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 6);
            await AddForceAsync(context, unitInstanceId: 7, campaignMapTileId: _OTHER_TILE_ID);
        }

        List<ForceActionContext> result = [.. (await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 7], CancellationToken.None))!];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result[0].OtherForcesOnTile.Select(f => f.UnitInstanceId), Is.EquivalentTo([6]));
            Assert.That(result[1].OtherForcesOnTile, Is.Empty, "The force alone on its tile should see no tile-mates.");
        }
    }

    [Test, Description("One bad id fails the whole selection, so the toolbar never judges fewer forces than the player has selected.")]
    public async Task ShouldReturnNullWhenOnlyOneForceOfTheSelectionCannotBeLoadedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 8, playerId: _OTHER_PLAYER_ID);
        }

        IReadOnlyCollection<ForceActionContext>? missing =
            await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 999], CancellationToken.None);

        IReadOnlyCollection<ForceActionContext>? foreign =
            await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 8], CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(missing, Is.Null, "A force id that matches nothing should fail the selection.");
            Assert.That(foreign, Is.Null, "Another player's force should fail the selection just as a missing one does.");
        }
    }

    [Test, Description("The same force listed twice is one force, so a repeated id does not read as an incomplete selection.")]
    public async Task ShouldTreatARepeatedForceIdAsOneForceWhenTheSelectionContainsDuplicatesAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
        }

        IReadOnlyCollection<ForceActionContext>? result =
            await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 5], CancellationToken.None);

        Assert.That(result!.Select(c => c.SelectedForce.UnitInstanceId), Is.EqualTo([5]));
    }

    [Test, Description("An empty selection yields no contexts, which the service reports as not-found rather than an empty toolbar.")]
    public async Task ShouldReturnNullWhenNothingIsSelectedAsync()
    {
        IReadOnlyCollection<ForceActionContext>? result = await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [], CancellationToken.None);

        Assert.That(result, Is.Null);
    }

    #region Carrying capacity

    [Test, Description("A Force's budget reaches the context as its design figure times its healthy individuals, which is the figure the cap on taking is computed from.")]
    public async Task ShouldPutTheForcesCarryingCapacityOnTheContextAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10, injuredCount: 4);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.CarryingCapacityRaw, Is.EqualTo(_CARRYING_CAPACITY_PER_INDIVIDUAL * 10), "The wounded carry nothing.");
            Assert.That(result.SelectedForce.CarriedWeightRaw, Is.Zero, "An unladen Force has no hold at all, which weighs the same as an empty one.");
            Assert.That(result.SelectedForce.FreeCarryingCapacityRaw, Is.EqualTo(_CARRYING_CAPACITY_PER_INDIVIDUAL * 10));
        }
    }

    [Test, Description("What a Force is already hauling is weighed through the Asset catalogue and left on the Force, so the cap counts its load rather than only its size.")]
    public async Task ShouldWeighTheForcesLoadThroughTheAssetCatalogueAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddBerryPatchAsync(context, _TILE_ID);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);

            // Two of the Asset, at a weight of one apiece.
            await AddHoldAsync(context, forceId: 5, quantityWhole: 2);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.SelectedForce.CarriedWeightRaw, Is.EqualTo(ScaledAmount.FromWhole(2).RawValue));
            Assert.That(result.SelectedForce.FreeCarryingCapacityRaw, Is.EqualTo((_CARRYING_CAPACITY_PER_INDIVIDUAL * 10) - ScaledAmount.FromWhole(2).RawValue));
        }
    }

    /// <summary>Gives a Force a hold carrying Berries, which only exists once the berry patch's catalogue rows do.</summary>
    private static async Task AddHoldAsync(AscendantEmpireContext context, int forceId, int quantityWhole)
    {
        int assetId = await context.Assets.Select(asset => asset.Id).SingleAsync();

        var bank = new AssetBank
        {
            PlayerId = _PLAYER_ID,
            Kind = AssetBankKind.Unit,
            UnitInstanceId = forceId
        };

        context.AssetBanks.Add(bank);
        await context.SaveChangesAsync();

        context.AssetBankBalances.Add(new AssetBankBalance
        {
            AssetBankId = bank.Id,
            AssetId = assetId,
            Quantity = ScaledAmount.FromWhole(quantityWhole).RawValue
        });

        await context.SaveChangesAsync();
    }

    #endregion

    #region Takeable map resources

    [Test, Description("The tile's takeable MapResources reach the context, which is the only way a strategy — forbidden its own queries — can know there is anything to take.")]
    public async Task ShouldPutTheTilesTakeableResourcesOnTheContextAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddBerryPatchAsync(context, _TILE_ID);
            await AddForceAsync(context, unitInstanceId: 5);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.TakeableMapResourcesOnTile, Has.Exactly(1).Items);
            Assert.That(result.TakeableMapResourcesOnTile.Single().DisplayName, Is.EqualTo("Berry Patch"));
            Assert.That(result.TakeableMapResourcesOnTile.Single().Yields, Has.Exactly(1).Items);
        }
    }

    [Test, Description("A bare tile arrives as an empty collection, so a strategy can count it without null-checking first.")]
    public async Task ShouldReportNoTakeableResourcesOnABareTileAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5);
        }

        ForceActionContext? result = await BuildSingleAsync(5);

        Assert.That(result!.TakeableMapResourcesOnTile, Is.Empty);
    }

    [Test, Description("Each Force gets its own tile's resources, since one read covers the whole selection and a mix-up would offer a Force a patch it is not standing on.")]
    public async Task ShouldGiveEachForceItsOwnTilesResourcesAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddBerryPatchAsync(context, _TILE_ID);
            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 7, campaignMapTileId: _OTHER_TILE_ID);
        }

        List<ForceActionContext> result = [.. (await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 7], CancellationToken.None))!];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result[0].TakeableMapResourcesOnTile, Has.Exactly(1).Items);
            Assert.That(result[1].TakeableMapResourcesOnTile, Is.Empty, "The Force on the bare tile is offered nothing.");
        }
    }

    [Test, Description("A pile lying on the tile reaches the context, so the toolbar can offer an empty Force something to pick up, and the other tile's Force sees none of it.")]
    public async Task ShouldPutTheTilesPilesOnTheContextAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var storageClass = new StorageClass { Code = "larder", DisplayName = "Larder" };
            var metaCategory = new AssetMetaCategory { Code = "Foodstuffs", DisplayName = "Foodstuffs", SortOrder = 1, IconPath = "/icon.png" };
            context.StorageClasses.Add(storageClass);
            context.AssetMetaCategories.Add(metaCategory);
            await context.SaveChangesAsync();

            var asset = new Asset
            {
                Code = "Foodstuffs.PlantFoods.Berries",
                DisplayName = "Berries",
                IconPath = "/icon.png",
                IsGradedAsset = false,
                SortOrder = 1,
                AssetMetaCategoryId = metaCategory.Id,
                StorageClassId = storageClass.Id,
                CarryingWeight = ScaledAmount.FromWhole(1).RawValue
            };

            context.Assets.Add(asset);
            await context.SaveChangesAsync();

            context.TileAssets.Add(new TileAsset { GameId = _GAME_ID, CampaignMapId = _TILE_ID, AssetId = asset.Id, Quantity = ScaledAmount.FromWhole(12).RawValue, DroppedOnRound = 1 });
            await context.SaveChangesAsync();

            await AddForceAsync(context, unitInstanceId: 5);
            await AddForceAsync(context, unitInstanceId: 7, campaignMapTileId: _OTHER_TILE_ID);
        }

        List<ForceActionContext> result = [.. (await _builder.BuildAsync(_GAME_ID, _PLAYER_ID, [5, 7], CancellationToken.None))!];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result[0].TileAssetsOnTile.Single().AssetDisplayName, Is.EqualTo("Berries"));
            Assert.That(result[0].TileAssetsOnTile.Single().QuantityRaw, Is.EqualTo(ScaledAmount.FromWhole(12).RawValue));
            Assert.That(result[1].TileAssetsOnTile, Is.Empty);
        }
    }

    /// <summary>
    /// Puts a discovered berry patch on a tile, with the catalogue rows behind it.
    /// </summary>
    /// <remarks>
    /// The least a patch needs to come back takeable. What makes one takeable or not is <c>TakeableMapResourceReaderTests</c>'s subject; all that is
    /// pinned here is that the builder asks and carries the answer through.
    /// </remarks>
    private static async Task AddBerryPatchAsync(AscendantEmpireContext context, int tileId)
    {
        var storageClass = new StorageClass { Code = "larder", DisplayName = "Larder" };
        context.StorageClasses.Add(storageClass);

        var metaCategory = new AssetMetaCategory { Code = "Foodstuffs", DisplayName = "Foodstuffs", SortOrder = 1, IconPath = "/icon.png" };
        context.AssetMetaCategories.Add(metaCategory);

        var category = new MapResourceCategory { Code = "plant-foods", DisplayName = "Plant Foods", SortOrder = 1 };
        context.MapResourceCategories.Add(category);

        await context.SaveChangesAsync();

        var asset = new Asset
        {
            Code = "Foodstuffs.PlantFoods.Berries",
            DisplayName = "Berries",
            IconPath = "/icon.png",
            IsGradedAsset = false,
            SortOrder = 1,
            AssetMetaCategoryId = metaCategory.Id,
            StorageClassId = storageClass.Id,
            // A foodstuff weighs one. Without a weight the Asset could not be carried at all, which would leave the patch not takeable.
            CarryingWeight = ScaledAmount.FromWhole(1).RawValue
        };

        context.Assets.Add(asset);

        var type = new MapResourceType
        {
            Code = "berries",
            DisplayName = "Berry Patch",
            MapResourceCategoryId = category.Id,
            SortOrder = 1,
            ExtractionMethod = ExtractionMethod.Gather,
            DiscoveryLikelihood = 1m
        };

        context.MapResourceTypes.Add(type);

        await context.SaveChangesAsync();

        context.MapResourceTypeYields.Add(new MapResourceTypeYield
        {
            MapResourceTypeId = type.Id,
            AssetId = asset.Id,
            AmountPerUnit = 1_000,
            IsEnabledByDefault = true
        });

        var instance = new MapResourceInstance
        {
            GameId = _GAME_ID,
            CampaignMapId = tileId,
            MapResourceTypeId = type.Id,
            Slot = MapResourceInstance.MIN_SLOT,
            Quantity = ScaledAmount.FromWhole(500).RawValue,
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);

        await context.SaveChangesAsync();

        context.PlayerKnownMapResources.Add(new PlayerKnownMapResource
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            MapResourceInstanceId = instance.Id,
            DiscoveredOnRound = 1
        });

        await context.SaveChangesAsync();
    }

    #endregion
}
