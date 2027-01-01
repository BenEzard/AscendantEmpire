using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Battles.Services;

/// <summary>
/// Tests for <see cref="BattleEntryDirectionReader"/>, on a 5 x 5 map with the battle on the tile in the middle.
/// </summary>
[TestFixture]
internal class BattleEntryDirectionReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _MAP_SIZE = 5;
    private const int _UNIT_ID = 10;
    private const int _OTHER_UNIT_ID = 11;
    private const int _LATEST_TURN_ID = 50;

    private static readonly int _battleTileId = TileId(2, 2);
    private static readonly int _westTileId = TileId(1, 2);
    private static readonly int _northTileId = TileId(2, 1);
    private static readonly int _southTileId = TileId(2, 3);

    [SetUp]
    public async Task AddMapAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMaps.AddRange(Enumerable.Range(0, _MAP_SIZE * _MAP_SIZE).Select(index => new CampaignMap
        {
            CampaignMapId = TileId(index % _MAP_SIZE, index / _MAP_SIZE),
            GameId = _GAME_ID,
            XCoord = index % _MAP_SIZE,
            YCoord = index / _MAP_SIZE,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        }));

        await context.SaveChangesAsync();
    }

    [Test, Description("The step is read back as the direction it was taken in, however many Turns ago that was.")]
    public async Task ShouldReadAStepFromSeveralTurnsEarlierAsync()
    {
        await AddStepAsync(_UNIT_ID, _westTileId, _LATEST_TURN_ID - 8);

        Assert.That((await ReadAsync(_UNIT_ID))[_UNIT_ID], Is.EqualTo(MoveDirection.East));
    }

    [Test, Description("A Unit that left and came back entered by its latest step, whether that was in a later Turn or later in the same one.")]
    public async Task ShouldUseTheLatestOfSeveralStepsAsync()
    {
        await AddStepAsync(_UNIT_ID, _westTileId, _LATEST_TURN_ID - 1, turnSequence: 9);
        await AddStepAsync(_UNIT_ID, _southTileId, _LATEST_TURN_ID, turnSequence: 3);
        await AddStepAsync(_UNIT_ID, _northTileId, _LATEST_TURN_ID, turnSequence: 1);

        Assert.That((await ReadAsync(_UNIT_ID))[_UNIT_ID], Is.EqualTo(MoveDirection.North));
    }

    [Test, Description("Each attacker keeps its own direction, and one with no step follows whichever stepped there last, so it never opens another edge by itself.")]
    public async Task ShouldFollowTheLastToStepThereWhenAnAttackerHasNoStepAsync()
    {
        const int unitWithNoStepId = 12;

        await AddStepAsync(_UNIT_ID, _westTileId, _LATEST_TURN_ID - 1);
        await AddStepAsync(_OTHER_UNIT_ID, _northTileId, _LATEST_TURN_ID);

        IReadOnlyDictionary<int, MoveDirection> directions = await ReadAsync(_UNIT_ID, _OTHER_UNIT_ID, unitWithNoStepId);

        Assert.That(directions, Is.EquivalentTo(new Dictionary<int, MoveDirection>
        {
            [_UNIT_ID] = MoveDirection.East,
            [_OTHER_UNIT_ID] = MoveDirection.South,
            [unitWithNoStepId] = MoveDirection.South
        }));
    }

    private static int TileId(int x, int y) => 100 + (y * _MAP_SIZE) + x;

    private async Task AddStepAsync(int unitId, int fromTileId, int playerTurnId, int turnSequence = 1)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.MovementHistory.Add(new MovementHistory
        {
            GameId = _GAME_ID,
            UnitInstanceId = unitId,
            CommandId = TestUnits.OwnCommandIdOf(unitId),
            EventType = ForceHistoryEventType.Moved,
            FromCampaignMapTileId = fromTileId,
            CampaignMapTileId = _battleTileId,
            PlayerTurnId = playerTurnId,
            TurnSequence = turnSequence
        });

        await context.SaveChangesAsync();
    }

    private async Task<IReadOnlyDictionary<int, MoveDirection>> ReadAsync(params int[] unitIds)
    {
        var gameInfo = new GameContext
        {
            GameId = _GAME_ID,
            GameName = "Test Game",
            NumberOfPlayers = 2,
            MapWidth = _MAP_SIZE,
            MapHeight = _MAP_SIZE,
            CampaignMapOffsetId = 0,
            HasHorizontalWrapping = false,
            HasVerticalWrapping = false,
            Players = []
        };

        return await new BattleEntryDirectionReader().GetEntryDirectionsAsync(OpenCallersContext(), _GAME_ID, _battleTileId, unitIds, gameInfo);
    }
}
