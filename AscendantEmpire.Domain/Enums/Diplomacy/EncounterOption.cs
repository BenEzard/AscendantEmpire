namespace AscendantEmpire.Domain.Enums.Diplomacy;

/// <summary>
/// What a Player may choose to do about an enemy they have discovered sharing a tile with them.
/// </summary>
public enum EncounterOption
{
    /// <summary>Introduce themselves to every unmet people they have spotted there.</summary>
    MakeContact = 1,

    /// <summary>Start a Battle against every enemy on the tile.</summary>
    Attack = 2,

    /// <summary>Stay put, unseen.</summary>
    RemainHidden = 3,

    /// <summary>Stay put beside a people already met who can see them.</summary>
    LeaveBe = 4
}
