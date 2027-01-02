using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="SplitFormationsHandler"/>: the Units and Commands a split leaves standing, and what it refuses.
/// </summary>
/// <remarks>
/// On the containerised tier because the split runs in a transaction and the force lifecycle writer allocates its sequence numbers with raw SQL. The settler
/// template stands in for a commissioned Unit, with formations of 10, 50 and 100, except where a test says it is unled.
/// </remarks>
[TestFixture]
internal class SplitFormationsHandlerTests : GameSqlServerTestBase
{
    private const string _COMMAND_NAME = "First Army";

    private int _gameId;
    private int _playerId;
    private int _otherPlayerId;
    private int _tileId;
    private int _settlerTemplateId;
    private int _hidesAssetId;
    private int[] _preExistingUnitIds = [];

    private IForceContextActionService _contextActionService = null!;
    private ICampaignTurnService _campaignTurnService = null!;
    private IMediator _mediator = null!;

    [SetUp]
    public async Task SetUpGameAsync()
    {
        await SeedGameAsync(mapWidth: 4, mapHeight: 4, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Split Formations Game", NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await context.Players.Where(p => p.GameId == _gameId).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();

        _playerId = playerIds[0];
        _otherPlayerId = playerIds[1];
        _tileId = await context.CampaignMaps.Where(t => t.GameId == _gameId).OrderBy(t => t.CampaignMapId).Select(t => t.CampaignMapId).FirstAsync();
        _settlerTemplateId = await context.UnitTemplates.Where(t => t.Code == "SETTLER").Select(t => t.Id).SingleAsync();
        _hidesAssetId = await context.Assets.Where(a => a.Code == "RawMaterials.RawMaterials.Hides").Select(a => a.Id).SingleAsync();
        _preExistingUnitIds = await context.UnitInstances.Where(unit => unit.GameId == _gameId).Select(unit => unit.Id).ToArrayAsync();

        _contextActionService = Substitute.For<IForceContextActionService>();
        TheStrategySays(ForceActionAvailability.Available());

        _campaignTurnService = Substitute.For<ICampaignTurnService>();
        ItIsTheTurnOf(_playerId, await OpenFirstPlayerTurnAsync(_gameId));

        _mediator = Substitute.For<IMediator>();
        await SetLeadershipAsync(LeadershipModel.Commissioned);
    }

    private void TheStrategySays(ForceActionAvailability availability)
    {
        _contextActionService
            .EvaluateActionAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), ForceActionType.SplitForce, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<ForceActionAvailability>.Succeed(availability));
    }

    private void ItIsTheTurnOf(int playerId, int playerTurnId)
    {
        _campaignTurnService
            .GetCurrentCampaignTurnAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn { PlayerId = playerId, PlayerTurnId = playerTurnId, CurrentRoundNumber = 1, FactionName = "Us" }));
    }

    private async Task SetLeadershipAsync(LeadershipModel leadershipModel)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Tag tag = await context.CompiledUnitTemplates.Where(c => c.UnitTemplateId == _settlerTemplateId).Select(c => c.OrganisationTag!).SingleAsync();
        tag.LeadershipModel = leadershipModel;
        await context.SaveChangesAsync();

        _mediator
            .Send(new GetOrganisationStructureRequest(_playerId, tag.Id), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OrganisationStructureView>.Succeed(new OrganisationStructureView
            {
                TagId = tag.Id,
                TagCode = tag.Code,
                TagDisplayName = tag.DisplayName,
                MaxTiers = 3,
                RankTitles = [],
                RankMaxSoldiers = [],
                IsDefault = true,
                Tiers =
                [
                    new OrganisationTierView { TierIndex = 1, Name = "Company", NamePlural = null, Multiplier = 10 },
                    new OrganisationTierView { TierIndex = 2, Name = "Platoon", NamePlural = null, Multiplier = 5 },
                    new OrganisationTierView { TierIndex = 3, Name = "Battalion", NamePlural = null, Multiplier = 2 }
                ]
            }));
    }

    private async Task<ServiceResultBase> HandleAsync(IReadOnlyCollection<int> unitIds, params SplitFormationsPiece[][] groups)
    {
        var provisioningService = new AssetBankProvisioningService(
            NullLogger<AssetBankProvisioningService>.Instance,
            new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance));

        var handler = new SplitFormationsHandler(
            NullLogger<SplitFormationsHandler>.Instance,
            DbFactory,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService),
            _contextActionService,
            new ForceLifecycleWriter(NullLogger<ForceLifecycleWriter>.Instance, new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory), provisioningService),
            new CargoDivisionService(
                new ForceCarryingCapacityReader(new PlayerCarryingCapacityReader()),
                provisioningService,
                new AssetBankCargoService(NullLogger<AssetBankCargoService>.Instance)),
            new SpottingService(
                NullLogger<SpottingService>.Instance,
                Substitute.For<ISightDataReader>(),
                Substitute.For<IFieldOfViewService>(),
                Substitute.For<IWitnessService>(),
                Substitute.For<ICoalitionResolver>()),
            _mediator);

        return await handler.Handle(
            new SplitFormationsRequest(_gameId, _playerId, unitIds, [.. groups.Select(pieces => new SplitFormationsGroup { Pieces = pieces })]),
            CancellationToken.None);
    }

    private async Task SplitAsync(IReadOnlyCollection<int> unitIds, params SplitFormationsPiece[][] groups)
    {
        ServiceResultBase result = await HandleAsync(unitIds, groups);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    /// <summary>The part of a Unit that carries on as the Unit itself.</summary>
    private static SplitFormationsPiece Kept(int unitId, int size)
    {
        return new SplitFormationsPiece { UnitInstanceId = unitId, Size = size, KeepsOriginal = true };
    }

    /// <summary>A part of a Unit that becomes a new one.</summary>
    private static SplitFormationsPiece Cut(int unitId, int size)
    {
        return new SplitFormationsPiece { UnitInstanceId = unitId, Size = size, KeepsOriginal = false };
    }

    private async Task<int> SeedUnitAsync(int size = 10, int? healthy = null, int injured = 0, int? commandId = null, int? playerId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance unit = new()
        {
            GameId = _gameId,
            PlayerId = playerId ?? _playerId,
            PopulationAssetId = _civiliansAssetId,
            NationalityPlayerId = playerId ?? _playerId,
            CampaignMapTileId = _tileId,
            UnitTemplateId = _settlerTemplateId,
            InitialStrength = size,
            HealthyCount = healthy ?? size - injured,
            InjuredCount = injured,
            CampaignMovementRemaining = 2_000
        };

        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));
        await context.SaveChangesAsync();

        if (commandId is null)
        {
            await SeedOfficersAsync(unit.CommandId);
        }

        return unit.Id;
    }

    /// <summary>Officers enough to lead any split these tests make.</summary>
    private async Task SeedOfficersAsync(int commandId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var commander = new CommandOfficer { CommandId = commandId, Level = PlayerOfficerRank.MAX_LEVEL };
        context.CommandOfficers.AddRange([commander, .. Enumerable.Range(0, 3).Select(_ => new CommandOfficer { CommandId = commandId, Level = 1, SuperiorOfficer = commander })]);
        context.CommandOfficers.AddRange(Enumerable.Range(0, 2).Select(_ => new CommandOfficer { CommandId = commandId, Level = 2, SuperiorOfficer = commander }));
        await context.SaveChangesAsync();
    }

    /// <summary>Gives a Command the chain it would have been recruited with, in place of the seeded one.</summary>
    private async Task AppointChainAsync(int commandId, int ranksInUse)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.CommandOfficers.Where(officer => officer.CommandId == commandId && officer.SuperiorOfficerId != null).ExecuteDeleteAsync();
        await context.CommandOfficers.Where(officer => officer.CommandId == commandId).ExecuteDeleteAsync();

        Tag tag = await context.CompiledUnitTemplates.Where(c => c.UnitTemplateId == _settlerTemplateId).Select(c => c.OrganisationTag!).SingleAsync();
        tag.CountsTowardsCommandLimit = true;

        Command command = await context.Commands.Include(c => c.Units).SingleAsync(c => c.Id == commandId);
        int?[] ceilings = [.. MilitaryOrganisationDefaults.RanksForDomain(DomainType.Land).Take(ranksInUse).Select(rank => rank.MaxSoldiers)];

        command.Officers = OfficerChain.Build(DomainType.Land, ceilings, [.. command.Units.OrderBy(unit => unit.Id).Select(unit => new UnitToLead(unit, tag, DomainType.Land, SmallestFormation: 10))]);
        await context.SaveChangesAsync();
    }

    /// <summary>A named Command of Units of the sizes given.</summary>
    private async Task<(int CommandId, int[] UnitIds)> SeedCommandAsync(params int[] sizes)
    {
        int commandId;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var command = new Command { GameId = _gameId, OwnerPlayerId = _playerId, CampaignMapTileId = _tileId, Name = _COMMAND_NAME };
            context.Commands.Add(command);
            await context.SaveChangesAsync();
            commandId = command.Id;
        }

        await SeedOfficersAsync(commandId);

        List<int> unitIds = [];

        foreach (int size in sizes)
        {
            unitIds.Add(await SeedUnitAsync(size, commandId: commandId));
        }

        return (commandId, [.. unitIds]);
    }

    private async Task SeedCargoAsync(int unitId, long quantity)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var bank = new AssetBank { PlayerId = _playerId, Kind = AssetBankKind.Unit, UnitInstanceId = unitId };
        context.AssetBankBalances.Add(new AssetBankBalance { Bank = bank, AssetId = _hidesAssetId, Quantity = quantity });
        await context.SaveChangesAsync();
    }

    /// <summary>This test's Units, oldest first, so the seeded ones come before any the split created.</summary>
    private async Task<List<UnitInstance>> GetUnitsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitInstances
            .AsNoTracking()
            .Include(unit => unit.Command)
            .Where(unit => unit.GameId == _gameId && !_preExistingUnitIds.Contains(unit.Id))
            .OrderBy(unit => unit.Id)
            .ToListAsync();
    }

    private async Task<ForceOrder> GetOrderAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.ForceOrders.AsNoTracking().Include(order => order.Participants).SingleAsync(order => order.GameId == _gameId);
    }

    [Test, Description("Dividing whole Units creates none, and the second Command must still be saved; the first keeps its identity and name.")]
    public async Task ShouldGiveTheSecondHalfOfACommandANewCommandAsync()
    {
        (int commandId, int[] ids) = await SeedCommandAsync(10, 10, 10, 10);

        await SplitAsync(ids, [Kept(ids[0], 10), Kept(ids[1], 10)], [Kept(ids[2], 10), Kept(ids[3], 10)]);

        List<UnitInstance> units = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(units, Has.Count.EqualTo(4));
            Assert.That(units.Take(2).Select(unit => unit.CommandId), Is.All.EqualTo(commandId));
            Assert.That(units[0].Command!.Name, Is.EqualTo(_COMMAND_NAME));
            Assert.That(units[2].CommandId, Is.Not.EqualTo(commandId).And.EqualTo(units[3].CommandId));
            Assert.That((units[2].Command!.Name, units[2].Command!.OwnerPlayerId, units[2].Command!.CampaignMapTileId), Is.EqualTo(((string?)null, _playerId, _tileId)));
            Assert.That(units.Select(unit => unit.CampaignMovementRemaining), Is.All.Zero, "Splitting takes the whole turn, from uncut Units too.");
        }
    }

    [Test, Description("Every group is a Force, so each ends in one Command of its own and the first keeps the original, whether its Units are whole, cut or the remainder of a cut one.")]
    public async Task ShouldPutEveryGroupInItsOwnCommandAsync([Values(0, 1, 2)] int remainderPosition, [Values] bool isFirstOtherCut, [Values] bool isSecondOtherCut)
    {
        const int WHOLE = 10;
        const int COMPANY = 10;
        const int PLATOON = 50;

        (int commandId, int[] ids) = await SeedCommandAsync([PLATOON, .. new[] { isFirstOtherCut, isSecondOtherCut }.Where(isCut => isCut == false).Select(_ => WHOLE)]);
        var wholeUnitIds = new Queue<int>(ids.Skip(1));

        List<SplitFormationsPiece[]> groups = [.. new[] { isFirstOtherCut, isSecondOtherCut }
            .Select(isCut => isCut ? new[] { Cut(ids[0], COMPANY), Cut(ids[0], COMPANY) } : [Kept(wholeUnitIds.Dequeue(), WHOLE)])];
        int cutTroops = groups.SelectMany(group => group).Where(piece => piece.KeepsOriginal == false).Sum(piece => piece.Size);
        groups.Insert(remainderPosition, [Kept(ids[0], PLATOON - cutTroops)]);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        await context.Commands.Where(command => command.Id == commandId).ExecuteUpdateAsync(set => set
            .SetProperty(command => command.MovementMode, MovementMode.Stealth)
            .SetProperty(command => command.ActedMovementModes, MovementModes.ForcedMarch));

        await SplitAsync(ids, [.. groups]);

        List<UnitInstance> units = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                units.GroupBy(unit => unit.CommandId).Select(force => string.Join(",", force.Select(unit => unit.InitialStrength))),
                Is.EquivalentTo(groups.Select(group => string.Join(",", group.Select(piece => piece.Size)))),
                "The Units sharing a Command are exactly the groups.");
            Assert.That(
                units.Where(unit => unit.CommandId == commandId).Select(unit => unit.InitialStrength),
                Is.EqualTo(groups[0].Select(piece => piece.Size)),
                "The first group has the original Command.");
            Assert.That(
                units.Select(unit => (unit.Command?.OwnerPlayerId, unit.Command?.GameId, unit.Command?.CampaignMapTileId)),
                Is.All.EqualTo(((int?)_playerId, (int?)_gameId, (int?)_tileId)));
            Assert.That(units.Select(unit => unit.Command?.MovementMode), Is.All.EqualTo(MovementMode.Stealth), "Every Force keeps the original's mode.");
            Assert.That(units.Select(unit => unit.Command?.ActedMovementModes), Is.All.EqualTo(MovementModes.ForcedMarch), "Splitting does not hide what the original did.");
            Assert.That(await context.Commands.AnyAsync(command => command.GameId == _gameId && command.Units.Any() == false), Is.False, "No Command is left empty.");
        }
    }

    [Test, Description("Companies cut from one platoon stay separate Units that share their group's Command.")]
    public async Task ShouldKeepTwoCompaniesInOneGroupSeparateAsync()
    {
        int platoonId = await SeedUnitAsync(size: 50);

        await SplitAsync([platoonId], [Kept(platoonId, 30)], [Cut(platoonId, 10), Cut(platoonId, 10)]);

        List<UnitInstance> units = await GetUnitsAsync();
        ForceOrder order = await GetOrderAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(units.Select(unit => unit.InitialStrength), Is.EqualTo(new[] { 30, 10, 10 }));
            Assert.That(units[1].CommandId, Is.Not.EqualTo(units[0].CommandId).And.EqualTo(units[2].CommandId));
            Assert.That(order.CommandId, Is.EqualTo(units[0].CommandId));
        }
    }

    [Test, Description("Losses and wounded are shared by size, and nobody is created or lost.")]
    public async Task ShouldShareTheLossesAndTheWoundedAsync()
    {
        int platoonId = await SeedUnitAsync(size: 50, healthy: 35, injured: 5);

        await SplitAsync([platoonId], [Kept(platoonId, 40)], [Cut(platoonId, 10)]);

        List<UnitInstance> units = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(units.Select(unit => unit.HealthyCount + unit.InjuredCount), Is.EqualTo(new[] { 32, 8 }));
            Assert.That(units.Select(unit => unit.InitialStrength), Is.EqualTo(new[] { 40, 10 }));
            Assert.That(units.Sum(unit => unit.HealthyCount), Is.EqualTo(35));
            Assert.That(units.Sum(unit => unit.InjuredCount), Is.EqualTo(5));
        }
    }

    [Test, Description("Two requests can both read a Force before either saves, and dividing it twice would create troops.")]
    public async Task ShouldRefuseASplitOfAForceThatChangedAfterItWasReadAsync()
    {
        int platoonId = await SeedUnitAsync(size: 50);
        bool hasOverlapped = false;

        // The strategy is asked after the Unit is loaded, so a whole split made here overlaps the first one.
        _contextActionService
            .EvaluateActionAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), ForceActionType.SplitForce, Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                if (hasOverlapped == false)
                {
                    hasOverlapped = true;
                    await SplitAsync([platoonId], [Kept(platoonId, 40)], [Cut(platoonId, 10)]);
                }

                return ServiceResult<ForceActionAvailability>.Succeed(ForceActionAvailability.Available());
            });

        ServiceResultBase result = await HandleAsync([platoonId], [Kept(platoonId, 40)], [Cut(platoonId, 10)]);

        List<UnitInstance> units = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(units.Select(unit => unit.HealthyCount), Is.EqualTo(new[] { 40, 10 }));
        }
    }

    [Test, Description("An unled Unit is measured by the troops it has left, not the strength it was recruited at.")]
    public async Task ShouldDivideAnUnledUnitByTheTroopsItHasLeftAsync()
    {
        await SetLeadershipAsync(LeadershipModel.Unled);
        (int commandId, int[] ids) = await SeedCommandAsync(100);
        int settlerId = await SeedUnitAsync(size: 200, healthy: 150, commandId: commandId);

        await SplitAsync([ids[0], settlerId], [Kept(ids[0], 100), Kept(settlerId, 125)], [Cut(settlerId, 25)]);

        List<UnitInstance> units = await GetUnitsAsync();

        Assert.That(units.Select(unit => unit.HealthyCount), Is.EqualTo(new[] { 100, 125, 25 }));
    }

    [Test, Description("Dividing a lone unled Unit creates and loses no troops, wounded or cargo, and the leftover troops stay with one group.")]
    public async Task ShouldShareOutALoneUnledUnitAsync([Values(100, 115)] int troops, [Values(0, 13)] int injured)
    {
        const long CARGO_PER_HEALTHY_TROOP = 400;

        int settlerId = await SeedLoneUnledUnitAsync(troops, injured);
        await SeedCargoAsync(settlerId, (troops - injured) * CARGO_PER_HEALTHY_TROOP);

        await SplitAsync([settlerId], [Kept(settlerId, 25)], [Cut(settlerId, 25), Cut(settlerId, 25)], [Cut(settlerId, troops - 75)]);

        List<UnitInstance> units = await GetUnitsAsync();
        int[] unitIds = [.. units.Select(unit => unit.Id)];
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Dictionary<int, long> cargoByUnitId = await context.AssetBankBalances
            .Include(balance => balance.Bank)
            .Where(balance => balance.Bank.UnitInstanceId != null && unitIds.Contains(balance.Bank.UnitInstanceId.Value))
            .ToDictionaryAsync(balance => balance.Bank.UnitInstanceId!.Value, balance => balance.Quantity);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(units.Single(unit => unit.Id == settlerId).InitialStrength, Is.EqualTo(25), "The original carries on as the piece that keeps it.");
            Assert.That(units.Select(unit => unit.InitialStrength), Is.EquivalentTo(new[] { 25, 50, troops - 75 }));
            Assert.That(units.Select(unit => unit.HealthyCount + unit.InjuredCount), Is.EqualTo(units.Select(unit => unit.InitialStrength)));
            Assert.That(units.Sum(unit => unit.InjuredCount), Is.EqualTo(injured));
            Assert.That(units.Select(unit => unit.InjuredCount - ((double)injured * unit.InitialStrength / troops)), Is.All.InRange(-1d, 1d), "The wounded are shared by size.");
            Assert.That(units.Select(unit => unit.CampaignMovementRemaining), Is.All.Zero);
            Assert.That(cargoByUnitId, Is.EquivalentTo(units.ToDictionary(unit => unit.Id, unit => unit.HealthyCount * CARGO_PER_HEALTHY_TROOP)));
        }
    }

    [Test, Description("The order names the original Force, every new Unit has a Created row, and whoever had spotted the Force has spotted each part.")]
    public async Task ShouldRecordTheSplitOfALoneUnledUnitAsync()
    {
        int settlerId = await SeedLoneUnledUnitAsync(troops: 100);
        int commandId = (await GetUnitsAsync()).Single().CommandId;

        await using (AscendantEmpireContext arrange = await DbFactory.CreateDbContextAsync())
        {
            arrange.PlayerSpottedForces.Add(new PlayerSpottedForce
            {
                GameId = _gameId,
                PlayerId = _otherPlayerId,
                CommandId = commandId,
                SpottedAtRound = 1,
                SpottedAtTurnSequence = 3
            });
            await arrange.SaveChangesAsync();
        }

        await SplitAsync([settlerId], [Kept(settlerId, 50)], [Cut(settlerId, 25)], [Cut(settlerId, 25)]);

        List<UnitInstance> units = await GetUnitsAsync();
        int[] newUnitIds = [.. units.Select(unit => unit.Id).Where(id => id != settlerId)];
        ForceOrder order = await GetOrderAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<PlayerSpottedForce> spotted = await context.PlayerSpottedForces.AsNoTracking().Where(row => row.GameId == _gameId).ToListAsync();
        List<int> createdUnitIds = await context.MovementHistory
            .Where(row => row.EventType == ForceHistoryEventType.Created && newUnitIds.Contains(row.UnitInstanceId))
            .Select(row => row.UnitInstanceId)
            .ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(newUnitIds, Has.Length.EqualTo(2));
            Assert.That((order.OrderType, order.OrderStatus), Is.EqualTo((ForceOrderType.SplitForce, ForceOrderStatus.Completed)));
            Assert.That(order.CommandId, Is.EqualTo(commandId));
            Assert.That(order.Participants.Select(participant => participant.UnitInstanceId), Is.EquivalentTo(units.Select(unit => unit.Id)));
            Assert.That(createdUnitIds, Is.EquivalentTo(newUnitIds));
            Assert.That(units.Select(unit => unit.CommandId), Is.Unique);
            Assert.That(units.Select(unit => unit.CommandId), Is.SubsetOf(spotted.Select(row => row.CommandId)));
            Assert.That(spotted.Select(row => (row.PlayerId, row.SpottedAtRound, row.SpottedAtTurnSequence)), Is.All.EqualTo((_otherPlayerId, 1, 3)));
        }
    }

    [Test, Description("Every part of a divided Unit is the same people, so status, nationality and the control clock carry into each one.")]
    public async Task ShouldCarryTheCohortIntoEveryPieceAsync([Values] LeadershipModel leadershipModel)
    {
        await SetLeadershipAsync(leadershipModel);
        int unitId = await SeedUnitAsync(size: 100);
        int slavesAssetId;

        await using (AscendantEmpireContext arrange = await DbFactory.CreateDbContextAsync())
        {
            slavesAssetId = await arrange.Assets.Where(asset => asset.Code == "Society.ForeignPopulation.Subjugated.Slaves").Select(asset => asset.Id).SingleAsync();

            UnitInstance unit = await arrange.UnitInstances.SingleAsync(candidate => candidate.Id == unitId);
            unit.PopulationAssetId = slavesAssetId;
            unit.NationalityPlayerId = _otherPlayerId;
            unit.ControlledSinceRound = 4;
            await arrange.SaveChangesAsync();
        }

        await SplitAsync([unitId], [Kept(unitId, 50)], [Cut(unitId, 50)]);

        List<UnitInstance> units = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(units, Has.Count.EqualTo(2));
            Assert.That(units.Select(unit => (unit.PopulationAssetId, unit.NationalityPlayerId, unit.ControlledSinceRound)), Is.All.EqualTo((slavesAssetId, _otherPlayerId, 4)));
        }
    }

    /// <summary>A settler party by itself, in a Command of its own.</summary>
    private async Task<int> SeedLoneUnledUnitAsync(int troops, int injured = 0)
    {
        await SetLeadershipAsync(LeadershipModel.Unled);

        return await SeedUnitAsync(troops, injured: injured);
    }

    [Test, Description("Base groups have no commanders to keep them apart, so those sent to one Force become one Unit.")]
    public async Task ShouldJoinUnledBaseGroupsInTheSameForceAsync()
    {
        await SetLeadershipAsync(LeadershipModel.Unled);
        (int commandId, int[] ids) = await SeedCommandAsync(100, 100);

        await SplitAsync(ids, [Kept(ids[0], 50), Kept(ids[1], 100)], [Cut(ids[0], 25), Cut(ids[0], 25)]);

        List<UnitInstance> units = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(units.Select(unit => unit.InitialStrength), Is.EqualTo(new[] { 50, 100, 50 }));
            Assert.That(units.Take(2).Select(unit => unit.CommandId), Is.All.EqualTo(commandId));
            Assert.That(units[2].CommandId, Is.Not.EqualTo(commandId));
        }
    }

    [Test, Description("The order names the Command, with the first group as what carried on and the rest as what the split produced.")]
    public async Task ShouldRecordTheSplitOfACommandAsync()
    {
        (int commandId, int[] ids) = await SeedCommandAsync(50, 10);

        await SplitAsync(ids, [Kept(ids[0], 40)], [Kept(ids[1], 10), Cut(ids[0], 10)]);

        List<UnitInstance> units = await GetUnitsAsync();
        ForceOrder order = await GetOrderAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((order.OrderType, order.OrderStatus), Is.EqualTo((ForceOrderType.SplitForce, ForceOrderStatus.Completed)));
            Assert.That(order.CommandId, Is.EqualTo(commandId));
            Assert.That(order.Participants.Where(p => p.Role == ForceOrderParticipantRole.Primary).Select(p => p.UnitInstanceId), Is.EqualTo(new[] { ids[0] }));
            Assert.That(order.Participants.Where(p => p.Role == ForceOrderParticipantRole.Result).Select(p => p.UnitInstanceId), Is.EquivalentTo(new[] { ids[1], units[2].Id }));
        }
    }

    [Test, Description("A Player who had spotted the Command has spotted every Force it became, or splitting would be a way to vanish.")]
    public async Task ShouldKeepEveryResultingForceSpottedAsync()
    {
        (int commandId, int[] ids) = await SeedCommandAsync(10, 10, 10, 10);

        await using (AscendantEmpireContext arrange = await DbFactory.CreateDbContextAsync())
        {
            arrange.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _gameId, PlayerId = _otherPlayerId, CommandId = commandId, SpottedAtRound = 1, SpottedAtTurnSequence = 3 });
            await arrange.SaveChangesAsync();
        }

        await SplitAsync(ids, [Kept(ids[0], 10), Kept(ids[1], 10)], [Kept(ids[2], 10)], [Kept(ids[3], 10)]);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<PlayerSpottedForce> rows = await context.PlayerSpottedForces.AsNoTracking().Where(row => row.GameId == _gameId).ToListAsync();
        IEnumerable<int> resultingCommandIds = (await GetUnitsAsync()).Select(unit => unit.CommandId).Distinct();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows.Select(row => row.CommandId), Is.EquivalentTo(resultingCommandIds));
            Assert.That(rows.Select(row => (row.PlayerId, row.SpottedAtRound, row.SpottedAtTurnSequence)), Is.All.EqualTo((_otherPlayerId, 1, 3)));
        }
    }

    [Test, Description("Only a Unit that is cut shares its cargo; the one beside it keeps its own.")]
    public async Task ShouldShareOnlyTheCargoOfTheUnitThatIsCutAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(50, 10);
        await SeedCargoAsync(ids[0], 20_000);
        await SeedCargoAsync(ids[1], 7_000);

        await SplitAsync(ids, [Kept(ids[0], 40), Kept(ids[1], 10)], [Cut(ids[0], 10)]);

        int newUnitId = (await GetUnitsAsync())[2].Id;
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Dictionary<int, long> quantityByUnitId = await context.AssetBankBalances
            .Include(balance => balance.Bank)
            .Where(balance => balance.Bank.UnitInstanceId == ids[0] || balance.Bank.UnitInstanceId == ids[1] || balance.Bank.UnitInstanceId == newUnitId)
            .ToDictionaryAsync(balance => balance.Bank.UnitInstanceId!.Value, balance => balance.Quantity);

        Assert.That(quantityByUnitId, Is.EquivalentTo(new Dictionary<int, long> { [ids[0]] = 16_000, [ids[1]] = 7_000, [newUnitId] = 4_000 }));
    }

    [Test, Description("The officers a Command had are the ones its parts have: one commander each, everybody under a superior in their own Command, and every soldier still led.")]
    public async Task ShouldShareTheOfficersBetweenTheNewCommandsAsync([Values(10, 30, 40)] int cutFromFirst, [Values(0, 10)] int cutFromSecond, [Values] bool isCommanderLeaving)
    {
        (int commandId, int[] ids) = await SeedCommandAsync(100, 50);
        await AppointChainAsync(commandId, ranksInUse: 2);
        List<CommandOfficer> before = await GetOfficersAsync();

        SplitFormationsPiece[] remainder = [Kept(ids[0], 100 - cutFromFirst), Kept(ids[1], 50 - cutFromSecond)];
        SplitFormationsPiece[] detachment = [Cut(ids[0], cutFromFirst), .. cutFromSecond > 0 && cutFromFirst + cutFromSecond <= 44 ? [Cut(ids[1], cutFromSecond)] : Array.Empty<SplitFormationsPiece>()];

        if (detachment.Length == 1)
        {
            remainder[1] = Kept(ids[1], 50);
        }

        await SplitAsync(ids, isCommanderLeaving ? [detachment, remainder] : [remainder, detachment]);

        List<CommandOfficer> after = await GetOfficersAsync();
        List<UnitInstance> units = await GetUnitsAsync();
        Dictionary<int, int> commandIdByOfficerId = after.ToDictionary(officer => officer.Id, officer => officer.CommandId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(after.Select(officer => (officer.Id, officer.Level)), Is.EqualTo(before.Select(officer => (officer.Id, officer.Level))));
            Assert.That(after.Where(officer => officer.SuperiorOfficerId is null).Select(officer => officer.CommandId), Is.EquivalentTo(units.Select(unit => unit.CommandId).Distinct()));
            Assert.That(after.Where(officer => officer.SuperiorOfficerId is not null).Select(officer => commandIdByOfficerId[officer.SuperiorOfficerId!.Value] == officer.CommandId), Is.All.True);

            Assert.That(
                after.SelectMany(officer => officer.Units.Select(led => (officer.CommandId, led.UnitInstanceId, led.Troops)))
                    .GroupBy(led => (led.CommandId, led.UnitInstanceId))
                    .Select(led => (led.Key.CommandId, led.Key.UnitInstanceId, led.Sum(part => part.Troops))),
                Is.EquivalentTo(units.Select(unit => (unit.CommandId, unit.Id, unit.InitialStrength))));
        }
    }

    [Test, Description("The split is refused for each Force no officer can lead, named as the dialog numbers it, whatever the toolbar said.")]
    public async Task ShouldRefuseAForceWithNoOfficerToLeadItAsync()
    {
        (int commandId, int[] ids) = await SeedCommandAsync(10, 10, 10);
        await AppointChainAsync(commandId, ranksInUse: 1);

        ServiceResultBase result = await AssertRefusedAsync(ids, "No officer can lead force 2.", [Kept(ids[0], 10)], [Kept(ids[1], 10)], [Kept(ids[2], 10)]);

        Assert.That(result.Errors, Has.Some.Contains("No officer can lead force 3."));
    }

    private async Task<List<CommandOfficer>> GetOfficersAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CommandOfficers.AsNoTracking().Include(officer => officer.Units).Where(officer => officer.Command.GameId == _gameId).OrderBy(officer => officer.Id).ToListAsync();
    }

    [Test, Description("One group is the Force as it stands.")]
    public async Task ShouldRefuseASingleGroupAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10);

        await AssertRefusedAsync(ids, "A split must produce at least 2 forces.", [Kept(ids[0], 10), Kept(ids[1], 10)]);
    }

    [Test, Description("A Force with nobody in it is not a Force.")]
    public async Task ShouldRefuseAnEmptyGroupAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10);

        await AssertRefusedAsync(ids, "Every force must have at least one unit.", [Kept(ids[0], 10), Kept(ids[1], 10)], []);
    }

    [Test, Description("A negative size could balance an oversized one, and so add up.")]
    public async Task ShouldRefuseANegativeSizeAsync()
    {
        int platoonId = await SeedUnitAsync(size: 50);

        await AssertRefusedAsync([platoonId], "Every piece must be larger than zero.", [Kept(platoonId, 60)], [Cut(platoonId, -10)]);
    }

    [Test, Description("A Unit of the Command left out of the order would be left out of the split without the Player being told.")]
    public async Task ShouldRefuseToLeaveOutAUnitOfTheCommandAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10, 10);

        await AssertRefusedAsync([ids[0], ids[1]], "The split must cover the whole force.", [Kept(ids[0], 10)], [Kept(ids[1], 10)]);
    }

    [Test, Description("A listed Unit that no piece names would vanish from the division.")]
    public async Task ShouldRefuseToLeaveAListedUnitOutOfTheGroupsAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10, 10);

        await AssertRefusedAsync(ids, "The split must cover the whole force.", [Kept(ids[0], 10)], [Kept(ids[1], 10)]);
    }

    [Test, Description("Splitting must not double as a way to combine Forces.")]
    public async Task ShouldRefuseAUnitFromAnotherForceAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10);
        int strangerId = await SeedUnitAsync();

        await AssertRefusedAsync([.. ids, strangerId], "The split must cover the whole force.", [Kept(ids[0], 10)], [Kept(ids[1], 10), Kept(strangerId, 10)]);
    }

    [Test, Description("Pieces that do not add up would create or lose troops.")]
    public async Task ShouldRefusePiecesThatDoNotAddUpAsync()
    {
        int platoonId = await SeedUnitAsync(size: 50);

        await AssertRefusedAsync([platoonId], "must add up to its full size of 50", [Kept(platoonId, 30)], [Cut(platoonId, 10)]);
    }

    [Test, Description("A Unit cannot be left standing with nobody in it.")]
    public async Task ShouldRefuseAPieceWithNoTroopsAsync()
    {
        int platoonId = await SeedUnitAsync(size: 50, healthy: 1);

        await AssertRefusedAsync([platoonId], "troops are left to divide it that way", [Kept(platoonId, 40)], [Cut(platoonId, 10)]);
    }

    [Test, Description("The toolbar's rules are run again on fresh state, and refuse in the same words.")]
    public async Task ShouldRefuseInTheStrategysOwnWordsAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10);
        TheStrategySays(ForceActionAvailability.Blocked(["Settler is in battle."]));

        await AssertRefusedAsync(ids, "Settler is in battle.", [Kept(ids[0], 10)], [Kept(ids[1], 10)]);
    }

    [Test, Description("Another Player's Unit cannot be reorganised.")]
    public async Task ShouldForbidSplittingAnotherPlayersUnitAsync()
    {
        int unitId = await SeedUnitAsync(size: 50, playerId: _otherPlayerId);

        ServiceResultBase result = await AssertRefusedAsync([unitId], "does not belong to you", [Kept(unitId, 40)], [Cut(unitId, 10)]);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
    }

    [Test, Description("A Unit that is not in the game is not found, rather than a fault in the division.")]
    public async Task ShouldNotFindAnUnknownUnitAsync()
    {
        ServiceResultBase result = await AssertRefusedAsync([999_999], "not in this game", [Kept(999_999, 40)], [Cut(999_999, 10)]);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("The toolbar never checks whose turn it is, so the order has to.")]
    public async Task ShouldForbidSplittingOnAnotherPlayersTurnAsync()
    {
        (_, int[] ids) = await SeedCommandAsync(10, 10);
        ItIsTheTurnOf(_otherPlayerId, playerTurnId: 1);

        ServiceResultBase result = await AssertRefusedAsync(ids, expectedError: null, [Kept(ids[0], 10)], [Kept(ids[1], 10)]);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
    }

    /// <summary>Asserts the split fails and leaves every Unit as it was.</summary>
    private async Task<ServiceResultBase> AssertRefusedAsync(IReadOnlyCollection<int> unitIds, string? expectedError, params SplitFormationsPiece[][] groups)
    {
        List<UnitInstance> before = await GetUnitsAsync();
        ServiceResultBase result = await HandleAsync(unitIds, groups);
        List<UnitInstance> after = await GetUnitsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(after.Select(Describe), Is.EqualTo(before.Select(Describe)));

            if (expectedError is not null)
            {
                Assert.That(result.Errors, Has.Some.Contains(expectedError));
            }
        }

        return result;

        static (int, int?, int, int, int, long) Describe(UnitInstance unit)
        {
            return (unit.Id, unit.CommandId, unit.InitialStrength, unit.HealthyCount, unit.InjuredCount, unit.CampaignMovementRemaining);
        }
    }
}
