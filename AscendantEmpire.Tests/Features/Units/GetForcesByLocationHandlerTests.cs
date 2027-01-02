using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Units.Handlers;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.Units.GetPlayerForces;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Tests for <see cref="GetForcesByLocationHandler"/>: what it reports about the Settlement a Force is building, and the mode it is in.
/// </summary>
/// <remarks>On the in-memory tier: the read projects only scalars off the compiled template. That a rival's figures are masked is the map read's business.</remarks>
[TestFixture]
internal class GetForcesByLocationHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _TILE_ID = 100;
    private const int _TEMPLATE_ID = 10;
    private const int _STRUCTURE_ID = 30;
    private const int _STRUCTURE_INSTANCE_ID = 40;
    private const int _BUILDER_ID = 5;
    private const int _IDLE_FORCE_ID = 6;

    private const long _POWER = 7_000;
    private const long _ALLOWANCE = 1_000;

    [Test, Description("The turn after a half-movement founding quotes the builder's full live rate, not the stale rate stored on the structure, on the display scale.")]
    public async Task ShouldReportABuildersProgressFromTheForceAsItStandsAsync()
    {
        await SeedAsync();

        IReadOnlyCollection<PlayerForce> forces = await HandleAsync();

        ForceBuildingProgress? building = forces.Single(force => force.UnitInstanceId == _BUILDER_ID).Building;

        Assert.That(building, Is.EqualTo(new ForceBuildingProgress
        {
            StructureInstanceId = _STRUCTURE_INSTANCE_ID,
            Tier = SettlementTier.Village,
            BuildPointsProgress = 700,
            BuildPointsRequired = 2_800,
            BuildPointsPerTurn = 1_400,
            TurnsToComplete = 2
        }));
    }

    [Test, Description("A force standing beside the builder is not building anything itself, so it keeps its movement line.")]
    public async Task ShouldReportNoBuildingForAForceThatIsNotABuilderAsync()
    {
        await SeedAsync();

        IReadOnlyCollection<PlayerForce> forces = await HandleAsync();

        Assert.That(forces.Single(force => force.UnitInstanceId == _IDLE_FORCE_ID).Building, Is.Null);
    }

    [Test, Description("Builders are always Unafraid, whatever mode they were in when they started, while any other Force is in the mode it was given.")]
    public async Task ShouldReportABuilderAsUnafraidAsync([Values] MovementMode given)
    {
        await SeedAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            foreach (Command command in await context.Commands.ToListAsync())
            {
                command.MovementMode = given;
            }

            await context.SaveChangesAsync();
        }

        IReadOnlyCollection<PlayerForce> forces = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(forces.Single(force => force.UnitInstanceId == _BUILDER_ID).MovementMode, Is.EqualTo(MovementMode.Unafraid));
            Assert.That(forces.Single(force => force.UnitInstanceId == _IDLE_FORCE_ID).MovementMode, Is.EqualTo(given));
        }
    }

    private async Task<IReadOnlyCollection<PlayerForce>> HandleAsync()
    {
        var handler = new GetForcesByLocationHandler(NullLogger<GetForcesByLocationHandler>.Instance, DbFactory);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<PlayerForce>> result =
            await handler.Handle(new GetForcesByLocationRequest(_GAME_ID, [_TILE_ID]), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    /// <summary>A village 700 points in, founded on half movement, with its builder's movement since replenished and an idle Force beside it.</summary>
    private async Task SeedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1
        });

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1,
            Power = _POWER,
            CampaignMovementPoints = _ALLOWANCE
        });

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

        context.Structures.Add(new Structure
        {
            Id = _STRUCTURE_ID,
            Code = "village",
            Name = "Village",
            RecordTypeId = (int)RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 2_800_000,
            SightRange = 1,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "village.png",
            FullImagePath = "village.png"
        });

        context.StructureInstances.Add(new StructureInstance
        {
            Id = _STRUCTURE_INSTANCE_ID,
            GameId = _GAME_ID,
            CampaignMapTileId = _TILE_ID,
            StructureId = _STRUCTURE_ID,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = _PLAYER_ID,
            CreatedOnTurnId = 1,
            BuildPointsProgress = 700_000,
            BuildPointsPerTurn = 700_000
        });

        context.Settlements.Add(new Settlement
        {
            Id = 1,
            GameId = _GAME_ID,
            StructureInstanceId = _STRUCTURE_INSTANCE_ID,
            FoundingPlayerId = _PLAYER_ID,
            Name = "Riverhold",
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        context.UnitInstances.AddRange(BuildForce(_BUILDER_ID, _STRUCTURE_INSTANCE_ID), BuildForce(_IDLE_FORCE_ID, buildingStructureInstanceId: null));

        await context.SaveChangesAsync();
    }

    private static UnitInstance BuildForce(int id, int? buildingStructureInstanceId)
    {
        return TestUnits.WithCommand(new UnitInstance
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            CampaignMapTileId = _TILE_ID,
            UnitTemplateId = _TEMPLATE_ID,
            InitialStrength = 200,
            HealthyCount = 200,
            InjuredCount = 0,
            CampaignMovementRemaining = _ALLOWANCE,
            BuildingStructureInstanceId = buildingStructureInstanceId
        });
    }
}
