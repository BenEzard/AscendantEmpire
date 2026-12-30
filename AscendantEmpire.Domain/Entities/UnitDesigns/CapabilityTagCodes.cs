namespace AscendantEmpire.Domain.Entities.UnitDesigns;

/// <summary>
/// The <see cref="Tag.Code"/> values of the ability and movement tags the application itself gates behaviour on, as opposed to the ones only an author ever names.
/// </summary>
/// <remarks>
/// <para>
/// A Tag's Code is its fixed key once saved, so code that must find one particular capability has to match on the literal. Naming those literals here keeps
/// the seed data, the strategies that gate on them, the turn processes that count them and the tests all pointing at the same string - a rename that misses
/// one of those would otherwise compile and quietly stop matching.
/// </para>
/// <para>
/// Only ability and movement tags belong here, and only the ones something decides on. Classification tags and the long tail of authored buff tags are ordinary catalogue
/// content: nothing in the application names them, so a constant would be a second place to keep them correct for no gain. Organisation tags are named by
/// the seed rather than decided on, so the few that need a constant have their own - see <see cref="OrganisationTagCodes"/>.
/// </para>
/// <para>
/// A tag listed here is still ordinary catalogue data. It can be absent from a database that has not run the seed's Tags target, and every caller has to cope
/// with no Force carrying it. <see cref="DROWNABLE"/> is the exception: it is never a Tag, only a compiled capability.
/// </para>
/// </remarks>
public static class CapabilityTagCodes
{
    /// <summary>
    /// Lets a Force found a settlement, and makes its people settlers rather than soldiers.
    /// </summary>
    /// <remarks>Authored onto the <c>camping-materials</c> equipment component. Gated on by <c>CreateVillageStrategy</c>.</remarks>
    public const string CREATE_SETTLEMENT = "create-settlement";

    /// <summary>
    /// Lets a Force establish an early camp - the smaller sibling of <see cref="CREATE_SETTLEMENT"/>, on a much lower troop requirement.
    /// </summary>
    /// <remarks>
    /// Authored onto the same component, but separately, so a future component can grant camping without granting settlement. Anything asking "is this Force
    /// carrying settlers?" therefore has to accept either of the two rather than only the first.
    /// </remarks>
    public const string CREATE_EARLY_CAMP = "create-early-camp";

    /// <summary>
    /// Makes a Force spotted as soon as it is in an enemy's Sight, with no roll.
    /// </summary>
    /// <remarks>
    /// Authored onto the <c>camping-materials</c> equipment component, so settlers cannot hide. A rule rather than a large Visibility value, so no camouflage
    /// can cancel it. Read by <c>SpottingRules</c>.
    /// </remarks>
    public const string CONSPICUOUS = "conspicuous";

    /// <summary>
    /// Lets a Unit swim Medium rivers and lakes, slowly. One that is <see cref="DROWNABLE"/> cannot do so on a battle map.
    /// </summary>
    /// <remarks>Meant for bodies that swim naturally. Does not open coastal water or ocean.</remarks>
    public const string WATER_BORNE = "water-borne";

    /// <summary>
    /// Makes a Unit count as <see cref="WATER_BORNE"/> once its Player has discovered Swimming.
    /// </summary>
    /// <remarks>Carried by the human body.</remarks>
    public const string CAN_LEARN_SWIMMING = "can-learn-swimming";

    /// <summary>
    /// Lets a Unit cross any river at no extra cost, whatever it carries, and lakes on a battle map.
    /// </summary>
    /// <remarks>Meant for bodies. Does not open coastal water or ocean.</remarks>
    public const string AMPHIBIOUS = "amphibious";

    /// <summary>
    /// Lets a Unit go up cliffs, but not down them.
    /// </summary>
    /// <remarks>Carried by the <c>rock-climbing</c> Training component.</remarks>
    public const string ROCK_CLIMBER = "rock-climber";

    /// <summary>
    /// Lets a Unit go down cliffs, but not up them.
    /// </summary>
    /// <remarks>Carried by the <c>abseiling</c> Training component.</remarks>
    public const string ABSEILER = "abseiler";

    /// <summary>
    /// Marks a swimmer that is carrying too much to swim.
    /// </summary>
    /// <remarks>Worked out when a template is compiled and never authored, so saving or importing a Tag with this code is refused.</remarks>
    public const string DROWNABLE = "drownable";
}
