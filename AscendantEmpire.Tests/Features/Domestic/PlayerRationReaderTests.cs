using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Tests.Features.Domestic;

/// <summary>
/// Tests for <see cref="PlayerRationReader"/>: that each Player reads their own rations, and a full one wherever they have set none.
/// </summary>
/// <remarks>
/// On the in-memory tier: LINQ reads only. Nothing checks the Players or Assets exist, so none are seeded.
/// </remarks>
[TestFixture]
internal class PlayerRationReaderTests : InMemoryTestBase
{
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;
    private const int _THIRD_PLAYER_ID = 4;
    private const int _CIVILIANS_ASSET_ID = 10;
    private const int _SLAVES_ASSET_ID = 11;
    private const int _INTERNED_ASSET_ID = 12;

    private readonly PlayerRationReader _reader = new();

    [Test, Description("No row means a full ration, so a Player who has set nothing feeds everyone as before rations existed.")]
    public async Task ShouldReturnAFullRationWhenThePlayerHasSetNoneAsync()
    {
        PlayerRations rations = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rations.ForceRation, Is.EqualTo(Ration.Full));
            Assert.That(rations.For(_CIVILIANS_ASSET_ID, _PLAYER_ID), Is.EqualTo(Ration.Full));
        }
    }

    [Test, Description("A ration is keyed on status and nationality together, so Slaves of one Player on a half ration leave Slaves of another and Interned of the same at full.")]
    public async Task ShouldReturnTheStoredRationForThatStatusAndNationalityOnlyAsync()
    {
        await AddAsync(_PLAYER_ID, _SLAVES_ASSET_ID, _OTHER_PLAYER_ID, Ration.Half);
        await AddEdictsAsync(_PLAYER_ID, Ration.ThreeQuarters);

        PlayerRations rations = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rations.For(_SLAVES_ASSET_ID, _OTHER_PLAYER_ID), Is.EqualTo(Ration.Half));
            Assert.That(rations.For(_SLAVES_ASSET_ID, _THIRD_PLAYER_ID), Is.EqualTo(Ration.Full));
            Assert.That(rations.For(_INTERNED_ASSET_ID, _OTHER_PLAYER_ID), Is.EqualTo(Ration.Full));
            Assert.That(rations.ForceRation, Is.EqualTo(Ration.ThreeQuarters));
        }
    }

    [Test, Description("A ration belongs to the holder, so another Player's rations never feed this Player's people or Forces.")]
    public async Task ShouldNotApplyAnotherPlayersRationsAsync()
    {
        await AddAsync(_OTHER_PLAYER_ID, _CIVILIANS_ASSET_ID, _PLAYER_ID, Ration.Quarter);
        await AddEdictsAsync(_OTHER_PLAYER_ID, Ration.Quarter);

        IReadOnlyDictionary<int, PlayerRations> rationsByPlayerId = await ReadManyAsync(_PLAYER_ID, _OTHER_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rationsByPlayerId[_PLAYER_ID].For(_CIVILIANS_ASSET_ID, _PLAYER_ID), Is.EqualTo(Ration.Full));
            Assert.That(rationsByPlayerId[_PLAYER_ID].ForceRation, Is.EqualTo(Ration.Full));
            Assert.That(rationsByPlayerId[_OTHER_PLAYER_ID].ForceRation, Is.EqualTo(Ration.Quarter));
        }
    }

    private async Task<PlayerRations> ReadAsync(int playerId)
    {
        return (await ReadManyAsync(playerId))[playerId];
    }

    private async Task<IReadOnlyDictionary<int, PlayerRations>> ReadManyAsync(params int[] playerIds)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _reader.GetRationsAsync(context, playerIds);
    }

    private async Task AddAsync(int playerId, int assetId, int nationalityPlayerId, Ration ration)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerPopulationRations.Add(new PlayerPopulationRation { PlayerId = playerId, AssetId = assetId, NationalityPlayerId = nationalityPlayerId, Ration = ration });

        await context.SaveChangesAsync();
    }

    private async Task AddEdictsAsync(int playerId, Ration forceRation)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerEdicts.Add(new PlayerEdicts { PlayerId = playerId, ForceRation = forceRation });

        await context.SaveChangesAsync();
    }
}
