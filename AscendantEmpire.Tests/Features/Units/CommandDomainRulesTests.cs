using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Unit tests for <see cref="CommandDomainRules"/>.
/// </summary>
internal class CommandDomainRulesTests
{
    [TestCase(DomainType.Land, DomainType.Land, true, Description = "Units of one domain can always enter the same tiles.")]
    [TestCase(DomainType.Water, DomainType.BelowWater, true, Description = "A fleet may include submarines.")]
    [TestCase(DomainType.Land, DomainType.Water, false, Description = "Land and sea share almost no tiles, so the Command could barely move.")]
    [TestCase(DomainType.Land, DomainType.Air, false, Description = "Aircraft fly alongside an army as a Force of their own.")]
    [TestCase(DomainType.Air, DomainType.NearEarthOrbit, false, Description = "Orbit moves like air today, but is not merged with it.")]
    public void ShouldDecideWhetherTwoDomainsCanShareACommand(DomainType first, DomainType second, bool expected)
    {
        Assert.That(CommandDomainRules.CanShareCommand([first, second]), Is.EqualTo(expected));
    }
}
