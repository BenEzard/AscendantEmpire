using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests what the technology upsert accepts, what it rejects, and how it replaces a technology's child collections.
/// </summary>
/// <remarks>
/// <para>
/// In-memory: the handler sticks to LINQ, <c>Add</c> and <c>SaveChanges</c>. The check constraints are not exercised here — in-memory cannot reproduce them,
/// which is precisely why the handler duplicates each one as a message that names the offending technology.
/// </para>
/// <para>
/// The cycle tests are the important ones. A cycle cannot be expressed as a database constraint, it makes every technology in it permanently unreachable, and
/// it would stop the availability reconcile from ever settling — so the handler is the only thing standing between a bad seed and an unplayable game.
/// </para>
/// </remarks>
[TestFixture]
internal class UpsertTechnologiesHandlerTests : InMemoryTestBase
{
    private AscendantEmpireContext _context = null!;
    private UpsertTechnologiesHandler _handler = null!;

    [SetUp]
    public async Task SetUpHandler()
    {
        _context = await DbFactory.CreateDbContextAsync();
        _handler = new UpsertTechnologiesHandler(new NullLogger<UpsertTechnologiesHandler>(), _context);
    }

    [TearDown]
    public void DisposeContext()
    {
        _context?.Dispose();
    }

    #region Writing

    [Test, Description("Codes are stored verbatim rather than derived, because prerequisites reference them and a reworded name must not re-key the row.")]
    public async Task ShouldStoreSuppliedCodesVerbatim()
    {
        await UpsertAsync([Technology("Stone.Foraging", "Foraging")]);

        Assert.That(_context.Technologies.Single().Code, Is.EqualTo("Stone.Foraging"));
    }

    [Test, Description("Sort order is derived within the era, not across the request, because the uniqueness constraint is on (Era, SortOrder).")]
    public async Task ShouldDeriveSortOrderWithinEachEraSeparately()
    {
        await UpsertAsync(
        [
            Technology("Stone.Foraging", "Foraging"),
            Technology("Stone.Hunting", "Hunting"),
            Technology("Bronze.Smelting", "Smelting") with { Era = TechnologyEra.Bronze }
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(_context.Technologies.Single(t => t.Code == "Stone.Foraging").SortOrder, Is.EqualTo(10));
            Assert.That(_context.Technologies.Single(t => t.Code == "Stone.Hunting").SortOrder, Is.EqualTo(20));

            // Restarts at 10 rather than continuing to 30, because it is the first of its era.
            Assert.That(_context.Technologies.Single(t => t.Code == "Bronze.Smelting").SortOrder, Is.EqualTo(10));
        });
    }

    [Test, Description("Re-running with a changed display name renames the existing row rather than inserting a second one, which is what makes reseeding safe.")]
    public async Task ShouldRenameRatherThanDuplicateWhenTheCodeIsUnchanged()
    {
        await UpsertAsync([Technology("Stone.Foraging", "Foraging")]);
        await UpsertAsync([Technology("Stone.Foraging", "Gathering")]);

        Assert.Multiple(() =>
        {
            Assert.That(_context.Technologies.Count(), Is.EqualTo(1));
            Assert.That(_context.Technologies.Single().DisplayName, Is.EqualTo("Gathering"));
        });
    }

    [Test, Description("Bucket requirements are overwritten even when null, so clearing a bucket through the editor actually clears it.")]
    public async Task ShouldClearABucketThatIsNoLongerRequired()
    {
        await UpsertAsync(
        [
            Technology("Stone.Foraging", "Foraging") with
            {
                DirectedRequired = 100,
                DiffusionRequired = 50
            }
        ]);

        await UpsertAsync([Technology("Stone.Foraging", "Foraging") with { DirectedRequired = 100 }]);

        Assert.That(_context.Technologies.Single().DiffusionRequired, Is.Null);
    }

    [Test, Description("A prerequisite naming a technology defined later in the same request resolves, so one batch can carry a whole tree.")]
    public async Task ShouldResolveAPrerequisiteDefinedLaterInTheSameRequest()
    {
        await UpsertAsync(
        [
            Technology("Stone.Hunting", "Hunting") with { Prerequisites = [Prerequisite("Stone.Foraging")] },
            Technology("Stone.Foraging", "Foraging")
        ]);

        TechnologyPrerequisite edge = _context.TechnologyPrerequisites
            .Include(prerequisite => prerequisite.Technology)
            .Include(prerequisite => prerequisite.PrerequisiteTechnology)
            .Single();

        Assert.Multiple(() =>
        {
            Assert.That(edge.Technology.Code, Is.EqualTo("Stone.Hunting"));
            Assert.That(edge.PrerequisiteTechnology.Code, Is.EqualTo("Stone.Foraging"));
            Assert.That(edge.PrerequisiteKind, Is.EqualTo(TechnologyPrerequisiteKind.Mandatory));
        });
    }

    [Test, Description("A prerequisite naming a technology already in the database resolves, so the editor can edit one technology at a time.")]
    public async Task ShouldResolveAPrerequisiteAlreadyInTheDatabase()
    {
        await UpsertAsync([Technology("Stone.Foraging", "Foraging")]);
        await UpsertAsync([Technology("Stone.Hunting", "Hunting") with { Prerequisites = [Prerequisite("Stone.Foraging")] }]);

        Assert.That(_context.TechnologyPrerequisites.Count(), Is.EqualTo(1));
    }

    [Test, Description("Child collections are replaced wholesale, so an edge dropped from the request is removed rather than left behind.")]
    public async Task ShouldReplaceChildCollectionsRatherThanMergeThem()
    {
        await UpsertAsync(
        [
            Technology("Stone.Foraging", "Foraging"),
            Technology("Stone.Woodcutting", "Woodcutting"),
            Technology("Stone.Hunting", "Hunting") with
            {
                Prerequisites = [Prerequisite("Stone.Foraging"), Prerequisite("Stone.Woodcutting")]
            }
        ]);

        await UpsertAsync([Technology("Stone.Hunting", "Hunting") with { Prerequisites = [Prerequisite("Stone.Foraging")] }]);

        TechnologyPrerequisite remaining = _context.TechnologyPrerequisites
            .Include(prerequisite => prerequisite.PrerequisiteTechnology)
            .Single();

        Assert.That(remaining.PrerequisiteTechnology.Code, Is.EqualTo("Stone.Foraging"));
    }

