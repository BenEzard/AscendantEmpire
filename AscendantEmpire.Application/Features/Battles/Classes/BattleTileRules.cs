using AscendantEmpire.Domain.Entities.Units;

namespace AscendantEmpire.Application.Features.Battles.Classes;

/// <summary>
/// Which Units can stand on one battle map tile together.
/// </summary>
internal static class BattleTileRules
{
    internal const string ONE_UNIT_TYPE_MESSAGE = "A tile on the battle map can only hold one type of unit.";

    /// <param name="unitTemplateIds">The template of each Unit, or piece of one, that would share the tile.</param>
    internal static bool CanShareTile(IEnumerable<int> unitTemplateIds) => unitTemplateIds.Distinct().Count() <= 1;

    /// <summary>
    /// The battle group each Unit starts in, by the Unit's id: one for each Unit Type of its Command, the first being null.
    /// </summary>
    internal static Dictionary<int, int?> GetStartingGroupNumbers(IEnumerable<UnitInstance> units)
    {
        return units
            .GroupBy(unit => unit.CommandId)
            .SelectMany(command => command
                .GroupBy(unit => unit.UnitTemplateId)
                .SelectMany((unitType, index) => unitType.Select(unit => (unit.Id, GroupNumber: index == 0 ? (int?)null : index))))
            .ToDictionary(unit => unit.Id, unit => unit.GroupNumber);
    }
}
