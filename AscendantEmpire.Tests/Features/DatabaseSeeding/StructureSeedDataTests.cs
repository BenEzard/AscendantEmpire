using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.BackendContracts.Structures;
using AscendantEmpire.Domain.Enums.Structures;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests for <see cref="StructureSeedData"/>: the authored shape of the Structure catalogue.
/// </summary>
/// <remarks>
/// No database. The codes here are load-bearing in two places outside this file - the upsert matches rows on them, and the client's artwork is keyed on them - so what is
/// pinned is that they are unique and that nothing in the catalogue would break the construction step.
/// </remarks>
[TestFixture]
internal class StructureSeedDataTests
{
    private const string _TOTEM_POLE_CODE = "wooden-totem-pole";

    [Test, Description("No two catalogue rows share a code, because the code is what the upsert matches on and a duplicate would make one row overwrite the other.")]
    public void ShouldGiveEveryStructureADistinctCode()
    {
        Assert.That(StructureSeedData.Build().Select(structure => structure.Code), Is.Unique);
    }

    [Test, Description("No row takes negative work, which would make the construction process run backwards; zero is allowed and means a marker that needs no building.")]
    public void ShouldNeverAuthorNegativeBuildPoints()
    {
        foreach (UpsertStructureDto structure in StructureSeedData.Build())
        {
            Assert.That(structure.BuildPointsRequired, Is.GreaterThanOrEqualTo(0), $"{structure.Code} takes {structure.BuildPointsRequired} points of work.");
        }
    }

    [Test, Description("Both settlement tiers take the tile's Primary slot, which is what makes founding one displace whatever else held it.")]
    public void ShouldPutBothSettlementTiersInThePrimarySlot()
    {
        Dictionary<string, UpsertStructureDto> byCode = StructureSeedData.Build().ToDictionary(structure => structure.Code);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(byCode[StructureSeedData.VILLAGE_CODE].RequiresSlotType, Is.EqualTo(TileSlotType.Primary));
            Assert.That(byCode[StructureSeedData.CAMP_CODE].RequiresSlotType, Is.EqualTo(TileSlotType.Primary));
        }
    }

    [Test, Description("Every row can be built on the campaign map, since that is the only map a settle order or the construction step touches.")]
    public void ShouldMakeEveryStructureBuildableOnTheCampaignMap()
    {
        foreach (UpsertStructureDto structure in StructureSeedData.Build())
        {
            Assert.That(structure.CanBeBuiltOnCampaignMap, Is.True, $"{structure.Code} cannot be built on the campaign map.");
        }
    }

    [Test, Description("Every row names map artwork, because a kind with none would be in the catalogue and absent from the map with nothing to say so.")]
    public void ShouldGiveEveryStructureAMapImage()
    {
        foreach (UpsertStructureDto structure in StructureSeedData.Build())
        {
            Assert.That(structure.MapImagePath, Is.Not.Empty, $"{structure.Code} names no map image.");
        }
    }

    [Test, Description("Every row sees at least its own tile, since a Structure is an observer and one with no sight would blind the ground it stands on.")]
    public void ShouldGiveEveryStructureAtLeastItsOwnTileOfSight()
    {
        foreach (UpsertStructureDto structure in StructureSeedData.Build())
        {
            Assert.That(structure.SightRange, Is.GreaterThanOrEqualTo(1), $"{structure.Code} has a sight range of {structure.SightRange}.");
        }
    }

    [Test, Description("The totem pole is the claim marker and asserts only a claim; every other kind asserts ownership over its ground.")]
    public void ShouldMakeOnlyTheTotemPoleAssertAClaim()
    {
        foreach (UpsertStructureDto structure in StructureSeedData.Build())
        {
            StructureAssertion expected = structure.Code == _TOTEM_POLE_CODE ? StructureAssertion.Claim : StructureAssertion.Owned;

            Assert.That(structure.Asserts, Is.EqualTo(expected), $"{structure.Code} asserts {structure.Asserts}.");
        }
    }

    [Test, Description("No kind asserts anything outside the two legal values, which the database's own check constraint also refuses.")]
    public void ShouldAssertOnlyALegalValue()
    {
        foreach (UpsertStructureDto structure in StructureSeedData.Build())
        {
            Assert.That(structure.Asserts, Is.AnyOf(StructureAssertion.Claim, StructureAssertion.Owned), $"{structure.Code} asserts {structure.Asserts}.");
        }
    }
}
