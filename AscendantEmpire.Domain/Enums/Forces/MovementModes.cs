namespace AscendantEmpire.Domain.Enums.Forces;

/// <summary>
/// A set of <see cref="MovementMode"/>s. Each flag is the mode's own value as a bit position.
/// </summary>
[Flags]
public enum MovementModes
{
    None = 0,
    Normal = 1 << MovementMode.Normal,
    ForcedMarch = 1 << MovementMode.ForcedMarch,
    Stealth = 1 << MovementMode.Stealth,
    Unafraid = 1 << MovementMode.Unafraid
}
