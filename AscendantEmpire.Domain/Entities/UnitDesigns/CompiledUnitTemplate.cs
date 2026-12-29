using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Domain.Entities.UnitDesigns;

/// <summary>
/// A denormalized snapshot of a <see cref="UnitTemplate"/>: its aggregated stats and resolved
/// component list, (re)written on every template save so reads are cheap.
/// </summary>
/// <remarks>
/// <para>One-to-one with <see cref="UnitTemplate"/> (shares its primary key).</para>
/// <para>Crucially this is read <b>without</b> the per-player unlock filter, so it can render saved
/// designs — including <b>enemy</b> designs that contain components the viewer never unlocked. Stats are
/// stored as typed columns/complex types (not JSON) so designs can be compared and queried in SQL.</para>
/// </remarks>
public class CompiledUnitTemplate
{
    /// <summary>One-to-one with <see cref="UnitTemplate"/>; also the primary key.</summary>
    public int UnitTemplateId { get; set; }

    public required string DisplayName { get; set; }
    public required string MapImagePath { get; set; }

    /// <summary>The template's body component (the unit moves and is sized as its body).</summary>
    public int BodyComponentId { get; set; }
    public DomainType MovementDomain { get; set; }

    /// <summary>Whether the unit walks, rides or rolls, copied from the body. Null for any domain but Land.</summary>
    public MovementClass? MovementClass { get; set; }

    /// <summary>
    /// The military organisation tag resolved from the template's components at compile time (a non-body
    /// component's organisation tag beats the body's default). Null when no component carries one. Spawn and
    /// sizing rules read this single column rather than re-deriving from components.
    /// </summary>
    public int? OrganisationTagId { get; set; }

    /// <summary>Sum of every fitted component's weight (body included).</summary>
    public long TotalWeight { get; set; }

    /// <summary>What one individual of this design can carry: the body's figure plus every fitted component's (fixed-point, Scale 1,000).</summary>
    /// <remarks>
    /// Unrelated to <see cref="TotalWeight"/>, which is the design's own mass, and it does not affect <see cref="BattlefieldMovementPoints"/>. A Force's
    /// budget is this times its healthy individual count, before any Player modifier.
    /// </remarks>
    public long CarryingCapacity { get; set; }

    /// <summary>Aggregated sight across the unit's components (fixed-point, Scale 1,000).</summary>
    /// <remarks>
    /// Divided by the scale to give the Unit's campaign-map reveal radius in whole tiles, so a unit whose
    /// components carry no Sight at all sees only the tile it occupies.
    /// </remarks>
    public long TotalSight { get; set; }

    /// <summary>Aggregated detection across the unit's components (fixed-point, Scale 1,000).</summary>
    public long TotalDetection { get; set; }

    /// <summary>Aggregated visibility across the unit's components (fixed-point, Scale 1,000).</summary>
    public long TotalVisibility { get; set; }

    /// <summary>Campaign-map movement points, copied from the body (raw fixed-point, Scale 1,000; 1,000 = 1.0).</summary>
    public long CampaignMovementPoints { get; set; }

    /// <summary>Battlefield movement points, copied from the body (raw fixed-point, Scale 1,000; 1,000 = 1.0).</summary>
    public long BattlefieldMovementPoints { get; set; }

    /// <summary>Combat power, copied from the body (raw fixed-point, Scale 1,000; 1,000 = 1.0).</summary>
    public long Power { get; set; }

    /// <summary>Hitpoints (health), copied from the body (raw fixed-point, Scale 1,000; 1,000 = 1.0).</summary>
    public long Hitpoints { get; set; }

    /// <summary>Aggregated offensive output: the sum of fitted weapons' attack plus the body's crush.</summary>
    public DamageProfile Attack { get; set; } = new();

    /// <summary>Aggregated defensive mitigation: the sum of fitted armour resistance.</summary>
    public DamageProfile Resistance { get; set; } = new();

    /// <summary>The turn the snapshot was compiled on.</summary>
    public int CompiledOnTurn { get; set; }

    /// <summary>The <c>SupplySet</c> the body eats from, and how much of it one individual needs per Turn (raw fixed-point, Scale 1,000).</summary>
    /// <remarks>
    /// <para>
    /// Null when the body carries no Food requirement — a design that needs no feeding, not one fed for nothing, which a zero would read as.
    /// </para>
    /// <para>
    /// Compiled rather than walked because the end-of-Turn feed asks this of every Force on the map, and because a snapshot is read without the
    /// per-Player unlock filter: the support forecast can weigh an enemy design's appetite the same way it weighs its own.
    /// </para>
    /// </remarks>
    public int? FoodSupplySetId { get; set; }

    /// <inheritdoc cref="FoodSupplySetId"/>
    public long? FoodQuantity { get; set; }

    /// <summary>The <c>SupplySet</c> the body burns, and how much of it one Movement Point costs (raw fixed-point, Scale 1,000).</summary>
    /// <remarks>Compiled alongside Food though nothing spends fuel yet, so adding the mechanism is not another migration.</remarks>
    public int? FuelSupplySetId { get; set; }

    /// <inheritdoc cref="FuelSupplySetId"/>
    public long? FuelQuantity { get; set; }

    /// <summary>The <c>SupplySet</c> the body is repaired from, and how much of it one point of damage costs (raw fixed-point, Scale 1,000).</summary>
    /// <remarks>Compiled alongside Food though nothing draws repair materials yet, for the same reason.</remarks>
    public int? RepairSupplySetId { get; set; }

    /// <inheritdoc cref="RepairSupplySetId"/>
    public long? RepairQuantity { get; set; }

    public UnitTemplate UnitTemplate { get; set; } = null!;

    /// <summary>The resolved organisation tag (see <see cref="OrganisationTagId"/>).</summary>
    public Tag? OrganisationTag { get; set; }

    /// <summary>The resolved components (the body plus each fitted component) for rendering the design.</summary>
    public ICollection<CompiledUnitTemplateComponent> Components { get; set; } = [];

    /// <summary>The capability tags the unit has (e.g. <c>settler</c>), unioned across its components.</summary>
    public ICollection<CompiledUnitTemplateCapability> Capabilities { get; set; } = [];
}
