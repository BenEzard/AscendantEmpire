namespace AscendantEmpire.Domain.Entities.Settlements;

/// <summary>
/// One <see cref="Settlements.Building"/> standing in one Settlement, or being constructed there.
/// </summary>
/// <remarks>
/// <para>
/// <b>There is no owner column.</b> It belongs to whoever holds the Settlement, so a capture has nothing to change here.
/// </para>
/// <para>
/// Build points and hit points are separate tracks, so a damaged building never reads as a partly constructed one. See <c>docs/design/buildings.md</c>.
/// </para>
/// </remarks>
public class SettlementBuilding
{
    public int Id { get; set; }

    public int SettlementId { get; set; }

    public int BuildingId { get; set; }

    /// <summary>The construction work done so far, raw Scale-1,000. Finished once it reaches <see cref="Building.BuildPointsRequired"/>.</summary>
    public long BuildPointsProgress { get; set; }

    /// <summary>Its current hit points, raw Scale-1,000, up to <see cref="Building.MaxHitPoints"/>.</summary>
    public long HitPoints { get; set; }

    public Settlement Settlement { get; set; } = null!;

    public Building Building { get; set; } = null!;
}
