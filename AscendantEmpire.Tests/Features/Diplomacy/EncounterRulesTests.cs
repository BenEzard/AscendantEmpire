using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Domain.Enums.Diplomacy;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="EncounterRules"/>, which decides what a Player may do about an enemy sharing their tile.
/// </summary>
[TestFixture]
internal class EncounterRulesTests
{
    [TestCase(true, false, new[] { EncounterOption.MakeContact, EncounterOption.Attack, EncounterOption.RemainHidden }, Description = "A stranger who has not seen you can be greeted, ambushed or left unaware.")]
    [TestCase(true, true, new[] { EncounterOption.MakeContact, EncounterOption.Attack }, Description = "Once a stranger has seen you there is nothing left to hide.")]
    [TestCase(false, false, new[] { EncounterOption.Attack, EncounterOption.RemainHidden }, Description = "People already met need no introduction.")]
    [TestCase(false, true, new[] { EncounterOption.Attack, EncounterOption.LeaveBe }, Description = "Somebody you know who has seen you can still be left alone.")]
    public void ShouldOfferTheOptionsForTheSituation(bool hasUnmetPeople, bool isSpottedByEnemy, EncounterOption[] expected)
    {
        Assert.That(EncounterRules.GetOptions(hasUnmetPeople, isSpottedByEnemy), Is.EqualTo(expected));
    }
}
