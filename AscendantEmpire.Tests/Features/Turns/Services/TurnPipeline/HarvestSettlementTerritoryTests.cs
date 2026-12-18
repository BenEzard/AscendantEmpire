using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="HarvestSettlementTerritory"/>: which tiles a Settlement draws from at the start of a Round, how much it takes, and what it banks.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The process reads and writes through LINQ and the change tracker only, and the credit service is substituted so the tests assert on
/// the credits it is handed rather than on bank rows.
/// </para>
/// <para>
/// How much one tile yields is pinned without a database in <c>SettlementHarvestCalculatorTests</c>. What is tested here is the orchestration: which territory
/// tiles are managed and harvested, that nothing is written to them, and the banking.
/// </para>
/// <para>
/// Grassland is Forage 40, Hunt 70, Fodder 20; Coastal is Fish 100; a legacy Desert has Forage 100 and no Regeneration Percent, which managed land never needs.
/// The village holds 100 healthy civilians, so every yield is taken in full; the camp holds 50.
/// </para>
/// </remarks>
[TestFixture]
internal class HarvestSettlementTerritoryTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _OTHER_GAME_ID = 2;
    private const int _PLAYER_ID = 7;
    private const int _OTHER_PLAYER_ID = 8;
    private const int _VILLAGE_ID = 11;
    private const int _CAMP_ID = 12;
    private const int _RAZED_VILLAGE_ID = 13;
    private const int _OTHER_GAME_VILLAGE_ID = 14;
    private const int _VILLAGE_POPULATION = 100;
    private const int _CIVILIANS_ASSET_ID = 900;
    private const int _SLAVES_ASSET_ID = 901;
    private const int _CURRENT_ROUND_NUMBER = 4;

    private const int _VILLAGE_TILE_ID = 101;
    private const int _VILLAGE_SECOND_TILE_ID = 102;
    private const int _VILLAGE_WATER_TILE_ID = 103;
    private const int _VILLAGE_DESERT_TILE_ID = 104;
    private const int _UNOWNED_TILE_ID = 105;
    private const int _CAMP_TILE_ID = 106;
    private const int _RAZED_VILLAGE_TILE_ID = 107;
    private const int _OTHER_GAME_TILE_ID = 108;

    /// <summary>
    /// A one-row map whose world ids are the tile ids: <c>X + 101</c>, matching the tiles seeded below.
    /// </summary>
    private static readonly CampaignMapGeometry _GEOMETRY = new(CampaignMapOffsetId: 101, Width: 10, Height: 1, WrapsHorizontally: false, WrapsVertically: false);

    private readonly List<AssetCredit> _creditsHandedOver = [];

    private Dictionary<string, int> _assetIdsByCode = [];

    private IAssetBankCreditService _creditService = null!;

    private HarvestSettlementTerritory _process = null!;

    [SetUp]
    public async Task SetUpProcessAsync()
    {
        _creditsHandedOver.Clear();

        await SeedWorldAsync();

        _creditService = Substitute.For<IAssetBankCreditService>();
        StubCreditService(credit => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));

        // Substituted, because the Game row the real reader would need is not seeded here. The geometry puts this Game's tiles at X 0-7 of a one-row map whose
        // world ids start at 101, so the river reader finds the rows the tests seed.
        var sightDataReader = Substitute.For<ISightDataReader>();
        sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_GEOMETRY);

        _process = new HarvestSettlementTerritory(
            DbFactory,
            new PlayerYieldValueReader(),
            new SustenanceAssetReader(),
            new MaterialAssetReader(),
            sightDataReader,
            new CampaignRiverReader(),
            _creditService,
            new AssetRoundRecorder(),
            NullLogger<HarvestSettlementTerritory>.Instance);
    }

    [Test, Description("Production is recorded against the settlement that harvested it, for its owner and the Round, so the Resource Manager can say where an asset came from.")]
    public async Task ShouldRecordTheHarvestAgainstTheSettlementThatProducedItAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        PlayerAssetProduction village = (await ReadProductionAsync(_VILLAGE_ID, SustenanceResource.Forage)).Single();
        PlayerAssetProduction camp = (await ReadProductionAsync(_CAMP_ID, SustenanceResource.Forage)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(village.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(village.RoundNumber, Is.EqualTo(_CURRENT_ROUND_NUMBER));
            Assert.That(village.ProducedQuantity, Is.EqualTo(ScaledAmount.FromWhole(180).RawValue));
            Assert.That(village.LostQuantity, Is.Zero);
            Assert.That(camp.ProducedQuantity, Is.EqualTo(ScaledAmount.FromWhole(40).RawValue));
        }
    }

    [Test, Description("A harvest with nowhere to go is still recorded as produced, with the loss beside it, or produced less used would not match the change in stock.")]
    public async Task ShouldRecordTheFullHarvestAndTheLossWhenStorageIsFullAsync()
    {
        StubCreditService(credit => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: credit.Amount.RawValue)));

        await _process.ProcessAsync(StartRoundContext());

        // The stub answers for the first credit of each call only, so that is the Asset that finds no room.
        AssetCredit unplaced = _creditsHandedOver.First(credit => credit.SettlementId == _VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerAssetProduction row = await context.PlayerAssetProductions.SingleAsync(p => p.SettlementId == _VILLAGE_ID && p.AssetId == unplaced.AssetId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.ProducedQuantity, Is.EqualTo(unplaced.Amount.RawValue));
            Assert.That(row.LostQuantity, Is.EqualTo(unplaced.Amount.RawValue));
        }
    }

    [Test, Description("A settlement that could not bank its harvest records none, since nothing reached the stores, while the others still record theirs.")]
    public async Task ShouldRecordNothingWhenTheCreditFailsAsync()
    {
        StubCreditService(credit => credit.SettlementId == _VILLAGE_ID
            ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.NotFound("No bank.")
            : ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadProductionAsync(_VILLAGE_ID, SustenanceResource.Forage), Is.Empty);
            Assert.That(await ReadProductionAsync(_CAMP_ID, SustenanceResource.Forage), Has.Count.EqualTo(1));
        }
    }

    [Test, Description("Pins that managed territory gives its full yield, so the village banks every tile's whole Forage, Hunt and Fodder.")]
    public async Task ShouldCreditTheFullYieldOfEveryTerritoryTileWhenTheVillageIsStaffedAsync()
    {
        string error = await _process.ProcessAsync(StartRoundContext());

        // Two grassland tiles and the desert, which needs no Regeneration Percent since managed land never regrows.
        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 40 + 100)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(140)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Fodder), Is.EqualTo(ScaledAmount.FromWhole(40)));
        });
    }

    [Test, Description("Pins that every status of person works the fields, so 60 civilians and 40 slaves harvest as 100 civilians do.")]
    public async Task ShouldWorkTheFieldsWithEveryHealthyStatusAsync()
    {
        await SetVillagePeopleAsync(
            Civilians(_PLAYER_ID, healthy: 60),
            new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = _OTHER_PLAYER_ID, ControlledSinceRound = 2, HealthyCount = 40 });

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 40 + 100)));
    }

    [Test, Description("Pins that only the healthy work, so a village whose people are all sick takes nothing from its fields.")]
    public async Task ShouldHarvestNothingWhenEveryoneIsSickAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: 0, sick: _VILLAGE_POPULATION));

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a harvest writes nothing to the tile, since managed land never depletes.")]
    public async Task ShouldWriteNoTakenWhenItHarvestsAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False);
    }

    [Test, Description("Pins that a Taken already on a managed tile neither reduces the harvest nor is added to, so the toolbar figure is what is banked.")]
    public async Task ShouldIgnoreAnExistingTakenWhenTheTileIsManagedAsync()
    {
        await AddDepletionAsync(_VILLAGE_TILE_ID, forageTaken: ScaledAmount.FromWhole(35).RawValue);

        await _process.ProcessAsync(StartRoundContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_VILLAGE_TILE_ID);

        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(180)));
            Assert.That(depletion.ForageTaken, Is.EqualTo(ScaledAmount.FromWhole(35).RawValue));
        });
    }

    [Test, Description("Pins that an occupied territory tile is wild and is not harvested.")]
    public async Task ShouldSkipTheTileWhenItIsOccupiedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            CampaignMap tile = await context.CampaignMaps.FirstAsync(row => row.CampaignMapId == _VILLAGE_SECOND_TILE_ID);
            tile.OccupiedByPlayerId = _OTHER_PLAYER_ID;
            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70)), "Only the unoccupied grassland tile gives Hunt.");
    }

    [Test, Description("Pins that a territory tile with a Battle on it is Disputed and is not harvested, while a concluded Battle does not stop it.")]
    public async Task ShouldSkipTheTileWhenABattleIsBeingFoughtOnItAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Battles.AddRange(
                new Battle { Id = 1, GameId = _GAME_ID, CampaignMapTileId = _VILLAGE_TILE_ID, CommencedAtRoundNumber = 1, OriginalTileStatus = TileOwnershipStatus.Owned, RowVersion = [] },
                new Battle { Id = 2, GameId = _GAME_ID, CampaignMapTileId = _VILLAGE_SECOND_TILE_ID, CommencedAtRoundNumber = 1, ConcludedAtRoundNumber = 2, OriginalTileStatus = TileOwnershipStatus.Owned, RowVersion = [] });
            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70)));
    }

    [Test, Description("Pins that only the settlement's own territory is harvested, so unowned ground is never drawn on.")]
    public async Task ShouldHarvestNoTileWhenItIsNotInTheSettlementsTerritoryAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        // The village's two grassland tiles and the camp's one; the unowned grassland tile adds nothing.
        Assert.That(_creditsHandedOver.Where(credit => credit.AssetId == _assetIdsByCode[SustenanceResourceAssets.CodesByResource[SustenanceResource.Hunt]])
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount), Is.EqualTo(ScaledAmount.FromWhole(70 * 2 + 50)));
    }

    [Test, Description("Pins that a camp harvests the single tile it stands on, capped by its 50 civilians.")]
    public async Task ShouldHarvestOnlyItsOwnTileWhenTheSettlementIsACampAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_CAMP_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40)));
            Assert.That(CreditedTo(_CAMP_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(50)), "70 Hunt, but only 50 civilians.");
            Assert.That(_creditsHandedOver.Where(credit => credit.SettlementId == _CAMP_ID).Select(credit => credit.PlayerId), Is.All.EqualTo(_OTHER_PLAYER_ID));
        });
    }

    [Test, Description("Pins that settlements in other Games are untouched, since the start-of-Round pipeline is game-scoped rather than player-scoped.")]
    public async Task ShouldHarvestNothingWhenTheSettlementBelongsToAnotherGameAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _OTHER_GAME_VILLAGE_ID), Is.False);
    }

    [Test, Description("Pins that an owned water tile is harvested for its Fish, so no rule is needed to tell a coastal territory from a landlocked one.")]
    public async Task ShouldCreditTheFishWhenTheTerritoryTileIsWaterAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Fish), Is.EqualTo(ScaledAmount.FromWhole(100)));
    }

    [Test, Description("Pins that a razed settlement harvests nothing, its territory having been abandoned with it.")]
    public async Task ShouldHarvestNothingWhenTheSettlementsStructureIsRemovedAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _RAZED_VILLAGE_ID), Is.False);
    }

    [Test, Description("Pins that a settlement still being built harvests nothing even where tiles already carry it, since it is not a settlement yet.")]
    public async Task ShouldHarvestNothingWhenTheSettlementIsStillUnderConstructionAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            StructureInstance structure = await context.StructureInstances.FirstAsync(row => row.Id == 101);
            context.Entry(structure).Property(row => row.CompletedOnTurnId).CurrentValue = null;
            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _VILLAGE_ID), Is.False);
            Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _CAMP_ID), Is.True, "The finished camp still harvests.");
        });
    }

    [Test, Description("Pins that one settlement whose credit fails does not stop the others harvesting, so a missing bank cannot block a Round.")]
    public async Task ShouldHarvestTheOtherSettlementsWhenOneSettlementsCreditFailsAsync()
    {
        StubCreditService(credit => credit.SettlementId == _VILLAGE_ID
            ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.NotFound("That settlement has no bank.")
            : ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));

        string error = await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty, "A settlement that cannot bank its harvest is not a reason to refuse the Round.");
            Assert.That(CreditedTo(_CAMP_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40)), "The camp still harvests.");
        });
    }

    [Test, Description("Pins that a full network is a success carrying an unplaced figure, since an overflowing store must not refuse a Round.")]
    public async Task ShouldSucceedWhenTheNetworkIsFullAndNothingCouldBePlacedAsync()
    {
        StubCreditService(credit => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: credit.Amount.RawValue)));

        string error = await _process.ProcessAsync(StartRoundContext());

        Assert.That(error, Is.Empty);
    }

    [Test, Description("Pins that a territory tile's materials are banked at the owner's yield, which with no modifiers is the biome's base value, every Round.")]
    public async Task ShouldCreditTheBiomesMaterialBaseValuesWhenTheTileHasThemAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        // Two grassland tiles at 40 each; the coastal and desert tiles hold neither.
        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(80)));
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(80)));
        });
    }

    [Test, Description("Pins that a material the biome does not have is not credited, so an absent seam banks nothing rather than zero.")]
    public async Task ShouldCreditNothingWhenTheBiomeHasNoValueForTheMaterialAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Bone), Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a material whose Asset is missing from the catalogue is skipped and the rest of the harvest still lands.")]
    public async Task ShouldHarvestTheOtherMaterialsWhenOneMaterialsAssetIsNotSeededAsync()
    {
        await RemoveAssetAsync(MaterialResourceAssets.CodesByResource[MaterialResource.Stone]);

        string error = await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(80)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(180)));
        });
    }

    [Test, Description("Pins that the owner's yield modifier is read per material, so +100% Stone doubles Stone and leaves Wood at the base.")]
    public async Task ShouldApplyTheOwnersYieldModifierPerMaterialAsync()
    {
        await AddYieldModifierAsync(_PLAYER_ID, TileResource.Stone, percentValue: 100);

        await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(160)));
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(80)));
        });
    }

    [Test, Description("Pins that a material take is capped by the civilians working the tile, so a yield above the staffed share banks only the staffed share.")]
    public async Task ShouldCapTheMaterialTakeAtTheStaffedShareAsync()
    {
        await AddYieldModifierAsync(_PLAYER_ID, TileResource.Wood, percentValue: 900);

        await _process.ProcessAsync(StartRoundContext());

        // 400 Wood a tile, but the village's civilians work only 100 a tile.
        Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(2 * _VILLAGE_POPULATION * SettlementHarvestCalculator.CIVILIAN_HARVEST_RATE)));
    }

    private async Task<List<PlayerAssetProduction>> ReadProductionAsync(int settlementId, SustenanceResource resource)
    {
        int assetId = _assetIdsByCode[SustenanceResourceAssets.CodesByResource[resource]];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerAssetProductions.Where(row => row.SettlementId == settlementId && row.AssetId == assetId).ToListAsync();
    }

    private async Task AddYieldModifierAsync(int playerId, TileResource resource, int percentValue)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerYieldModifiers.Add(new PlayerYieldModifier
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = 1,
            Resource = resource,
            PercentValue = ScaledPercent.FromWholePercent(percentValue).RawValue
        });

        await context.SaveChangesAsync();
    }

    private static TurnPipelineContextData StartRoundContext() =>
        new(TurnPipelineType.StartCampaignRound, _GAME_ID, _CURRENT_ROUND_NUMBER);

    /// <summary>
    /// What the process asked to be credited to one Settlement for one sustenance resource, summed across its territory.
    /// </summary>
    private ScaledAmount CreditedTo(int settlementId, SustenanceResource resource)
    {
        int assetId = _assetIdsByCode[SustenanceResourceAssets.CodesByResource[resource]];

        return _creditsHandedOver
            .Where(credit => credit.SettlementId == settlementId && credit.AssetId == assetId)
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount);
    }

    /// <summary>
    /// What the process asked to be credited to one Settlement for one material resource, summed across its territory.
    /// </summary>
    private ScaledAmount CreditedTo(int settlementId, MaterialResource resource)
    {
        int assetId = _assetIdsByCode[MaterialResourceAssets.CodesByResource[resource]];

        return _creditsHandedOver
            .Where(credit => credit.SettlementId == settlementId && credit.AssetId == assetId)
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount);
    }

    /// <summary>
    /// Makes the substituted credit service answer per credit, and records every credit it was handed.
    /// </summary>
    private void StubCreditService(Func<AssetCredit, ServiceResult<IReadOnlyList<AssetCreditPlacement>>> answer)
    {
        _creditService
            .CreditAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<IReadOnlyList<AssetCredit>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<AssetCredit> credits = call.ArgAt<IReadOnlyList<AssetCredit>>(1);
                _creditsHandedOver.AddRange(credits);

                // The first credit's verdict stands for the call, which is enough: the process calls once per Settlement.
                return credits.Count == 0
                    ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed([])
                    : answer(credits[0]);
            });
    }

    private static IReadOnlyList<AssetCreditPlacement> Placements(AssetCredit credit, long rawUnplaced) =>
        [new AssetCreditPlacement(credit, StorageClassId: 1, RawPlaced: credit.Amount.RawValue - rawUnplaced, RawUnplaced: rawUnplaced)];

    /// <summary>
    /// Takes one Asset back out of the catalogue, standing in for a resource nothing has seeded an Asset for.
    /// </summary>
    private async Task RemoveAssetAsync(string code)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Asset asset = await context.Assets.FirstAsync(row => row.Code == code);

        context.Assets.Remove(asset);

        await context.SaveChangesAsync();
    }

    private async Task<CampaignMapDepletion> ReloadDepletionAsync(int tileId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CampaignMapDepletions.FirstAsync(row => row.CampaignMapId == tileId);
    }

    private async Task AddDepletionAsync(int tileId, long forageTaken)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMapDepletions.Add(new CampaignMapDepletion
        {
            CampaignMapId = tileId,
            GameId = _GAME_ID,
            ForageTaken = forageTaken
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Writes the biome catalogue, the Assets the harvest banks into, the tiles, and the four Settlements the tests draw on.
    /// </summary>
    private async Task SeedWorldAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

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

        var grassland = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Grassland,
            Name = "Grassland",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorHtmlColor = "#7cb342",
            RegenerationPercent = 0.25m,
            BaseForageValue = ScaledAmount.FromWhole(40).RawValue,
            BaseHuntValue = ScaledAmount.FromWhole(70).RawValue,
            BaseFishValue = null,
            BaseFodderValue = ScaledAmount.FromWhole(20).RawValue,
            BaseWoodValue = ScaledAmount.FromWhole(40).RawValue,
            BaseStoneValue = ScaledAmount.FromWhole(40).RawValue,
            BaseBoneValue = null
        };

        var coastal = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Coastal,
            Name = "Coastal",
            MovementCost = 1m,
            IsWater = true,
            IsTraversable = true,
            MapEditorHtmlColor = "#1565c0",
            RegenerationPercent = 0.25m,
            BaseForageValue = null,
            BaseHuntValue = null,
            BaseFishValue = ScaledAmount.FromWhole(100).RawValue,
            BaseFodderValue = null
        };

        // Saved before the biome validator required a Regeneration Percent wherever there is a sustenance base.
        var legacyDesert = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Desert,
            Name = "Desert",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorHtmlColor = "#e0c068",
            RegenerationPercent = null,
            BaseForageValue = ScaledAmount.FromWhole(100).RawValue
        };

        context.CampaignGeographies.Add(flat);
        context.CampaignBiomes.AddRange(grassland, coastal, legacyDesert);

        context.CampaignMaps.AddRange(
            BuildTile(_VILLAGE_TILE_ID, _GAME_ID, x: 0, grassland, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_VILLAGE_SECOND_TILE_ID, _GAME_ID, x: 1, grassland, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_VILLAGE_WATER_TILE_ID, _GAME_ID, x: 2, coastal, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_VILLAGE_DESERT_TILE_ID, _GAME_ID, x: 3, legacyDesert, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_UNOWNED_TILE_ID, _GAME_ID, x: 4, grassland, flat, ownerPlayerId: null, ownerSettlementId: null),
            BuildTile(_CAMP_TILE_ID, _GAME_ID, x: 5, grassland, flat, _OTHER_PLAYER_ID, _CAMP_ID),
            BuildTile(_RAZED_VILLAGE_TILE_ID, _GAME_ID, x: 6, grassland, flat, _PLAYER_ID, _RAZED_VILLAGE_ID),
            BuildTile(_OTHER_GAME_TILE_ID, _OTHER_GAME_ID, x: 7, grassland, flat, _PLAYER_ID, _OTHER_GAME_VILLAGE_ID));

        context.StructureInstances.AddRange(
            BuildStructure(id: 101, _GAME_ID, _VILLAGE_TILE_ID, _PLAYER_ID, removedOnTurnId: null),
            BuildStructure(id: 102, _GAME_ID, _CAMP_TILE_ID, _OTHER_PLAYER_ID, removedOnTurnId: null),
            BuildStructure(id: 103, _GAME_ID, _RAZED_VILLAGE_TILE_ID, _PLAYER_ID, removedOnTurnId: 9),
            BuildStructure(id: 104, _OTHER_GAME_ID, _OTHER_GAME_TILE_ID, _PLAYER_ID, removedOnTurnId: null));

        context.Settlements.AddRange(
            BuildSettlement(_VILLAGE_ID, _GAME_ID, structureInstanceId: 101, _PLAYER_ID, SettlementTier.Village),
            BuildSettlement(_CAMP_ID, _GAME_ID, structureInstanceId: 102, _OTHER_PLAYER_ID, SettlementTier.Camp),
            BuildSettlement(_RAZED_VILLAGE_ID, _GAME_ID, structureInstanceId: 103, _PLAYER_ID, SettlementTier.Village),
            BuildSettlement(_OTHER_GAME_VILLAGE_ID, _OTHER_GAME_ID, structureInstanceId: 104, _PLAYER_ID, SettlementTier.Village));

        context.AssetBanks.AddRange(
            BuildBank(_VILLAGE_ID, _PLAYER_ID, Civilians(_PLAYER_ID, healthy: _VILLAGE_POPULATION)),
            BuildBank(_CAMP_ID, _OTHER_PLAYER_ID, Civilians(_OTHER_PLAYER_ID, healthy: 50)),
            BuildBank(_RAZED_VILLAGE_ID, _PLAYER_ID, Civilians(_PLAYER_ID, healthy: _VILLAGE_POPULATION)),
            BuildBank(_OTHER_GAME_VILLAGE_ID, _PLAYER_ID, Civilians(_PLAYER_ID, healthy: _VILLAGE_POPULATION)));

        context.Assets.AddRange(BuildHarvestableAssets());

        await context.SaveChangesAsync();

        _assetIdsByCode = await context.Assets.ToDictionaryAsync(asset => asset.Code, asset => asset.Id);
    }

    /// <summary>
    /// An Asset for every sustenance and material resource, so nothing the harvest takes is left unbanked for want of a catalogue row.
    /// </summary>
    private static IEnumerable<Asset> BuildHarvestableAssets()
    {
        string[] codes =
        [
            .. SustenanceResourceAssets.CodesByResource.Values,
            .. MaterialResourceAssets.CodesByResource.Values
        ];

        return codes.Select(code => new Asset
        {
            Code = code,
            DisplayName = code,
            IconPath = "/resources/other/placeholder.svg",
            IsGradedAsset = false,
            SortOrder = 0,
            StorageClassId = 1
        });
    }

    private static CampaignMap BuildTile(
        int tileId,
        int gameId,
        int x,
        CampaignBiome biome,
        CampaignGeography geography,
        int? ownerPlayerId,
        int? ownerSettlementId)
    {
        return new CampaignMap
        {
            CampaignMapId = tileId,
            GameId = gameId,
            XCoord = x,
            YCoord = 0,
            BiomeTypeId = biome.BiomeTypeId,
            CampaignMapGeographyTypeId = geography.CampaignMapGeographyTypeId,
            OwnedByPlayerId = ownerPlayerId,
            OwnedBySettlementId = ownerSettlementId,
            Biome = biome,
            Geography = geography,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    private static StructureInstance BuildStructure(int id, int gameId, int campaignMapTileId, int ownedByPlayerId, int? removedOnTurnId)
    {
        return new StructureInstance
        {
            Id = id,
            GameId = gameId,
            CampaignMapTileId = campaignMapTileId,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            OwnedByPlayerId = ownedByPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = 2,
            RemovedOnTurnId = removedOnTurnId
        };
    }

    private static AssetBank BuildBank(int settlementId, int playerId, params PopulationSegment[] people)
    {
        return new AssetBank
        {
            PlayerId = playerId,
            Kind = AssetBankKind.Settlement,
            SettlementId = settlementId,
            NetworkKey = Guid.NewGuid(),
            PopulationSegments = [.. people]
        };
    }

    private static PopulationSegment Civilians(int nationalityPlayerId, int healthy, int sick = 0)
    {
        return new PopulationSegment { AssetId = _CIVILIANS_ASSET_ID, NationalityPlayerId = nationalityPlayerId, HealthyCount = healthy, SickCount = sick };
    }

    /// <summary>
    /// Replaces the village's people with the given segments.
    /// </summary>
    private async Task SetVillagePeopleAsync(params PopulationSegment[] people)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.Include(b => b.PopulationSegments).SingleAsync(b => b.SettlementId == _VILLAGE_ID);

        context.PopulationSegments.RemoveRange(bank.PopulationSegments);
        bank.PopulationSegments = [.. people];

        await context.SaveChangesAsync();
    }

    private static Settlement BuildSettlement(int id, int gameId, int structureInstanceId, int foundingPlayerId, SettlementTier tier)
    {
        return new Settlement
        {
            Id = id,
            GameId = gameId,
            StructureInstanceId = structureInstanceId,
            FoundingPlayerId = foundingPlayerId,
            Tier = tier,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        };
    }
}
