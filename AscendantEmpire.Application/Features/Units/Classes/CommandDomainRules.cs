using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// Decides which movement domains may serve in one Command.
/// </summary>
/// <remarks>
/// A Command moves as one Force, so its Units must be able to enter the same tiles. Ships and submarines can, so they may share a fleet. Everywhere else they
/// remain separate domains.
/// </remarks>
internal static class CommandDomainRules
{
    public const string REFUSAL = "All units in a command must share a movement domain: land, sea, air or orbit.";

    public static bool CanShareCommand(IEnumerable<DomainType> domains)
    {
        return domains.Select(domain => domain == DomainType.BelowWater ? DomainType.Water : domain).Distinct().Count() <= 1;
    }
}