    [Test, Description("An existing edge whose kind changed is updated in place rather than deleted and reinserted, which the keyed upsert exists to avoid.")]
    public async Task ShouldUpdateThePrerequisiteKindInPlace()
    {
        await UpsertAsync(
        [
            Technology("Stone.Foraging", "Foraging"),
            Technology("Stone.Hunting", "Hunting") with { Prerequisites = [Prerequisite("Stone.Foraging")] }
        ]);

        await UpsertAsync(
        [
            Technology("Stone.Hunting", "Hunting") with
            {
                Prerequisites = [Prerequisite("Stone.Foraging", TechnologyPrerequisiteKind.Optional)]
            }
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(_context.TechnologyPrerequisites.Count(), Is.EqualTo(1));
            Assert.That(_context.TechnologyPrerequisites.Single().PrerequisiteKind, Is.EqualTo(TechnologyPrerequisiteKind.Optional));
        });
    }

    [Test, Description("An acquisition cost resolves its Asset by code and stores the quantity, since the seed is authored before any id exists.")]
    public async Task ShouldResolveAcquisitionCostsByAssetCode()
    {
        int assetId = await AddAssetAsync("ConstructionMaterials.Stone.Bricks.SandstoneBlock");

        await UpsertAsync(
        [
            Technology("Stone.Masonry", "Masonry") with
            {
                AcquisitionCosts =
                [
                    new UpsertTechnologyAcquisitionCostDto { AssetCode = "ConstructionMaterials.Stone.Bricks.SandstoneBlock", Quantity = 25 }
                ]
            }
        ]);

        TechnologyAcquisitionCost cost = _context.TechnologyAcquisitionCosts.Single();

        Assert.Multiple(() =>
        {
            Assert.That(cost.AssetId, Is.EqualTo(assetId));
            Assert.That(cost.Quantity, Is.EqualTo(25));
        });
    }

    [Test, Description("A grant resolves its target by code against the catalogue its type names, which is the only guard an unconstrained TargetId gets.")]
    public async Task ShouldResolveAGrantTargetByCodeForItsType()
    {
        int assetId = await AddAssetAsync("ConstructionMaterials.Wood.Logs.OakLog");

        await UpsertAsync(
        [
            Technology("Stone.Woodcutting", "Woodcutting") with
            {
                Grants =
                [
                    new UpsertTechnologyGrantDto
                    {
                        TargetType = TechnologyGrantTargetType.Asset,
                        TargetCode = "ConstructionMaterials.Wood.Logs.OakLog"
                    }
                ]
            }
        ]);

        TechnologyGrant grant = _context.TechnologyGrants.Single();

        Assert.Multiple(() =>
        {
            Assert.That(grant.TargetType, Is.EqualTo(TechnologyGrantTargetType.Asset));
            Assert.That(grant.TargetId, Is.EqualTo(assetId));
            Assert.That(grant.GrantEffect, Is.EqualTo(TechnologyGrantEffect.Unlock));
        });
    }

    [Test, Description("An experience mapping resolves its type by code, so a technology's experience sources can be authored alongside it.")]
    public async Task ShouldResolveExperienceTypesByCode()
    {
        int experienceTypeId = await AddExperienceTypeAsync("Extraction.Foraging");

        await UpsertAsync(
        [
            Technology("Stone.Foraging", "Foraging") with
            {
                ExperienceRequired = 50,
                ExperienceTypeCodes = ["Extraction.Foraging"]
            }
        ]);

        Assert.That(_context.TechnologyExperienceTypes.Single().ExperienceTypeId, Is.EqualTo(experienceTypeId));
    }

    #endregion

    #region Cycles

