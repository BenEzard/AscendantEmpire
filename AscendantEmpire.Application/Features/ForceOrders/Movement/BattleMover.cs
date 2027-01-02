using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// Everything about a Unit that decides how it moves on a battle map.
/// </summary>
/// <param name="MovementClass">How a Land Unit gets about, or null for any other domain.</param>
/// <param name="TagCodes">Its compiled capabilities, <see cref="CapabilityTagCodes.DROWNABLE"/> included.</param>
/// <param name="Allowance">The movement it opens each battle Round with.</param>
/// <param name="Remaining">What is left of that this Round.</param>
internal sealed record BattleMover(
    DomainType Domain,
    MovementClass? MovementClass,
    IReadOnlyCollection<string> TagCodes,
    ScaledAmount Allowance,
    ScaledAmount Remaining,
    MovementMode MovementMode);
