using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Players.Handlers;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.BackendContracts.Players.GetPlayerStructures;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Players;

/// <summary>
/// Tests for <see cref="GetPlayerStructuresHandler"/>: what it reports about the Settlement standing on each of the Player's Structures.
/// </summary>
/// <remarks>On the in-memory tier: the read is a plain LINQ projection, and the game context it resolves first is substituted.</remarks>
[TestFixture]
internal class GetPlayerStructuresHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _TILE_ID = 100;

    private const int _VILLAGE_INSTANCE_ID = 40;
    private const int _TOWER_INSTANCE_ID = 42;

    private IMediator _mediator = null!;

    [SetUp]
    public void SetUp()
    {
        _mediator = Substitute.For<IMediator>();

        _mediator.Send(Arg.Any<GetGameContextRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<GameContext>>.Succeed([new GameContext
            {
                GameId = _GAME_ID,
                GameName = "Test",
                Players = [new GameContextPlayer { PlayerId = _PLAYER_ID, RulerTitle = "King", RulerName = "Test", FactionName = "Test", RulerLabel = "King Test" }]
            }]));
    }

    [Test, Description("A village reports its own tier and name, the same as the map read does, since both build the one PlayerStructure record.")]
    public async Task ShouldReportTheSettlementsTierAndNameWhenTheStructureIsAVillageAsync()
    {
        await SeedAsync();

        PlayerStructure village = (await HandleAsync()).Single(structure => structure.StructureInstanceId == _VILLAGE_INSTANCE_ID);

        Assert.Multiple(() =>
        {
            Assert.That(village.SettlementTier, Is.EqualTo(SettlementTier.Village));
            Assert.That(village.SettlementName, Is.EqualTo("Ravenhold"));
            Assert.That(village.SettlementId, Is.EqualTo(1));
        });
    }

    [Test, Description("A Structure with no Settlement reports no tier, rather than the enum's default member, which would claim a watch tower is a camp.")]
    public async Task ShouldReportNoTierWhenTheStructureIsNotASettlementAsync()
    {
        await SeedAsync();

        PlayerStructure tower = (await HandleAsync()).Single(structure => structure.StructureInstanceId == _TOWER_INSTANCE_ID);

        Assert.Multiple(() =>
        {
            Assert.That(tower.SettlementTier, Is.Null);
            Assert.That(tower.SettlementName, Is.Null);
            Assert.That(tower.SettlementId, Is.Null);
        });
    }

    private async Task<IReadOnlyCollection<PlayerStructure>> HandleAsync()
    {
        var handler = new GetPlayerStructuresHandler(NullLogger<GetPlayerStructuresHandler>.Instance, _mediator, DbFactory);

        ServiceResult<IReadOnlyCollection<PlayerStructure>> result = await handler.Handle(new GetPlayerStructuresRequest(_GAME_ID, _PLAYER_ID), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    /// <summary>A named village and a watch tower, both the Player's and both on the one tile.</summary>
    private async Task SeedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMaps.Add(new CampaignMap
        {
            CampaignMapId = _TILE_ID,
            GameId = _GAME_ID,
            XCoord = 3,
            YCoord = 4,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        });

        context.Structures.AddRange(CatalogueRow(30, "village"), CatalogueRow(32, "wooden-watch-tower"));

        context.StructureInstances.AddRange(Instance(_VILLAGE_INSTANCE_ID, structureId: 30), Instance(_TOWER_INSTANCE_ID, structureId: 32));

        context.Settlements.Add(new Settlement
        {
            Id = 1,
            GameId = _GAME_ID,
            StructureInstanceId = _VILLAGE_INSTANCE_ID,
            FoundingPlayerId = _PLAYER_ID,
            Name = "Ravenhold",
            Tier = SettlementTier.Village,
            Population = 0,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }

    private static Structure CatalogueRow(int id, string code)
    {
        return new Structure
        {
            Id = id,
            Code = code,
            Name = code,
            RecordTypeId = (int)RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 1_000,
            SightRange = 1,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = $"{code}.png",
            FullImagePath = $"{code}.png"
        };
    }

    private static StructureInstance Instance(int id, int structureId)
    {
        return new StructureInstance
        {
            Id = id,
            GameId = _GAME_ID,
            CampaignMapTileId = _TILE_ID,
            StructureId = structureId,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = _PLAYER_ID,
            CreatedOnTurnId = 1,
            BuildPointsProgress = 1_000
        };
    }
}
