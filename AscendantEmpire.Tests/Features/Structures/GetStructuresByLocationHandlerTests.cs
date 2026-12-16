using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Structures.Handlers;
using AscendantEmpire.BackendContracts.Players.GetPlayerStructures;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Structures;

/// <summary>
/// Tests for <see cref="GetStructuresByLocationHandler"/>: what it reports about the Settlement standing on each Structure.
/// </summary>
/// <remarks>On the in-memory tier: the read is a plain LINQ projection. This is the read behind both endpoints that return a Player's view of the map.</remarks>
[TestFixture]
internal class GetStructuresByLocationHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _TILE_ID = 100;

    private const int _VILLAGE_INSTANCE_ID = 40;
    private const int _CAMP_INSTANCE_ID = 41;
    private const int _TOWER_INSTANCE_ID = 42;

    [Test, Description("A village reports its own tier and name, which is what titles the Settlement Manager.")]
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

    [Test, Description("A camp is never named, but it is still a Settlement, so its tier is read off the Settlement rather than inferred from having a name.")]
    public async Task ShouldReportTheTierWithoutANameWhenTheStructureIsACampAsync()
    {
        await SeedAsync();

        PlayerStructure camp = (await HandleAsync()).Single(structure => structure.StructureInstanceId == _CAMP_INSTANCE_ID);

        Assert.Multiple(() =>
        {
            Assert.That(camp.SettlementTier, Is.EqualTo(SettlementTier.Camp));
            Assert.That(camp.SettlementName, Is.Null);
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
        var handler = new GetStructuresByLocationHandler(NullLogger<GetStructuresByLocationHandler>.Instance, DbFactory);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<PlayerStructure>> result =
            await handler.Handle(new GetStructuresByLocationRequest(_GAME_ID, [_TILE_ID]), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    /// <summary>A named village, an unnamed camp and a watch tower, all finished and all on the one tile.</summary>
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

        context.Structures.AddRange(CatalogueRow(30, "village"), CatalogueRow(31, "camp"), CatalogueRow(32, "wooden-watch-tower"));

        context.StructureInstances.AddRange(
            Instance(_VILLAGE_INSTANCE_ID, structureId: 30),
            Instance(_CAMP_INSTANCE_ID, structureId: 31),
            Instance(_TOWER_INSTANCE_ID, structureId: 32));

        context.Settlements.AddRange(
            Settlement(1, _VILLAGE_INSTANCE_ID, "Ravenhold", SettlementTier.Village),
            Settlement(2, _CAMP_INSTANCE_ID, name: null, SettlementTier.Camp));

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

    private static Settlement Settlement(int id, int structureInstanceId, string? name, SettlementTier tier)
    {
        return new Settlement
        {
            Id = id,
            GameId = _GAME_ID,
            StructureInstanceId = structureInstanceId,
            FoundingPlayerId = _PLAYER_ID,
            Name = name,
            Tier = tier,
            Population = 0,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        };
    }
}
