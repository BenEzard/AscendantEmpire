namespace AscendantEmpire.Domain.Enums.Assets;

/// <summary>
/// The share of its food requirement a group is fed, each member valued at that share as a percentage.
/// </summary>
/// <remarks>
/// A ration scales what the group eats, how much it works and how many children it has; the tables live in <c>RationEffects</c>. A group with no ration
/// stored is on <see cref="Full"/>.
/// </remarks>
public enum Ration
{
    Quarter = 25,

    Half = 50,

    ThreeQuarters = 75,

    Full = 100,

    Generous = 125
}
