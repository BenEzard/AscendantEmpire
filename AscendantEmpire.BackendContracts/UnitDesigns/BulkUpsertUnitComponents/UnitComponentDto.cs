using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.BackendContracts.UnitDesigns.BulkUpsertUnitComponents;

/// <summary>
/// A single buildable component to insert into the global catalogue, with its type-specific extension.
/// </summary>
/// <remarks>
/// Exactly one of <see cref="Body"/>, <see cref="Weapon"/> or <see cref="Armour"/> must be populated
/// for the corresponding <see cref="ComponentType"/>; other component types carry none of the three.
/// </remarks>
public record UnitComponentDto
{
    /// <summary>
    /// Unique, stable key for the component, e.g. "infantry_body", "rifle_mk1". Used to detect duplicates.
    /// </summary>
    public required string Code { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>
    /// Optional free-text description.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Optional path to the image shown for this component in the dev Entity Setup Tool.
    /// </summary>
    public string? DesignerImagePath { get; init; }

    public required ComponentType ComponentType { get; init; }

    /// <summary>
    /// The weight of the component.
    /// </summary>
    public long Weight { get; init; }

    /// <summary>
    /// How far this component lets a Unit see terrain and buildings (fixed-point, Scale 1,000). Null = no contribution.
    /// </summary>
    public long? Sight { get; init; }

    /// <summary>
    /// How well this component detects other Units (fixed-point, Scale 1,000). Null = no contribution.
    /// </summary>
    public long? Detection { get; init; }

    /// <summary>
    /// How easily this component is seen by other Units (fixed-point, Scale 1,000). Null = no contribution.
    /// </summary>
    public long? Visibility { get; init; }

    /// <summary>
    /// How much Carrying Weight this component lets one individual carry (fixed-point, Scale 1,000). Null = no contribution.
    /// </summary>
    /// <remarks>Required on a Body, optional on anything else. A Force's budget is this times its healthy individual count.</remarks>
    public long? CarryingCapacity { get; init; }

    /// <summary>
    /// Body-only extension; populated only when <see cref="ComponentType"/> is <c>Body</c>.
    /// </summary>
    public UnitComponentBodyDto? Body { get; init; }

    /// <summary>
    /// Weapon-only extension; populated only when <see cref="ComponentType"/> is <c>Weapon</c>.
    /// </summary>
    public UnitComponentWeaponDto? Weapon { get; init; }

    /// <summary>
    /// Armour-only extension; populated only when <see cref="ComponentType"/> is <c>Armour</c>.
    /// </summary>
    public UnitComponentArmourDto? Armour { get; init; }

    /// <summary>
    /// Codes of buff tags attached to this component. Each must resolve to a tag in the payload
    /// <c>Tags</c> list or an existing tag in the database.
    /// </summary>
    public IReadOnlyCollection<string> TagCodes { get; init; } = [];

    /// <summary>
    /// What this component consumes, as quantities of supply sets. Only a Body may carry any.
    /// </summary>
    /// <remarks>
    /// Sits here rather than on <see cref="UnitComponentBodyDto"/> because the row's foreign key is on the component itself, which is what keeps moving a
    /// need onto another component type a validation change. Submitting this list reconciles the component's requirements to exactly its contents.
    /// </remarks>
    public IReadOnlyCollection<UnitComponentSupplyRequirementDto> SupplyRequirements { get; init; } = [];
}
