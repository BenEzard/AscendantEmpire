using AscendantEmpire.Domain.Entities.Assets;

namespace AscendantEmpire.Domain.Entities.Settlements;

/// <summary>
/// Storage a kind of <see cref="Building"/> grants the Settlement it stands in: either general storage or a store for one storage class.
/// </summary>
/// <remarks>
/// Nothing reads these yet. A Settlement's general storage still comes from its tier, through <c>SettlementStorageRules</c>, until Settlements can hold buildings.
/// </remarks>
public class BuildingStorageGrant
{
    public int Id { get; set; }

    public int BuildingId { get; set; }

    /// <summary>The storage class granted a store of its own, or <see langword="null"/> for the generic pool every class overflows into.</summary>
    public int? StorageClassId { get; set; }

    /// <summary>How much it adds, raw Scale-1,000. Always greater than 0: a building that grants nothing has no row.</summary>
    public long Capacity { get; set; }

    public Building Building { get; set; } = null!;

    public StorageClass? StorageClass { get; set; }
}
