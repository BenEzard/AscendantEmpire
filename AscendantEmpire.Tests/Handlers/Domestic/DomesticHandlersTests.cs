using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Domestic.Handlers;
using AscendantEmpire.BackendContracts.Domestic.GetEdicts;
using AscendantEmpire.BackendContracts.Domestic.SaveEdicts;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Handlers.Domestic;

/// <summary>
/// Tests for the Domestic Advisor's edicts handlers: which groups the Edicts page lists, and which rations a save accepts.
/// </summary>
/// <remarks>
/// The handlers enforce their rules in code over plain LINQ, so the in-memory tier suffices. The player holds a Settlement bank of their own Civilians, Slaves of
/// the other player captured in two different Rounds, and Interned of the other player.
/// </remarks>
[TestFixture]
internal class DomesticHandlersTests : InMemoryTestBase
{
    private const int _CIVILIANS_ASSET_ID = 900;
    private const int _SLAVES_ASSET_ID = 901;
    private const int _INTERNED_ASSET_ID = 902;
    private const int _PRISONERS_ASSET_ID = 903;
    private const int _WOOD_ASSET_ID = 904;

    private int _playerId;
    private int _otherPlayerId;
    private int _otherGamePlayerId;

    [SetUp]
    public async Task SeedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Assets.AddRange(
            BuildAsset(_CIVILIANS_ASSET_ID, PopulationAssetCodes.CIVILIANS, "Civilians"),
            BuildAsset(_SLAVES_ASSET_ID, PopulationAssetCodes.SLAVES, "Slaves"),
            BuildAsset(_INTERNED_ASSET_ID, PopulationAssetCodes.INTERNED, "Interned"),
            BuildAsset(_PRISONERS_ASSET_ID, PopulationAssetCodes.PRISONERS_OF_WAR, "Prisoners of War"),
            BuildAsset(_WOOD_ASSET_ID, "Materials.Wood", "Wood"));

        GameIndex game = BuildGame("Edicts");
        GameIndex otherGame = BuildGame("Elsewhere");
        context.GameIndex.AddRange(game, otherGame);
        await context.SaveChangesAsync();

        Player player = BuildPlayer(game.Id, "Testers");
        Player otherPlayer = BuildPlayer(game.Id, "Others");
        Player otherGamePlayer = BuildPlayer(otherGame.Id, "Strangers");
        context.Players.AddRange(player, otherPlayer, otherGamePlayer);
        await context.SaveChangesAsync();

        _playerId = player.Id;
        _otherPlayerId = otherPlayer.Id;
        _otherGamePlayerId = otherGamePlayer.Id;

