using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's own Units, or a piece of a divided one, which also says which Unit and Command it belongs to.
/// </summary>
public interface IOwnBattleMapUnit : IBattleMapUnit
{
    /// <summary>The Unit itself, the same for each of its pieces.</summary>
    int UnitInstanceId { get; }

    int CommandId { get; }

    /// <summary>The name of the whole Force it is in, ready to show.</summary>
    string ForceName { get; }

    /// <summary>Which group of its divided Command or Unit it is in, or null when it is with the part that was not separated.</summary>
    int? BattleGroupNumber { get; }

    /// <summary>The movement it has left this battle round.</summary>
    decimal BattleMovementRemaining { get; }

    /// <summary>The movement it opens each battle round with.</summary>
    decimal BattleMovementPoints { get; }

    /// <summary>How its group travels, which can differ from the other groups of its Command.</summary>
    MovementMode MovementMode { get; }
}
