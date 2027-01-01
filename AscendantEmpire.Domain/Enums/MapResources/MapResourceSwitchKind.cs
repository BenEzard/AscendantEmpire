namespace AscendantEmpire.Domain.Enums.MapResources;

/// <summary>
/// What a <c>PlayerMapResourceSwitch</c> turns on or off for one Player.
/// </summary>
/// <remarks>
/// Each kind has a default that applies while a Player holds no switch for it. See <c>PlayerMapResourceSwitch</c> for how switches that disagree are resolved.
/// </remarks>
public enum MapResourceSwitchKind
{
    /// <summary>
    /// Whether the type is open to the Player at all. While off they cannot discover, see, harvest, take or feed from its instances, and any they had already
    /// discovered come back once it is on again. Defaults to off for a type with <c>IsLockedUntilTechnology</c>.
    /// </summary>
    Discovery = 1,

    /// <summary>
    /// Whether extracting the type gives the Player one particular Asset from its yield, e.g. a Deer's pelt. The quantity on the tile still goes down by the full amount
    /// extracted, so an Asset switched off is lost. Defaults to the yield's <c>IsEnabledByDefault</c>. Never applies to a Distribution, which always gives all of its
    /// Assets.
    /// </summary>
    YieldAsset = 2,

    /// <summary>
    /// Whether the Player can survey one layer of a stratified type. Layer 1 is locked through its type; a deeper layer defaults to off where
    /// it has <c>IsLockedUntilTechnology</c>.
    /// </summary>
    SurveyLayer = 3
}