        context.AssetBanks.Add(new AssetBank
        {
            PlayerId = _playerId,
            Kind = AssetBankKind.Settlement,
            SettlementId = 1,
            NetworkKey = Guid.NewGuid(),
            PopulationSegments =
            [
                new PopulationSegment { AssetId = _CIVILIANS_ASSET_ID, NationalityPlayerId = _playerId, HealthyCount = 100 },
                new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = _otherPlayerId, ControlledSinceRound = 1, HealthyCount = 20 },
                new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = _otherPlayerId, ControlledSinceRound = 3, HealthyCount = 5 },
                new PopulationSegment { AssetId = _INTERNED_ASSET_ID, NationalityPlayerId = _otherPlayerId, ControlledSinceRound = 2, HealthyCount = 7 }
            ]
        });

        await context.SaveChangesAsync();
    }

    [Test, Description("No row means a full ration, so a player who has set nothing sees every group, and their Forces, at full.")]
    public async Task ShouldListEveryGroupAtAFullRationWhenNoneIsSetAsync()
    {
        GetEdictsResult edicts = await GetAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(edicts.ForceRation, Is.EqualTo(Ration.Full));
            Assert.That(edicts.Populations.Select(row => row.Ration), Is.All.EqualTo(Ration.Full));
            Assert.That(edicts.Populations.First().IsCivilians, Is.True, "Civilians lead the page.");
            Assert.That(edicts.Populations.First().NationalityPlayerId, Is.EqualTo(_playerId));
        }
    }

    [Test, Description("A ration covers a status and nationality whatever Round they were taken in, so two captures of the same Slaves are one row on the page.")]
    public async Task ShouldListEachHeldSubjugatedStatusAndNationalityOnceAsync()
    {
        GetEdictsResult edicts = await GetAsync();

        PopulationRationView[] subjugated = [.. edicts.Populations.Where(row => row.IsCivilians == false)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(subjugated.Select(row => (row.AssetId, row.NationalityPlayerId)), Is.EqualTo(new[] { (_SLAVES_ASSET_ID, _otherPlayerId), (_INTERNED_ASSET_ID, _otherPlayerId) }));
            Assert.That(subjugated[0].AssetName, Is.EqualTo("Slaves"));
            Assert.That(subjugated[0].NationalityName, Is.EqualTo("Others"));
        }
    }

    [Test, Description("The page shows the people a player holds now, so a stored ration for a group no longer held is kept but not listed.")]
    public async Task ShouldHideAStoredRationForAGroupNoLongerHeldAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.PlayerPopulationRations.Add(new PlayerPopulationRation { PlayerId = _playerId, AssetId = _PRISONERS_ASSET_ID, NationalityPlayerId = _otherPlayerId, Ration = Ration.Half });
            await context.SaveChangesAsync();
        }

        GetEdictsResult edicts = await GetAsync();

        Assert.That(edicts.Populations.Any(row => row.AssetId == _PRISONERS_ASSET_ID), Is.False);
    }

    [Test, Description("A save writes every ration named and a second save changes the same rows, since a player states one ration per group and one for their Forces.")]
    public async Task ShouldSaveAndReadBackEveryRationAsync()
    {
        await SaveAsync(Ration.Half, (_CIVILIANS_ASSET_ID, _playerId, Ration.ThreeQuarters), (_SLAVES_ASSET_ID, _otherPlayerId, Ration.Quarter));
        ServiceResultBase second = await SaveAsync(Ration.Generous, (_SLAVES_ASSET_ID, _otherPlayerId, Ration.Half));

        GetEdictsResult edicts = await GetAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(edicts.ForceRation, Is.EqualTo(Ration.Generous));
            Assert.That(edicts.Populations.Single(row => row.AssetId == _CIVILIANS_ASSET_ID).Ration, Is.EqualTo(Ration.ThreeQuarters));
            Assert.That(edicts.Populations.Single(row => row.AssetId == _SLAVES_ASSET_ID).Ration, Is.EqualTo(Ration.Half));
            Assert.That(edicts.Populations.Single(row => row.AssetId == _INTERNED_ASSET_ID).Ration, Is.EqualTo(Ration.Full));
            Assert.That(await context.PlayerPopulationRations.CountAsync(), Is.EqualTo(2));
            Assert.That(await context.PlayerEdicts.CountAsync(), Is.EqualTo(1));
        }
    }

    [Test, Description("Only the statuses people are held under take a ration, so naming any other asset is refused and nothing is saved.")]
    public async Task ShouldRefuseWhenTheAssetIsNotAPopulationStatusAsync()
    {
        await AssertRefusedAsync(Ration.Half, (_WOOD_ASSET_ID, _playerId, Ration.Half));
    }

    [Test, Description("A player's Civilians are their own people, so a Civilians ration naming another nationality is refused and nothing is saved.")]
    public async Task ShouldRefuseWhenCiviliansNameAnotherNationalityAsync()
    {
        await AssertRefusedAsync(Ration.Half, (_CIVILIANS_ASSET_ID, _otherPlayerId, Ration.Half));
    }

    [Test, Description("Nobody can subjugate their own people, so a subjugated ration naming the player's own nationality is refused and nothing is saved.")]
    public async Task ShouldRefuseWhenASubjugatedGroupIsThePlayersOwnPeopleAsync()
    {
        await AssertRefusedAsync(Ration.Half, (_SLAVES_ASSET_ID, _playerId, Ration.Half));
    }

    [Test, Description("A nationality is a player of the same game, so one from another game, or no player at all, is refused and nothing is saved.")]
    public async Task ShouldRefuseWhenTheNationalityIsNotAPlayerInTheGameAsync()
    {
        await AssertRefusedAsync(Ration.Half, (_SLAVES_ASSET_ID, _otherGamePlayerId, Ration.Half));
        await AssertRefusedAsync(Ration.Half, (_SLAVES_ASSET_ID, 99_999, Ration.Half));
    }

    [Test, Description("Only the five ration steps exist, so an undefined value for the Forces or a group is refused and nothing is saved.")]
    public async Task ShouldRefuseAnUndefinedRationAsync()
    {
        await AssertRefusedAsync((Ration)60);
        await AssertRefusedAsync(Ration.Full, (_SLAVES_ASSET_ID, _otherPlayerId, (Ration)0));
    }

    [Test, Description("A player states one ration per group, so a save naming the same group twice is refused rather than one of them silently winning.")]
    public async Task ShouldRefuseAGroupNamedTwiceAsync()
    {
        await AssertRefusedAsync(Ration.Full, (_SLAVES_ASSET_ID, _otherPlayerId, Ration.Half), (_SLAVES_ASSET_ID, _otherPlayerId, Ration.Quarter));
    }

    private async Task AssertRefusedAsync(Ration forceRation, params (int AssetId, int NationalityPlayerId, Ration Ration)[] populations)
    {
        ServiceResultBase result = await SaveAsync(forceRation, populations);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Is.Not.Empty);
            Assert.That(await context.PlayerPopulationRations.AnyAsync(), Is.False);
            Assert.That(await context.PlayerEdicts.AnyAsync(), Is.False);
        }
    }

    private async Task<GetEdictsResult> GetAsync()
    {
        ServiceResult<GetEdictsResult> result = await new GetEdictsHandler(DbFactory).Handle(new GetEdictsRequest(_playerId), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));

        return result.SuccessValue!;
    }

    private async Task<ServiceResultBase> SaveAsync(Ration forceRation, params (int AssetId, int NationalityPlayerId, Ration Ration)[] populations)
    {
        var edicts = new SaveEdictsDto
        {
            ForceRation = forceRation,
            Populations = [.. populations.Select(row => new SavePopulationRationDto { AssetId = row.AssetId, NationalityPlayerId = row.NationalityPlayerId, Ration = row.Ration })]
        };

        var handler = new SaveEdictsHandler(NullLogger<SaveEdictsHandler>.Instance, DbFactory);

        return await handler.Handle(new SaveEdictsRequest(_playerId, edicts), CancellationToken.None);
    }

    private static Asset BuildAsset(int id, string code, string displayName)
    {
        return new Asset { Id = id, Code = code, DisplayName = displayName, IconPath = "/icon.png", IsGradedAsset = false, SortOrder = id, AssetMetaCategoryId = 1, StorageClassId = 1 };
    }

    private static GameIndex BuildGame(string name)
    {
        return new GameIndex
        {
            GameName = name,
            CampaignMapIndexId = 0,
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 0,
            BattleMapSize = 50
        };
    }

    private static Player BuildPlayer(int gameId, string factionName)
    {
        return new Player
        {
            GameId = gameId,
            RulerTitle = "King",
            RulerName = $"{factionName} Ruler",
            FactionName = factionName,
            PeopleName = factionName,
            Demonym = factionName,
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active
        };
    }
}
