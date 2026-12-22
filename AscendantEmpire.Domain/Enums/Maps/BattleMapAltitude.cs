namespace AscendantEmpire.Domain.Enums.Maps;

/// <summary>
/// How high a Battle Map tile stands relative to the tiles around it.
/// </summary>
/// <remarks>
/// The values are signed and sequential so that subtracting one tile's from another's gives the slope between them: a difference of one is a moderate incline, two a steep
/// one, and three or more a cliff. It is the difference that matters to a Unit, not the value itself.
/// </remarks>
public enum BattleMapAltitude
{
    DeepWater = -2,
    ShallowWater = -1,
    Ground = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    VeryHigh = 4,
    Peak = 5,
}
