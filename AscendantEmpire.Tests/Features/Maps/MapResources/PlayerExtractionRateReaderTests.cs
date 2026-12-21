using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Modifiers;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Tests for <see cref="PlayerExtractionRateReader"/>: that it applies the right extraction modifiers to the right method for the right Player.
/// </summary>
/// <remarks>
/// On the in-memory tier: LINQ reads only. The formula is covered without a database in <c>ExtractionRateCalculatorTests</c>. Nothing checks the Players exist, so
/// no Game or Player rows are seeded.
/// </remarks>
[TestFixture]
internal class PlayerExtractionRateReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;

    private readonly PlayerExtractionRateReader _reader = new();

    [Test, Description("A Player holding no modifiers strips at each method's base rate.")]
    public async Task ShouldReturnTheBaseRatesWhenThePlayerHoldsNoModifiersAsync()
    {
        PlayerExtractionRates rates = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rates.GetStripRate(ExtractionMethod.Gather), Is.EqualTo(ScaledPercent.FromWholePercent(20)));
            Assert.That(rates.GetStripRate(ExtractionMethod.Hunt), Is.EqualTo(ScaledPercent.FromWholePercent(20)));
            Assert.That(rates.GetStripRate(ExtractionMethod.Fell), Is.EqualTo(ScaledPercent.FromWholePercent(10)));
            Assert.That(rates.GetStripRate(ExtractionMethod.Fish), Is.EqualTo(ScaledPercent.FromWholePercent(20)));
        }
    }

    [TestCase(ExtractionMethod.Mine, Description = "Pins that mining has no strip rate, since a seam needs a mine rather than a Settlement's hands.")]
    [TestCase(ExtractionMethod.Capture, Description = "Pins that capture has no strip rate, since taking animals alive has rules of its own.")]
    public async Task ShouldHaveNoStripRateForAMethodSettlementsDoNotWorkAsync(ExtractionMethod method)
    {
        PlayerExtractionRates rates = await ReadAsync(_PLAYER_ID);

        Assert.That(rates.GetStripRate(method), Is.Null);
    }

    [Test, Description("A method's modifier and an every-method modifier add up: Fell +50% and +2 points everywhere give Fell 17% and Gather 22%.")]
    public async Task ShouldAddTheEveryMethodModifierToEachMethodsOwnAsync()
    {
        await AddModifierAsync(_PLAYER_ID, sourceId: 10, ExtractionMethod.Fell, percent: 50, flatPoints: 0);
        await AddModifierAsync(_PLAYER_ID, sourceId: 11, method: null, percent: 0, flatPoints: 2);

        PlayerExtractionRates rates = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rates.GetStripRate(ExtractionMethod.Fell), Is.EqualTo(ScaledPercent.FromWholePercent(17)));
            Assert.That(rates.GetStripRate(ExtractionMethod.Gather), Is.EqualTo(ScaledPercent.FromWholePercent(22)));
        }
    }

    [Test, Description("Another Player's modifiers never reach this Player, since each Player's tools are their own.")]
    public async Task ShouldIgnoreAnotherPlayersModifiersAsync()
    {
        await AddModifierAsync(_OTHER_PLAYER_ID, sourceId: 10, ExtractionMethod.Fell, percent: 100, flatPoints: 0);

        PlayerExtractionRates rates = await ReadAsync(_PLAYER_ID);

        Assert.That(rates.GetStripRate(ExtractionMethod.Fell), Is.EqualTo(ScaledPercent.FromWholePercent(10)));
    }

    private async Task<PlayerExtractionRates> ReadAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _reader.GetRatesAsync(context, playerId);
    }

    private async Task AddModifierAsync(int playerId, int sourceId, ExtractionMethod? method, int percent, int flatPoints)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerExtractionModifiers.Add(new PlayerExtractionModifier
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = sourceId,
            ExtractionMethod = method,
            PercentValue = ScaledPercent.FromWholePercent(percent).RawValue,
            FlatValue = ScaledPercent.FromWholePercent(flatPoints).RawValue
        });

        await context.SaveChangesAsync();
    }
}
