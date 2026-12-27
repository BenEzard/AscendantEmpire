using AscendantEmpire.BackendContracts.UnitDesigns.GetCompiledUnitTemplate;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.UnitDesigns.GetPlayerTemplates;

/// <summary>
/// The figures a template was compiled to, for one troop of the design.
/// </summary>
/// <remarks>Every <c>long</c> is raw fixed-point, Scale 1,000 (1,000 = 1.0).</remarks>
public record DesignTemplateStats
{
    public required DomainType MovementDomain { get; init; }

    /// <summary>The code of the organisation tag its Forces are sized and led by; null when no component carries one.</summary>
    public string? OrganisationTagCode { get; init; }

    public required long Hitpoints { get; init; }
    public required long Power { get; init; }
    public required long CampaignMovementPoints { get; init; }
    public required long BattlefieldMovementPoints { get; init; }
    public required long TotalSight { get; init; }
    public required long TotalDetection { get; init; }
    public required long TotalVisibility { get; init; }
    public required long TotalWeight { get; init; }
    public required long CarryingCapacity { get; init; }
    public required CompiledDamageProfile Attack { get; init; }
    public required CompiledDamageProfile Resistance { get; init; }
}
