namespace AscendantEmpire.Domain.Enums.UnitDesigns;

/// <summary>
/// How a Land body gets about, which decides how battle map ground slows or stops it.
/// </summary>
/// <remarks>
/// The numbers are stored in the database and written into catalogue exports, so never renumber an existing member.
/// </remarks>
public enum MovementClass
{
    Foot = 0,
    Mounted = 1,
    Wheeled = 2,
}
