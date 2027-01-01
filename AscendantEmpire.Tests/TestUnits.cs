using AscendantEmpire.Domain.Entities.Units;

namespace AscendantEmpire.Tests;

/// <summary>
/// Puts the Units that tests save in a Command.
/// </summary>
internal static class TestUnits
{
    /// <summary>Keeps the Commands made here clear of the ids fixtures choose for their own.</summary>
    private const int _OWN_COMMAND_ID_OFFSET = 1_000_000;

    /// <summary>
    /// Puts a new Unit in a Command: one of its own by default, or an existing one.
    /// </summary>
    /// <param name="unit">A Unit with its owner, game and tile already set, and no Command.</param>
    /// <param name="commandId">The Command to join, which the test saves itself. Null gives the Unit its own.</param>
    internal static UnitInstance WithCommand(UnitInstance unit, int? commandId = null)
    {
        if (unit.CommandId != 0 || unit.Command is not null)
        {
            throw new ArgumentException("The Unit already has a Command. Name it through commandId instead.", nameof(unit));
        }

        if (commandId is int existingCommandId)
        {
            unit.CommandId = existingCommandId;

            return unit;
        }

        unit.Command = new Command
        {
            Id = unit.Id == 0 ? 0 : OwnCommandIdOf(unit.Id),
            GameId = unit.GameId,
            OwnerPlayerId = unit.PlayerId,
            CampaignMapTileId = unit.CampaignMapTileId
        };

        return unit;
    }

    /// <summary>
    /// The id of the Command that <see cref="WithCommand"/> gives a Unit whose own id is fixed.
    /// </summary>
    internal static int OwnCommandIdOf(int unitInstanceId)
    {
        return _OWN_COMMAND_ID_OFFSET + unitInstanceId;
    }
}
