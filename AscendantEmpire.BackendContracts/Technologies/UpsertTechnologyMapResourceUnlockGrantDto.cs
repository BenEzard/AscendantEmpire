namespace AscendantEmpire.BackendContracts.Technologies;

/// <summary>
/// One MapResourceType, or one layer of it, that a Technology unlocks, as a designer authors it.
/// </summary>
/// <remarks>
/// The type or layer must be locked until technology, or the upsert refuses the grant.
/// </remarks>
public record UpsertTechnologyMapResourceUnlockGrantDto
{
    public required string MapResourceTypeCode { get; init; }

    /// <summary>
    /// The layer to unlock, or null for the type itself.
    /// </summary>
    public int? LayerNumber { get; init; }
}
