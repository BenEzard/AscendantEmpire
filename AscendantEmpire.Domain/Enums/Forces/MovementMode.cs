namespace AscendantEmpire.Domain.Enums.Forces;

/// <summary>
/// How a Force travels on the campaign map, trading speed, hiding and spotting against each other.
/// </summary>
public enum MovementMode
{
    Normal = 0,

    /// <summary>
    /// Faster, but easier to see and worse at spotting others.
    /// </summary>
    ForcedMarch = 1,

    /// <summary>
    /// Slower, but harder to see.
    /// </summary>
    Stealth = 2,

    /// <summary>
    /// Makes no attempt to hide, so it is always spotted once in Sight.
    /// </summary>
    Unafraid = 3
}
