using AscendantEmpire.Domain.Enums.Settlements;

using System.ComponentModel.DataAnnotations;

namespace AscendantEmpire.Domain.Entities.Settlements;

/// <summary>
/// One kind of building that can stand inside a Settlement, in the global catalogue.
/// </summary>
/// <remarks>
/// <para>
/// <b>Not a <see cref="Structures.Structure"/>.</b> A Structure stands on a campaign map tile; a building has no tile and exists only in relation to its Settlement.
/// </para>
/// <para>
/// <b>Each step of an upgrade path is a row of its own</b>, linked by <see cref="UpgradesFromBuildingId"/>, so one tier can hold several steps. A path may branch but not merge.
/// </para>
/// <para>One standing in a Settlement is a <see cref="SettlementBuilding"/>. A player cannot construct one yet. See <c>docs/design/buildings.md</c>.</para>
/// </remarks>
public class Building
{
    public const int CODE_MAX_LENGTH = 50;
    public const int DISPLAY_NAME_MAX_LENGTH = 100;
    public const int DESCRIPTION_MAX_LENGTH = 500;
    public const int IMAGE_PATH_MAX_LENGTH = 260;

    public int Id { get; set; }

    /// <summary>Unique stable key, which the upsert matches on.</summary>
    [MaxLength(CODE_MAX_LENGTH)]
    public required string Code { get; set; }

    [MaxLength(DISPLAY_NAME_MAX_LENGTH)]
    public required string DisplayName { get; set; }

    [MaxLength(DESCRIPTION_MAX_LENGTH)]
    public string? Description { get; set; }

    /// <summary>The root-relative path of the image that identifies the building, e.g. <c>/resources/other/hut.svg</c>.</summary>
    [MaxLength(IMAGE_PATH_MAX_LENGTH)]
    public required string ImagePath { get; set; }

    /// <summary>The lowest tier that may construct it.</summary>
    public SettlementTier MinSettlementTier { get; set; }

    /// <summary>
    /// The highest tier that may construct it, or <see langword="null"/> for no upper limit.
    /// </summary>
    /// <remarks>Limits construction, not existence: a building stays standing when its Settlement grows past this tier.</remarks>
    public SettlementTier? MaxSettlementTier { get; set; }

    /// <summary>
    /// The building this one is an upgrade of, or <see langword="null"/> for the first step of its line.
    /// </summary>
    /// <remarks>A path rather than a prerequisite: any step may be built directly where its tier range allows.</remarks>
    public int? UpgradesFromBuildingId { get; set; }

    /// <summary>How much of a Settlement's Construction Capacity it takes up.</summary>
    public int Footprint { get; set; }

    /// <summary>
    /// How many may stand in one Settlement, or <see langword="null"/> for no limit.
    /// </summary>
    /// <remarks>Counts the whole upgrade line, so a building and its upgrade cannot stand side by side under a limit of 1.</remarks>
    public int? CoExistInSettlement { get; set; } = 1;

    /// <summary>How many may stand across one empire, or <see langword="null"/> for no limit.</summary>
    public int? CoExistInEmpire { get; set; }

    /// <summary>The construction work it takes, raw Scale-1,000, as <see cref="Structures.Structure.BuildPointsRequired"/>.</summary>
    public long BuildPointsRequired { get; set; }

    /// <summary>The hit points of a finished building, raw Scale-1,000.</summary>
    public long MaxHitPoints { get; set; }

    public Building? UpgradesFrom { get; set; }

    /// <summary>The storage it grants its Settlement. Empty for a building that grants none.</summary>
    public ICollection<BuildingStorageGrant> StorageGrants { get; set; } = [];
}
