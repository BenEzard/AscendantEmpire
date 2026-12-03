using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.Technologies.GetTechnologies;

/// <summary>
/// One officer rank level a technology unlocks when it is discovered.
/// </summary>
/// <remarks>
/// Names the domain and the level, never a rank title: titles are per-Player and renameable, while the catalogue reads the same for everyone. The domain
/// crosses the wire as its member name, which the client already knows how to label.
/// </remarks>
public record CatalogueOfficerRankGrant
{
    public required DomainType MovementDomain { get; init; }

    public required int Level { get; init; }
}
