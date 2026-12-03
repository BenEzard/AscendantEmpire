using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.Technologies.GetTechnologies;

/// <summary>
/// One officer rank level a technology unlocks when it is discovered.
/// </summary>
public interface ICatalogueOfficerRankGrant
{
    DomainType MovementDomain { get; }

    int Level { get; }
}
