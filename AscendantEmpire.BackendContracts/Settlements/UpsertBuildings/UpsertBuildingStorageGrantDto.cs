namespace AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;

/// <summary>
/// Storage a kind of building grants its Settlement.
/// </summary>
/// <param name="StorageClassCode">The storage class given a store of its own, or <see langword="null"/> for general storage.</param>
/// <param name="Capacity">How much it adds, raw Scale-1,000. Must be greater than 0.</param>
public record UpsertBuildingStorageGrantDto(string? StorageClassCode, long Capacity);