    [Test, Description("A two-technology cycle inside one request is rejected, since the database cannot express acyclicity and both would be unreachable.")]
    public async Task ShouldRejectATwoTechnologyCycleWithinOneRequest()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with { Prerequisites = [Prerequisite("Stone.Beta")] },
                Technology("Stone.Beta", "Beta") with { Prerequisites = [Prerequisite("Stone.Alpha")] }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("cycle"));
        });
    }

    [Test, Description("A longer cycle is rejected too, so the check is a real graph walk rather than a pairwise comparison.")]
    public async Task ShouldRejectAThreeTechnologyCycle()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with { Prerequisites = [Prerequisite("Stone.Gamma")] },
                Technology("Stone.Beta", "Beta") with { Prerequisites = [Prerequisite("Stone.Alpha")] },
                Technology("Stone.Gamma", "Gamma") with { Prerequisites = [Prerequisite("Stone.Beta")] }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("cycle"));
        });
    }

    [Test, Description("A cycle closed against an edge already in the database is rejected, so editing one technology cannot break the whole tree.")]
    public async Task ShouldRejectACycleClosedAgainstStoredEdges()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha"),
            Technology("Stone.Beta", "Beta") with { Prerequisites = [Prerequisite("Stone.Alpha")] }
        ]);

        // Alpha now requires Beta, which already requires Alpha. The offending edge is in the request; the one that closes the loop is not.
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha") with { Prerequisites = [Prerequisite("Stone.Beta")] }]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("cycle"));
        });
    }

    [Test, Description("Clearing the edge that would have closed a loop is accepted, because the graph is checked as it will be, not as it was.")]
    public async Task ShouldAcceptAnEdgeWhoseOppositeIsBeingRemovedBySameRequest()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha"),
            Technology("Stone.Beta", "Beta") with { Prerequisites = [Prerequisite("Stone.Alpha")] }
        ]);

        // Beta's edge is replaced with nothing in the same request that gives Alpha an edge to Beta, so no cycle ever exists.
        await UpsertAsync(
        [
            Technology("Stone.Beta", "Beta"),
            Technology("Stone.Alpha", "Alpha") with { Prerequisites = [Prerequisite("Stone.Beta")] }
        ]);

        Assert.That(_context.TechnologyPrerequisites.Count(), Is.EqualTo(1));
    }

    [Test, Description("A diamond is accepted, so a merging tree is not mistaken for a cycle.")]
    public async Task ShouldAcceptADiamondShapedTree()
    {
        await UpsertAsync(
        [
            Technology("Stone.Root", "Root"),
            Technology("Stone.Left", "Left") with { Prerequisites = [Prerequisite("Stone.Root")] },
            Technology("Stone.Right", "Right") with { Prerequisites = [Prerequisite("Stone.Root")] },
            Technology("Stone.Join", "Join") with { Prerequisites = [Prerequisite("Stone.Left"), Prerequisite("Stone.Right")] }
        ]);

        Assert.That(_context.TechnologyPrerequisites.Count(), Is.EqualTo(4));
    }

    [Test, Description("A technology naming itself as a prerequisite is rejected by name, rather than surfacing as the check constraint it mirrors.")]
    public async Task ShouldRejectASelfPrerequisite()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha") with { Prerequisites = [Prerequisite("Stone.Alpha")] }]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("own prerequisite"));
        });
    }

    #endregion

    #region Rejections

    [Test, Description("An empty request fails rather than silently succeeding, so a misconfigured seed step is reported instead of looking like a no-op.")]
    public async Task ShouldFailWhenNoTechnologiesAreSupplied()
    {
        ServiceResultBase result = await _handler.Handle(new UpsertTechnologiesRequest([]), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.False);
    }

    [Test, Description("A technology requiring no bucket at all is rejected by name, mirroring CK_Technology_AtLeastOneBucket.")]
    public async Task ShouldRejectATechnologyWithNoBucketRequirement()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha") with { DirectedRequired = null }]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("at least one research bucket"));
        });
    }

    [Test, Description("An experience requirement with no experience types is rejected, because the bucket could never be filled.")]
    public async Task ShouldRejectAnExperienceRequirementWithNoSources()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha") with { ExperienceRequired = 50 }]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("no experience types"));
        });
    }

    [Test, Description("Experience types on a technology with no experience bucket are rejected, because the points would have nowhere to go.")]
    public async Task ShouldRejectExperienceTypesWithNoExperienceRequirement()
    {
        await AddExperienceTypeAsync("Extraction.Foraging");

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha") with { ExperienceTypeCodes = ["Extraction.Foraging"] }]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("no experience requirement"));
        });
    }

    [Test, Description("An unresolvable prerequisite code is rejected and named, rather than silently dropping the edge.")]
    public async Task ShouldRejectAnUnknownPrerequisiteCode()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha") with { Prerequisites = [Prerequisite("Stone.Missing")] }]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Missing"));
        });
    }

    [Test, Description("An unresolvable grant target is rejected and named, which matters because TargetId carries no foreign key to catch it later.")]
    public async Task ShouldRejectAnUnknownGrantTarget()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    Grants = [new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = "Nope.Missing" }]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Nope.Missing"));
        });
    }

    [Test, Description("A grant naming a code that exists in a different catalogue is rejected, so the target type is actually honoured.")]
    public async Task ShouldRejectAGrantWhoseCodeBelongsToAnotherCatalogue()
    {
        await AddAssetAsync("ConstructionMaterials.Wood.Logs.OakLog");

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    Grants =
                    [
                        new UpsertTechnologyGrantDto
                        {
                            // The code is a real Asset, but the type says to look in the unit-component catalogue.
                            TargetType = TechnologyGrantTargetType.UnitComponent,
                            TargetCode = "ConstructionMaterials.Wood.Logs.OakLog"
                        }
                    ]
                }
            ]),
            CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.False);
    }

    [Test, Description("An unresolvable cost Asset is rejected, naming the Assets catalogue as the thing that has to be seeded first.")]
    public async Task ShouldRejectAnUnknownCostAssetCode()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    AcquisitionCosts = [new UpsertTechnologyAcquisitionCostDto { AssetCode = "Nope.Missing", Quantity = 5 }]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Nope.Missing"));
        });
    }

    [Test, Description("A zero or negative cost quantity is rejected, mirroring CK_TechnologyAcquisitionCost_QuantityPositive.")]
    public async Task ShouldRejectANonPositiveCostQuantity()
    {
        await AddAssetAsync("ConstructionMaterials.Wood.Logs.OakLog");

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    AcquisitionCosts =
                    [
                        new UpsertTechnologyAcquisitionCostDto { AssetCode = "ConstructionMaterials.Wood.Logs.OakLog", Quantity = 0 }
                    ]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("greater than zero"));
        });
    }

    [Test, Description("Two entries sharing a code are rejected, since in-memory cannot reproduce the unique index that would otherwise catch it.")]
    public async Task ShouldRejectDuplicateCodesWithinOneRequest()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest([Technology("Stone.Alpha", "Alpha"), Technology("Stone.Alpha", "Also Alpha")]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Alpha"));
        });
    }

    [Test, Description("Two entries in one era sharing an explicit sort order are rejected, mirroring UX_Technology_Era_SortOrder.")]
    public async Task ShouldRejectDuplicateSortOrdersWithinOneEra()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with { SortOrder = 10 },
                Technology("Stone.Beta", "Beta") with { SortOrder = 10 }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("sort order"));
        });
    }

    [Test, Description("The same sort order in two different eras is accepted, because uniqueness is scoped to the era.")]
    public async Task ShouldAcceptTheSameSortOrderInDifferentEras()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with { SortOrder = 10 },
            Technology("Bronze.Beta", "Beta") with { Era = TechnologyEra.Bronze, SortOrder = 10 }
        ]);

        Assert.That(_context.Technologies.Count(), Is.EqualTo(2));
    }

    [Test, Description("The same prerequisite named twice is rejected by technology, rather than surfacing as a composite key violation.")]
    public async Task ShouldRejectTheSamePrerequisiteTwice()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Foraging", "Foraging"),
                Technology("Stone.Hunting", "Hunting") with
                {
                    Prerequisites = [Prerequisite("Stone.Foraging"), Prerequisite("Stone.Foraging", TechnologyPrerequisiteKind.Optional)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("same prerequisite"));
        });
    }

    #endregion

    #region Modifier grants

    [Test, Description("A modifier grant is stored against its resource and biome, with whole numbers scaled on the way in so a designer never writes a raw value.")]
    public async Task ShouldScaleModifierGrantValuesWhenWritten()
    {
        await AddAridBiomeAsync();

        await UpsertAsync(
        [
            Technology("Stone.BiomeSkillArid", "Biome Skill - Arid") with
            {
                YieldModifierGrants = [ModifierGrant(TileResource.Hunt, BiomeType.Arid, flatValue: 5, percentValue: 20)]
            }
        ]);

        TechnologyYieldModifierGrant grant = _context.TechnologyYieldModifierGrants.Single();

        Assert.Multiple(() =>
        {
            Assert.That(grant.Resource, Is.EqualTo(TileResource.Hunt));
            Assert.That(grant.BiomeTypeId, Is.EqualTo(BiomeType.Arid));
            Assert.That(grant.PercentValue, Is.EqualTo(200));
            Assert.That(grant.FlatValue, Is.EqualTo(5_000));
        });
    }

    [Test, Description("A material grant naming a biome with that material's base is stored, since one grant table now covers every tile resource.")]
    public async Task ShouldStoreMaterialModifierGrantWhenBiomeHasTheMaterial()
    {
        await AddAridBiomeAsync();

        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                YieldModifierGrants = [ModifierGrant(TileResource.Stone, BiomeType.Arid, percentValue: 900)]
            }
        ]);

        TechnologyYieldModifierGrant grant = _context.TechnologyYieldModifierGrants.Single();

        Assert.Multiple(() =>
        {
            Assert.That(grant.Resource, Is.EqualTo(TileResource.Stone));
            Assert.That(grant.PercentValue, Is.EqualTo(9_000));
        });
    }

    [Test, Description("A material grant naming a biome with no base for that material is rejected, the same as a food grant, because a null base can never be raised.")]
    public async Task ShouldRejectWhenMaterialModifierGrantNamesBiomeWithNoBaseForMaterial()
    {
        await AddAridBiomeAsync();

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    YieldModifierGrants = [ModifierGrant(TileResource.Bone, BiomeType.Arid, percentValue: 900)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Bone"));
        });
    }

    [Test, Description("A grant naming no biome is accepted without checking any base, because an all-biomes grant is necessarily inert wherever the resource is absent.")]
    public async Task ShouldAllowWhenModifierGrantAppliesToEveryBiome()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                YieldModifierGrants = [ModifierGrant(TileResource.Fish, biome: null, percentValue: 20)]
            }
        ]);

        Assert.That(_context.TechnologyYieldModifierGrants.Single().BiomeTypeId, Is.Null);
    }

    [Test, Description("Grants are replaced wholesale, so a grant dropped from the request is removed rather than left behind.")]
    public async Task ShouldReplaceModifierGrantsWholesaleWhenUpserted()
    {
        await AddAridBiomeAsync();

        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                YieldModifierGrants =
                [
                    ModifierGrant(TileResource.Hunt, BiomeType.Arid, percentValue: 20),
                    ModifierGrant(TileResource.Forage, BiomeType.Arid, percentValue: 20)
                ]
            }
        ]);

        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                YieldModifierGrants = [ModifierGrant(TileResource.Hunt, BiomeType.Arid, percentValue: 30)]
            }
        ]);

        TechnologyYieldModifierGrant grant = _context.TechnologyYieldModifierGrants.Single();

        Assert.Multiple(() =>
        {
            Assert.That(grant.Resource, Is.EqualTo(TileResource.Hunt));
            Assert.That(grant.PercentValue, Is.EqualTo(300));
        });
    }

    [Test, Description("An empty collection clears a technology's grants, so removing the last one through the editor actually removes it.")]
    public async Task ShouldClearModifierGrantsWhenEmptyCollectionSupplied()
    {
        await AddAridBiomeAsync();

        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                YieldModifierGrants = [ModifierGrant(TileResource.Hunt, BiomeType.Arid, percentValue: 20)]
            }
        ]);

        await UpsertAsync([Technology("Stone.Alpha", "Alpha")]);

        Assert.That(_context.TechnologyYieldModifierGrants, Is.Empty);
    }

    [Test, Description("The same resource and biome granted twice by one technology is rejected by name, since in-memory cannot reproduce the unique index that would otherwise catch it.")]
    public async Task ShouldRejectWhenTechnologyGrantsSameResourceAndBiomeTwice()
    {
        await AddAridBiomeAsync();

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    YieldModifierGrants =
                    [
                        ModifierGrant(TileResource.Hunt, BiomeType.Arid, percentValue: 20),
                        ModifierGrant(TileResource.Hunt, BiomeType.Arid, percentValue: 30)
                    ]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Alpha"));
        });
    }

    [Test, Description("A grant with neither a flat nor a percentage part is rejected by name, mirroring CK_TechnologyYieldModifierGrant_HasValue.")]
    public async Task ShouldRejectWhenModifierGrantHasNeitherFlatNorPercent()
    {
        await AddAridBiomeAsync();

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    YieldModifierGrants = [ModifierGrant(TileResource.Hunt, BiomeType.Arid)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Alpha"));
        });
    }

    [Test, Description("A grant naming a biome with no base for its resource is rejected, because no modifier can raise a null base and the grant would be a permanent no-op.")]
    public async Task ShouldRejectWhenModifierGrantNamesBiomeWithNoBaseForResource()
    {
        await AddAridBiomeAsync();

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    YieldModifierGrants = [ModifierGrant(TileResource.Fish, BiomeType.Arid, percentValue: 20)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Fish"));
        });
    }

    [Test, Description("A grant naming a biome that is not in the catalogue at all is rejected, naming the Biomes catalogue as the thing to seed first.")]
    public async Task ShouldRejectWhenModifierGrantNamesUnseededBiome()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    YieldModifierGrants = [ModifierGrant(TileResource.Hunt, BiomeType.Arid, percentValue: 20)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Biomes"));
        });
    }

    #endregion

    #region Officer rank grants

    [Test, Description("MapResource yield bonuses are scaled on the way in and replaced wholesale, so a later upsert reprices one, drops another and adds a third.")]
    public async Task ShouldReplaceMapResourceYieldGrantsWholesale()
    {
        await AddMapResourceTypeAsync("game-birds", BiomeType.Forest, BiomeType.Grassland);

        await UpsertAsync([WithYieldBonuses(YieldBonus("game-birds", percent: 10), YieldBonus("game-birds", percent: 5, BiomeType.Forest))]);
        await UpsertAsync([WithYieldBonuses(YieldBonus("game-birds", percent: 12), YieldBonus("game-birds", percent: 7, BiomeType.Grassland))]);

        Assert.That(
            _context.TechnologyMapResourceYieldGrants.Select(grant => new { grant.BiomeTypeId, grant.MaximumBonus }),
            Is.EquivalentTo(new[] { new { BiomeTypeId = (BiomeType?)null, MaximumBonus = 120L }, new { BiomeTypeId = (BiomeType?)BiomeType.Grassland, MaximumBonus = 70L } }));
    }

    [Test, Description("A yield bonus that is repeated, worth nothing, or names a MapResource or terrain it could never apply to is rejected by name rather than stored doing nothing.")]
    public async Task ShouldRejectAMapResourceYieldGrantThatCouldNeverWork()
    {
        await AddMapResourceTypeAsync("game-birds", BiomeType.Forest);
        await AddMapResourceTypeAsync("timber", BiomeType.Forest, type => type.IsDistribution = true);
        await AddMapResourceTypeAsync("coal", BiomeType.Forest, type => type.IsRenewable = false);
        await AddMapResourceTypeAsync("ore", BiomeType.Forest, type => type.ExtractionMethod = ExtractionMethod.Mine);

        await AssertRejectedAsync(WithYieldBonuses(YieldBonus("game-birds", percent: 10), YieldBonus("GAME-BIRDS", percent: 5)), "Stone.Alpha", "more than once");
        await AssertRejectedAsync(WithYieldBonuses(YieldBonus("game-birds", percent: 0)), "Stone.Alpha", "not above 0");
        await AssertRejectedAsync(WithYieldBonuses(YieldBonus("dodo", percent: 10)), "dodo", "MapResourceTypes catalogue must be seeded first");
        await AssertRejectedAsync(WithYieldBonuses(YieldBonus("timber", percent: 10), YieldBonus("coal", percent: 10), YieldBonus("ore", percent: 10)), "timber, coal, ore");
        await AssertRejectedAsync(WithYieldBonuses(YieldBonus("game-birds", percent: 10, BiomeType.Desert)), "game-birds on Desert");
    }

    [Test, Description("MapResource unlocks and likelihood grants are scaled on the way in and replaced wholesale, so a later upsert retunes one, drops another and adds a third.")]
    public async Task ShouldReplaceMapResourceDiscoveryGrantsWholesaleAsync()
    {
        await AddDiscoveryTypesAsync();
        int typeId = await _context.MapResourceTypes.Where(type => type.Code == "locked").Select(type => type.Id).SingleAsync();
        int categoryId = await _context.MapResourceCategories.Where(category => category.Code == "GrantTargets.locked").Select(category => category.Id).SingleAsync();

        await UpsertAsync([WithUnlocks(Unlock("locked")) with { MapResourceDiscoveryGrants = [Likelihood("locked", flat: 5), Likelihood(category: "GrantTargets.open", flat: 1)] }]);
        await UpsertAsync([WithUnlocks(Unlock("locked", layer: 2)) with { MapResourceDiscoveryGrants = [Likelihood("locked", flat: 7), Likelihood(category: "GrantTargets.locked", percent: -50)] }]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_context.TechnologyMapResourceUnlockGrants.Select(grant => new { grant.MapResourceTypeId, grant.LayerNumber }), Is.EquivalentTo(new[] { new { MapResourceTypeId = typeId, LayerNumber = (int?)2 } }));
            Assert.That(
                _context.TechnologyMapResourceDiscoveryGrants.Select(grant => new { grant.MapResourceTypeId, grant.MapResourceCategoryId, grant.FlatValue, grant.PercentValue }),
                Is.EquivalentTo(new[]
                {
                    new { MapResourceTypeId = (int?)typeId, MapResourceCategoryId = (int?)null, FlatValue = 70L, PercentValue = 0L },
                    new { MapResourceTypeId = (int?)null, MapResourceCategoryId = (int?)categoryId, FlatValue = 0L, PercentValue = -500L }
                }));
        }
    }

    [TestCaseSource(nameof(PointlessDiscoveryGrants))]
    public async Task ShouldRefuseAMapResourceDiscoveryGrantThatDoesNothingAsync(UpsertTechnologyDto technology, string fragment)
    {
        await AddDiscoveryTypesAsync();

        await AssertRejectedAsync(technology, fragment);
    }

    private static IEnumerable<TestCaseData> PointlessDiscoveryGrants()
    {
        yield return Case(WithUnlocks(Unlock("dodo")), "dodo", "An unlock of an unknown type.");
        yield return Case(WithUnlocks(Unlock("open")), "not locked", "An unlock of a type that is not locked.");
        yield return Case(WithUnlocks(Unlock("locked", layer: 1)), "locked layer 1", "An unlock of a layer that is not locked.");
        yield return Case(WithUnlocks(Unlock("locked", layer: 9)), "locked layer 9", "An unlock of a layer the type lacks.");
        yield return Case(WithUnlocks(Unlock("locked"), Unlock("LOCKED")), "more than once", "The same unlock twice.");
        yield return Case(WithLikelihoods(Likelihood("dodo", flat: 1)), "dodo", "A likelihood grant to an unknown type.");
        yield return Case(WithLikelihoods(Likelihood(category: "dodo", flat: 1)), "dodo", "A likelihood grant to an unknown category.");
        yield return Case(WithLikelihoods(Likelihood("obvious", flat: 1)), "found on sight", "A likelihood grant to a type that is never rolled for.");
        yield return Case(WithLikelihoods(Likelihood(flat: 1)), "exactly one", "A likelihood grant to nothing.");
        yield return Case(WithLikelihoods(Likelihood("open", "GrantTargets.open", flat: 1)), "exactly one", "A likelihood grant to both a type and a category.");
        yield return Case(WithLikelihoods(Likelihood("open")), "neither a flat nor a percentage", "A likelihood grant with no value.");
        yield return Case(WithLikelihoods(Likelihood("open", flat: 1), Likelihood("OPEN", percent: 1)), "more than once", "The same likelihood target twice.");

        static TestCaseData Case(UpsertTechnologyDto technology, string fragment, string description)
        {
            return new TestCaseData(technology, fragment).SetDescription(description).SetArgDisplayNames(description);
        }
    }

    [Test, Description("An authored rank grant is stored against its technology, which is how a technology comes to mean more army rather than only more text.")]
    public async Task ShouldStoreTheRankGrantWhenTheTechnologyIsUpsertedAsync()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                OfficerRankGrants = [RankGrant(DomainType.Land, 2)]
            }
        ]);

        TechnologyOfficerRankGrant grant = _context.TechnologyOfficerRankGrants.Single();
        int alphaId = _context.Technologies.Single(technology => technology.Code == "Stone.Alpha").Id;

        Assert.Multiple(() =>
        {
            Assert.That(grant.TechnologyId, Is.EqualTo(alphaId));
            Assert.That(grant.MovementDomain, Is.EqualTo(DomainType.Land));
            Assert.That(grant.Level, Is.EqualTo(2));
        });
    }

    [Test, Description("Grants at the first and last level of the ladder, and on a non-Land seeded domain, are accepted: level 1 is permitted though it is a no-op, and the bounds are inclusive.")]
    public async Task ShouldStoreTheRankGrantsWhenTheLevelsSitOnTheLadderBoundariesAsync()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                OfficerRankGrants =
                [
                    RankGrant(DomainType.Land, 1),
                    RankGrant(DomainType.Land, PlayerOfficerRank.MAX_LEVEL),
                    RankGrant(DomainType.Water, 2)
                ]
            }
        ]);

        Assert.That(
            _context.TechnologyOfficerRankGrants.Select(grant => new { grant.MovementDomain, grant.Level }).ToList(),
            Is.EquivalentTo(new[]
            {
                new { MovementDomain = DomainType.Land, Level = 1 },
                new { MovementDomain = DomainType.Land, Level = PlayerOfficerRank.MAX_LEVEL },
                new { MovementDomain = DomainType.Water, Level = 2 }
            }));
    }

    [Test, Description("The grant collection is replaced wholesale like the others, so removing a grant is possible through the path that added it.")]
    public async Task ShouldReplaceTheRankGrantsWhenTheTechnologyIsUpsertedAgainAsync()
    {
        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                OfficerRankGrants = [RankGrant(DomainType.Land, 2), RankGrant(DomainType.Land, 3)]
            }
        ]);

        await UpsertAsync(
        [
            Technology("Stone.Alpha", "Alpha") with
            {
                OfficerRankGrants = [RankGrant(DomainType.Land, 3)]
            }
        ]);

        TechnologyOfficerRankGrant grant = _context.TechnologyOfficerRankGrants.Single();

        Assert.That(grant.Level, Is.EqualTo(3));

        await UpsertAsync([Technology("Stone.Alpha", "Alpha")]);

        Assert.That(_context.TechnologyOfficerRankGrants, Is.Empty);
    }

    [Test, Description("A grant naming a domain the game never seeds is refused, because it would be accepted and then silently unlock nothing.")]
    public async Task ShouldFailWhenTheRankGrantNamesAnUnseededDomainAsync()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    OfficerRankGrants = [RankGrant(DomainType.NearEarthOrbit, 2)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Alpha").And.Contains("NearEarthOrbit"));
            Assert.That(_context.TechnologyOfficerRankGrants, Is.Empty);
        });
    }

    [Test, Description("A grant naming a level above the ladder's height is refused, for the same reason: there is no row for it to ever write to.")]
    public async Task ShouldFailWhenTheRankGrantLevelIsOutOfRangeAsync()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    OfficerRankGrants = [RankGrant(DomainType.Land, PlayerOfficerRank.MAX_LEVEL + 1)]
                },
                Technology("Stone.Beta", "Beta") with
                {
                    OfficerRankGrants = [RankGrant(DomainType.Land, 0)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Alpha").And.Contains("Stone.Beta"));
            Assert.That(_context.TechnologyOfficerRankGrants, Is.Empty);
        });
    }

    [Test, Description("The same domain and level granted twice by one technology is refused by name, rather than surfacing as a dictionary or key collision.")]
    public async Task ShouldFailWhenTheRankGrantRepeatsADomainAndLevelAsync()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(
            [
                Technology("Stone.Alpha", "Alpha") with
                {
                    OfficerRankGrants = [RankGrant(DomainType.Land, 2), RankGrant(DomainType.Land, 2)]
                }
            ]),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Stone.Alpha").And.Contains("more than once"));
        });
    }

    #endregion

    [Test, Description("A requirement reaches the database with its kind, count and both filters, since a dropped filter would silently widen the rule.")]
    public async Task ShouldStoreRequirementWhenWritten()
    {
        await SeedTerrainAsync();

        await UpsertAsync([Gated(Requirement(3, BiomeType.Arid, CampaignMapGeographyType.Hilly))]);

        TechnologyRequirement requirement = _context.TechnologyRequirements.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(requirement.Kind, Is.EqualTo(TechnologyRequirementKind.SettlementCount));
            Assert.That(requirement.RequiredCount, Is.EqualTo(3));
            Assert.That(requirement.BiomeTypeId, Is.EqualTo(BiomeType.Arid));
            Assert.That(requirement.CampaignMapGeographyTypeId, Is.EqualTo(CampaignMapGeographyType.Hilly));
        }
    }

    [Test, Description("Changing a count updates the row in place, because a delete and reinsert of the same filters can collide on the unique index.")]
    public async Task ShouldUpdateRequirementInPlaceWhenCountChanges()
    {
        await SeedTerrainAsync();
        await UpsertAsync([Gated(Requirement(1, BiomeType.Arid))]);
        int originalId = _context.TechnologyRequirements.Single().Id;

        await UpsertAsync([Gated(Requirement(3, BiomeType.Arid))]);

        TechnologyRequirement requirement = _context.TechnologyRequirements.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(requirement.Id, Is.EqualTo(originalId));
            Assert.That(requirement.RequiredCount, Is.EqualTo(3));
        }
    }

    [Test, Description("A requirement left out of a later upsert is removed, matching how every other child collection is replaced.")]
    public async Task ShouldRemoveRequirementsWhenOmittedFromALaterUpsert()
    {
        await SeedTerrainAsync();
        await UpsertAsync([Gated(Requirement(1, BiomeType.Arid))]);

        await UpsertAsync([Gated()]);

        Assert.That(_context.TechnologyRequirements, Is.Empty);
    }

    [Test, Description("A count below one is rejected by name, because it would always be met and the check constraint cannot say which technology is wrong.")]
    public async Task ShouldRejectWhenRequirementCountIsBelowOne()
    {
        await SeedTerrainAsync();

        await AssertRejectedAsync(Gated(Requirement(0, BiomeType.Arid)), "at least 1", "Stone.Gated");
    }

    [Test, Description("A kind the enum does not define is rejected by name, because the API accepts any number and an uncountable kind would fail every end of Turn.")]
    public async Task ShouldRejectWhenRequirementKindIsUndefined()
    {
        await SeedTerrainAsync();

        await AssertRejectedAsync(Gated(Requirement(1, BiomeType.Arid) with { Kind = (TechnologyRequirementKind)99 }), "kind", "Stone.Gated");
    }

    [Test, Description("The same kind and filters twice is rejected by name, since the two counts would disagree.")]
    public async Task ShouldRejectWhenRequirementRepeatsKindAndFilters()
    {
        await SeedTerrainAsync();

        await AssertRejectedAsync(Gated(Requirement(1, BiomeType.Arid), Requirement(3, BiomeType.Arid)), "same requirement", "Stone.Gated");
    }

    [Test, Description("A biome missing from the catalogue is rejected by name rather than surfacing as a foreign key failure.")]
    public async Task ShouldRejectWhenRequirementNamesUnknownBiome()
    {
        await AssertRejectedAsync(Gated(Requirement(1, BiomeType.Jungle)), "Jungle");
    }

    [Test, Description("A geography missing from the catalogue is rejected by name rather than surfacing as a foreign key failure.")]
    public async Task ShouldRejectWhenRequirementNamesUnknownGeography()
    {
        await AssertRejectedAsync(Gated(Requirement(1, biome: null, CampaignMapGeographyType.Hilly)), "Hilly");
    }

    #region The real seed data

    [Test, Description("The real seed data upserts cleanly - which also proves its prerequisite graph is acyclic, since the upsert rejects a cycle outright.")]
    public async Task ShouldUpsertTheRealSeedData()
    {
        await SeedRealCatalogueDependenciesAsync();

        ServiceResultBase result = await _handler.Handle(
            new UpsertTechnologiesRequest(TechnologySeedData.Build()),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(_context.Technologies.Count(), Is.EqualTo(TechnologySeedData.Build().Count));
        });
    }

    [Test, Description("Re-running the real seed data changes no row counts, which is what makes the seed safe to run over an existing database.")]
    public async Task ShouldBeIdempotentOverTheRealSeedData()
    {
        await SeedRealCatalogueDependenciesAsync();
        await UpsertAsync(TechnologySeedData.Build());

        int technologies = _context.Technologies.Count();
        int prerequisites = _context.TechnologyPrerequisites.Count();
        int experienceMappings = _context.TechnologyExperienceTypes.Count();

        await UpsertAsync(TechnologySeedData.Build());

        Assert.Multiple(() =>
        {
            Assert.That(_context.Technologies.Count(), Is.EqualTo(technologies));
            Assert.That(_context.TechnologyPrerequisites.Count(), Is.EqualTo(prerequisites));
            Assert.That(_context.TechnologyExperienceTypes.Count(), Is.EqualTo(experienceMappings));
        });
    }

    [Test, Description("Every row the catalogue authors reaches the database, so an edge or an experience mapping silently dropped on the way in is noticed.")]
    public async Task ShouldSeedEveryRowTheCatalogueAuthors()
    {
        IReadOnlyCollection<UpsertTechnologyDto> catalogue = TechnologySeedData.Build();

        await SeedRealCatalogueDependenciesAsync();
        await UpsertAsync(catalogue);

        // Counted off the payload rather than written in as literals: the catalogue is hand-edited often, and a figure pinned here would be stale within a
        // repair or two. What is worth pinning is that nothing is lost between the authored rows and the stored ones.
        int authoredEdges = catalogue.Sum(technology => technology.Prerequisites.Count);
        int authoredOptionalEdges = catalogue.Sum(technology => technology.Prerequisites
            .Count(prerequisite => prerequisite.PrerequisiteKind == TechnologyPrerequisiteKind.Optional));
        int authoredExperienceSources = catalogue.Count(technology => technology.ExperienceTypeCodes.Count > 0);
        int authoredModifierGrants = catalogue.Sum(technology => technology.YieldModifierGrants.Count);
        int authoredMapResourceYieldGrants = catalogue.Sum(technology => technology.MapResourceYieldGrants.Count);
        int authoredRankGrants = catalogue.Sum(technology => technology.OfficerRankGrants.Count);
        int authoredRequirements = catalogue.Sum(technology => technology.Requirements.Count);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_context.Technologies.Count(), Is.EqualTo(catalogue.Count));
            Assert.That(_context.TechnologyPrerequisites.Count(), Is.EqualTo(authoredEdges));
            Assert.That(
                _context.TechnologyPrerequisites.Count(edge => edge.PrerequisiteKind == TechnologyPrerequisiteKind.Optional),
                Is.EqualTo(authoredOptionalEdges));
            Assert.That(
                _context.TechnologyExperienceTypes.Select(mapping => mapping.TechnologyId).Distinct().Count(),
                Is.EqualTo(authoredExperienceSources));
            Assert.That(_context.TechnologyYieldModifierGrants.Count(), Is.EqualTo(authoredModifierGrants));
            Assert.That(_context.TechnologyMapResourceYieldGrants.Count(), Is.EqualTo(authoredMapResourceYieldGrants));
            Assert.That(_context.TechnologyOfficerRankGrants.Count(), Is.EqualTo(authoredRankGrants));
            Assert.That(_context.TechnologyRequirements.Count(), Is.EqualTo(authoredRequirements));
        }
    }

    [Test, Description("Every seeded technology sits in the Stone era, since no era has been assigned to any of them yet.")]
    public async Task ShouldSeedEveryTechnologyInTheStoneEraUntilErasAreAssigned()
    {
        await SeedRealCatalogueDependenciesAsync();
        await UpsertAsync(TechnologySeedData.Build());

        Assert.That(_context.Technologies.Select(technology => technology.Era).Distinct(), Is.EqualTo([TechnologyEra.Stone]));
    }

    #endregion

    #region Helpers

    private static UpsertTechnologyDto Technology(string code, string displayName)
    {
        return new UpsertTechnologyDto
        {
            Code = code,
            DisplayName = displayName,
            Era = TechnologyEra.Stone,
            DirectedRequired = 100
        };
    }

    private static UpsertTechnologyPrerequisiteDto Prerequisite(
        string code,
        TechnologyPrerequisiteKind kind = TechnologyPrerequisiteKind.Mandatory)
    {
        return new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = code, PrerequisiteKind = kind };
    }

    private async Task<int> AddAssetAsync(string code)
    {
        var metaCategory = new AssetMetaCategory
        {
            Code = "Probe",
            DisplayName = "Probe",
            SortOrder = 10,
            IconPath = string.Empty
        };

        var category = new AssetCategory
        {
            Code = "Probe.Category",
            DisplayName = "Probe Category",
            SortOrder = 10,
            CategoryType = AssetCategoryType.StandaloneAssets,
            MetaCategory = metaCategory
        };

        // Saved ahead of the Asset, because StorageClassId is required and so cannot wait for the navigation to be fixed up at SaveChanges.
        var storageClass = new StorageClass { Code = $"{code}.Class", DisplayName = $"{code} Class" };
        _context.StorageClasses.Add(storageClass);
        await _context.SaveChangesAsync();

        var asset = new Asset
        {
            Code = code,
            DisplayName = code,
            IconPath = string.Empty,
            IsGradedAsset = false,
            SortOrder = 10,
            MetaCategory = metaCategory,
            Category = category,
            StorageClassId = storageClass.Id
        };

        _context.Assets.Add(asset);
        await _context.SaveChangesAsync();

        return asset.Id;
    }

    private async Task<int> AddExperienceTypeAsync(string code)
    {
        var experienceType = new ExperienceType
        {
            Code = code,
            DisplayName = code,
            IconPath = string.Empty,
            SortOrder = 10
        };

        _context.ExperienceTypes.Add(experienceType);
        await _context.SaveChangesAsync();

        return experienceType.Id;
    }

    /// <summary>
    /// Seeds what the real technology catalogue resolves against: its experience types by code, and the real biomes and geographies its grants and requirements name.
    /// </summary>
    /// <remarks>
    /// These are the same dependencies <c>TechnologySeedStep.DependsOn</c> declares, so a grant authored against a biome with no base for the resource fails here
    /// rather than at seed time.
    /// </remarks>
    private async Task SeedRealCatalogueDependenciesAsync()
    {
        await SeedExperienceTypesAsync();
        await SeedTerrainAsync();
        await SeededGrantTargets.AddAsync(_context);
    }

    /// <summary>
    /// Every seeded biome and geography, which grants and requirements name.
    /// </summary>
    private async Task SeedTerrainAsync()
    {
        _context.CampaignBiomes.AddRange(SeededBiomes.BuildAllExcept());
        _context.CampaignGeographies.AddRange(SeededGeographies.BuildAll());
        await _context.SaveChangesAsync();
    }

    private static UpsertTechnologyDto Gated(params UpsertTechnologyRequirementDto[] requirements)
    {
        return Technology("Stone.Gated", "Gated") with { Requirements = requirements };
    }

    private static UpsertTechnologyRequirementDto Requirement(int requiredCount, BiomeType? biome, CampaignMapGeographyType? geography = null)
    {
        return new UpsertTechnologyRequirementDto
        {
            Kind = TechnologyRequirementKind.SettlementCount,
            RequiredCount = requiredCount,
            BiomeTypeId = biome,
            CampaignMapGeographyTypeId = geography
        };
    }

    /// <summary>
    /// Upserts one technology and expects a single error containing every fragment, with nothing written.
    /// </summary>
    private async Task AssertRejectedAsync(UpsertTechnologyDto technology, params string[] fragments)
    {
        ServiceResultBase result = await _handler.Handle(new UpsertTechnologiesRequest([technology]), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(_context.Technologies, Is.Empty);

            foreach (string fragment in fragments)
            {
                Assert.That(string.Join("; ", result.Errors), Does.Contain(fragment));
            }
        }
    }

    /// <summary>
    /// Seeds the real experience type catalogue, which the real technology seed data names by code.
    /// </summary>
    private async Task SeedExperienceTypesAsync()
    {
        var handler = new UpsertExperienceTypesHandler(new NullLogger<UpsertExperienceTypesHandler>(), _context);

        ServiceResultBase result = await handler.Handle(
            new UpsertExperienceTypesRequest(ExperienceTypeSeedData.Build()),
            CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
    }

    private async Task UpsertAsync(IReadOnlyCollection<UpsertTechnologyDto> technologies)
    {
        ServiceResultBase result = await _handler.Handle(new UpsertTechnologiesRequest(technologies), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
    }

    /// <summary>
    /// A biome with Forage, Hunt and Stone bases but no Fish, Fodder or Bone, so a grant naming an absent base can be told from one naming a present base.
    /// </summary>
    private async Task AddAridBiomeAsync()
    {
        _context.CampaignBiomes.Add(new CampaignBiome
        {
            BiomeTypeId = BiomeType.Arid,
            Name = "Arid",
            MovementCost = 1m,
            IsTraversable = true,
            MapEditorHtmlColor = "#fcfda4",
            RegenerationPercent = 0.15m,
            BaseForageValue = ScaledAmount.FromWhole(30).RawValue,
            BaseHuntValue = ScaledAmount.FromWhole(30).RawValue,
            BaseStoneValue = ScaledAmount.FromWhole(5).RawValue
        });

        await _context.SaveChangesAsync();
    }

    private static UpsertTechnologyYieldModifierGrantDto ModifierGrant(
        TileResource resource,
        BiomeType? biome,
        int flatValue = 0,
        int percentValue = 0)
    {
        return new UpsertTechnologyYieldModifierGrantDto
        {
            Resource = resource,
            BiomeTypeId = biome,
            FlatValue = flatValue,
            PercentValue = percentValue
        };
    }

    private static UpsertTechnologyDto WithYieldBonuses(params UpsertTechnologyMapResourceYieldGrantDto[] grants)
    {
        return Technology("Stone.Alpha", "Alpha") with { MapResourceYieldGrants = grants };
    }

    private static UpsertTechnologyMapResourceYieldGrantDto YieldBonus(string mapResourceTypeCode, int percent, BiomeType? biome = null)
    {
        return new UpsertTechnologyMapResourceYieldGrantDto { MapResourceTypeCode = mapResourceTypeCode, BiomeTypeId = biome, MaximumBonusPercent = percent };
    }

    private static UpsertTechnologyDto WithUnlocks(params UpsertTechnologyMapResourceUnlockGrantDto[] grants)
    {
        return Technology("Stone.Alpha", "Alpha") with { MapResourceUnlockGrants = grants };
    }

    private static UpsertTechnologyDto WithLikelihoods(params UpsertTechnologyMapResourceDiscoveryGrantDto[] grants)
    {
        return Technology("Stone.Alpha", "Alpha") with { MapResourceDiscoveryGrants = grants };
    }

    private static UpsertTechnologyMapResourceUnlockGrantDto Unlock(string type, int? layer = null)
    {
        return new UpsertTechnologyMapResourceUnlockGrantDto { MapResourceTypeCode = type, LayerNumber = layer };
    }

    private static UpsertTechnologyMapResourceDiscoveryGrantDto Likelihood(string? type = null, string? category = null, int flat = 0, int percent = 0)
    {
        return new UpsertTechnologyMapResourceDiscoveryGrantDto { MapResourceTypeCode = type, MapResourceCategoryCode = category, FlatValue = flat, PercentValue = percent };
    }

    /// <summary>
    /// Adds a type that is locked along with its second layer, one that is rolled for, and one that is always found on sight.
    /// </summary>
    private async Task AddDiscoveryTypesAsync()
    {
        await AddMapResourceTypeAsync("open");
        await AddMapResourceTypeAsync("obvious", BiomeType.Forest, type => type.IsFoundOnSight = true);
        await AddMapResourceTypeAsync("locked", BiomeType.Forest, type =>
        {
            type.IsLockedUntilTechnology = true;
            type.Layers = [new MapResourceTypeLayer { LayerNumber = 1 }, new MapResourceTypeLayer { LayerNumber = 2, IsLockedUntilTechnology = true }];
        });
    }

    private async Task AddMapResourceTypeAsync(string code, params BiomeType[] habitatBiomes)
    {
        _context.MapResourceTypes.Add(SeededGrantTargets.BuildMapResourceType(code, habitatBiomes));
        await _context.SaveChangesAsync();
    }

    private async Task AddMapResourceTypeAsync(string code, BiomeType habitatBiome, Action<MapResourceType> change)
    {
        MapResourceType type = SeededGrantTargets.BuildMapResourceType(code, habitatBiome);
        change(type);

        _context.MapResourceTypes.Add(type);
        await _context.SaveChangesAsync();
    }

    private static UpsertTechnologyOfficerRankGrantDto RankGrant(DomainType movementDomain, int level)
    {
        return new UpsertTechnologyOfficerRankGrantDto
        {
            MovementDomain = movementDomain,
            Level = level
        };
    }

    #endregion
}
