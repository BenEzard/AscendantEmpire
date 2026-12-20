using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Features.Diplomacy.Handlers;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Turns.Services;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="AnswerEncounterHandler"/>, which records that a Player chose to stay put beside an enemy.
/// </summary>
[TestFixture]
internal class AnswerEncounterHandlerTests : EncounterTestBase
{
    private AnswerEncounterHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _handler = new AnswerEncounterHandler(
            NullLogger<AnswerEncounterHandler>.Instance,
            DbFactory,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, CampaignTurnService),
            new EncounterAnswerWriter());
    }

    [Test, Description("One dialog covers the whole tile, so one answer does too.")]
    public async Task ShouldAnswerForEverySpottedForceOnTheTileAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);
        await AddForceAsync(SECOND_ENEMY_FORCE_ID, SECOND_ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, SECOND_ENEMY_FORCE_ID);

        ServiceResultBase result = await AnswerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(await GetAnswerAsync(ENEMY_FORCE_ID), Is.EqualTo(ROUND));
            Assert.That(await GetAnswerAsync(SECOND_ENEMY_FORCE_ID), Is.EqualTo(ROUND));
        }
    }

    [Test, Description("The dialog may be answered from a stale screen, and a hidden Force still there must be refused in the same words as an empty tile.")]
    public async Task ShouldRefuseWhenNoSpottedEnemyIsThereAnyMoreAsync()
    {
        ServiceResultBase empty = await AnswerAsync();

        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);

        ServiceResultBase hidden = await AnswerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(empty.HasSucceeded, Is.False);
            Assert.That(empty.Errors, Is.EqualTo(new[] { "They are no longer here." }));
            Assert.That(hidden.Errors, Is.EqualTo(empty.Errors));
        }
    }

    [Test, Description("An answer is about the enemies on one tile, so one spotted elsewhere is still to be asked about.")]
    public async Task ShouldNotAnswerForForcesOnOtherTilesAsync()
    {
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);
        await AddForceAsync(SECOND_ENEMY_FORCE_ID, ENEMY_PLAYER_ID, OTHER_TILE_ID);
        await SpotAsync(PLAYER_ID, SECOND_ENEMY_FORCE_ID);

        await AnswerAsync();

        Assert.That(await GetAnswerAsync(SECOND_ENEMY_FORCE_ID), Is.Null);
    }

    [Test, Description("The dialog belongs to the Player's own Turn, so an answer arriving after it has ended changes nothing.")]
    public async Task ShouldRefuseOutsideThePlayersOwnTurnAsync()
    {
        GivenTurnOf(ENEMY_PLAYER_ID);
        await AddForceAsync(ENEMY_FORCE_ID, ENEMY_PLAYER_ID);
        await SpotAsync(PLAYER_ID, ENEMY_FORCE_ID);

        ServiceResultBase result = await AnswerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(await GetAnswerAsync(ENEMY_FORCE_ID), Is.Null);
        }
    }

    private Task<ServiceResultBase> AnswerAsync()
    {
        return _handler.Handle(new AnswerEncounterRequest(GAME_ID, PLAYER_ID, TILE_ID), CancellationToken.None);
    }
}
