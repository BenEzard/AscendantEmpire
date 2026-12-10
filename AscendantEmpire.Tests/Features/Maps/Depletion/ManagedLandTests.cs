using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Maps.Depletion;

/// <summary>
/// Tests for <see cref="ManagedLand"/>: which tiles are managed land, derived from the ownership and occupation columns alone.
/// </summary>
/// <remarks>
/// No database - the predicate is pure, and its expression form is compiled and checked against the same cases.
/// </remarks>
[TestFixture]
internal class ManagedLandTests
{
    [TestCase(7, null, true, Description = "Owned and not occupied is managed, whatever route the ownership came by.")]
    [TestCase(7, 8, false, Description = "An occupied owned tile reverts to wild.")]
    [TestCase(null, null, false, Description = "Unowned land is wild.")]
    [TestCase(null, 8, false, Description = "Occupation without ownership is still wild.")]
    public void ShouldDeriveManagedFromOwnershipAndOccupation(int? ownedByPlayerId, int? occupiedByPlayerId, bool expected)
    {
        var tile = new CampaignMap
        {
            GameId = 1,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            OwnedByPlayerId = ownedByPlayerId,
            OccupiedByPlayerId = occupiedByPlayerId,
            Game = null!,
            Biome = null!,
            Geography = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ManagedLand.IsManaged(ownedByPlayerId, occupiedByPlayerId), Is.EqualTo(expected));
            Assert.That(ManagedLand.IS_MANAGED.Compile()(tile), Is.EqualTo(expected), "The query form agrees with the in-memory form.");
        }
    }

    [TestCase(7, null, true, Description = "A Player's own unoccupied tile is their managed land.")]
    [TestCase(8, null, false, Description = "Another Player's managed land is not the Player's own.")]
    [TestCase(7, 8, false, Description = "The Player's own tile under occupation is not managed.")]
    public void ShouldDeriveManagedByThePlayer(int? ownedByPlayerId, int? occupiedByPlayerId, bool expected)
    {
        Assert.That(ManagedLand.IsManagedBy(7, ownedByPlayerId, occupiedByPlayerId), Is.EqualTo(expected));
    }
}
