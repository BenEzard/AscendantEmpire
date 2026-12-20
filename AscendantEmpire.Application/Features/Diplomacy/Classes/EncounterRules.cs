using AscendantEmpire.Domain.Enums.Diplomacy;

namespace AscendantEmpire.Application.Features.Diplomacy.Classes;

/// <summary>
/// Decides what a Player may do about an enemy they have discovered sharing their tile.
/// </summary>
/// <remarks>
/// A stranger who has already seen the Player is not left alone from the dialog, only greeted or attacked; closing the dialog still leaves the matter open. See "Spotting and battle" in
/// <c>docs/design/campaign-map/vision.md</c>.
/// </remarks>
internal static class EncounterRules
{
    /// <returns>The options in the order they are shown.</returns>
    internal static IReadOnlyList<EncounterOption> GetOptions(bool hasUnmetPeople, bool isSpottedByEnemy)
    {
        return (hasUnmetPeople, isSpottedByEnemy) switch
        {
            (true, false) => [EncounterOption.MakeContact, EncounterOption.Attack, EncounterOption.RemainHidden],
            (true, true) => [EncounterOption.MakeContact, EncounterOption.Attack],
            (false, false) => [EncounterOption.Attack, EncounterOption.RemainHidden],
            (false, true) => [EncounterOption.Attack, EncounterOption.LeaveBe]
        };
    }
}
