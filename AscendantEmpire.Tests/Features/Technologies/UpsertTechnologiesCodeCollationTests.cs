using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Pins the technology upsert against the case-insensitive collation its codes are stored under.
/// </summary>
/// <remarks>
/// Containerised because the handler narrows its reads to the request's codes, and the in-memory provider compares those ordinally, so it would never return the
/// differently-cased row the tests are about.
/// </remarks>
[TestFixture]
internal class UpsertTechnologiesCodeCollationTests : SqlServerTestBase
{
    private const string _FORAGING_CODE = "Stone.Foraging";
    private const string _HUNTING_CODE = "Stone.Hunting";
    private const string _EXPERIENCE_TYPE_CODE = "Biome.Coastal";

    [Test, Description("A technology whose code was only re-cased edits the stored row and keeps its stored casing, instead of failing the save on the unique index.")]
    public async Task ShouldUpdateTheStoredTechnologyWhenOnlyTheCasingOfItsCodeChangedAsync()
    {
        await UpsertAsync(Technology(_FORAGING_CODE, "Foraging"));

        await UpsertAsync(Technology(_FORAGING_CODE.ToUpperInvariant(), "Gathering"));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Technology stored = await context.Technologies.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Code, Is.EqualTo(_FORAGING_CODE));
            Assert.That(stored.DisplayName, Is.EqualTo("Gathering"));
        }
    }

    [Test, Description("A re-cased prerequisite updates the stored edge in place, since treating it as a different edge would delete and re-add one primary key.")]
    public async Task ShouldKeepThePrerequisiteWhenOnlyTheCasingOfItsCodeChangedAsync()
    {
        await UpsertAsync(
            Technology(_FORAGING_CODE, "Foraging"),
            Technology(_HUNTING_CODE, "Hunting") with { Prerequisites = [Prerequisite(_FORAGING_CODE, TechnologyPrerequisiteKind.Mandatory)] });

        // Hunting alone, so the prerequisite is resolved from the database rather than from the request.
        await UpsertAsync(
            Technology(_HUNTING_CODE, "Hunting") with
            {
                SortOrder = 20,
                Prerequisites = [Prerequisite(_FORAGING_CODE.ToUpperInvariant(), TechnologyPrerequisiteKind.Optional)]
            });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        TechnologyPrerequisite edge = await context.TechnologyPrerequisites.Include(prerequisite => prerequisite.PrerequisiteTechnology).SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(edge.PrerequisiteTechnology.Code, Is.EqualTo(_FORAGING_CODE));
            Assert.That(edge.PrerequisiteKind, Is.EqualTo(TechnologyPrerequisiteKind.Optional));
        }
    }

    [Test, Description("An experience type named in a casing other than the stored one resolves, since a re-cased catalogue entry keeps the casing it was first stored under.")]
    public async Task ShouldResolveAReferenceWhenItsCasingDiffersFromTheStoredCodeAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.ExperienceTypes.Add(new ExperienceType
            {
                Code = _EXPERIENCE_TYPE_CODE,
                DisplayName = "Coastal",
                IconPath = string.Empty,
                SortOrder = 10
            });

            await context.SaveChangesAsync();
        }

        await UpsertAsync(Technology(_FORAGING_CODE, "Foraging") with
        {
            ExperienceRequired = 100,
            ExperienceTypeCodes = [_EXPERIENCE_TYPE_CODE.ToUpperInvariant()]
        });

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Assert.That(await verify.TechnologyExperienceTypes.CountAsync(), Is.EqualTo(1));
    }

    [Test, Description("A cycle closed through a differently-cased code is still a cycle, and nothing but this check stands between it and an unplayable game.")]
    public async Task ShouldRejectACycleWhenItsCodesDifferInCasingAsync()
    {
        await UpsertAsync(
            Technology(_FORAGING_CODE, "Foraging"),
            Technology(_HUNTING_CODE, "Hunting") with { Prerequisites = [Prerequisite(_FORAGING_CODE, TechnologyPrerequisiteKind.Mandatory)] });

        ServiceResultBase result = await SendAsync(
            Technology(_FORAGING_CODE.ToUpperInvariant(), "Foraging") with
            {
                Prerequisites = [Prerequisite(_HUNTING_CODE.ToUpperInvariant(), TechnologyPrerequisiteKind.Mandatory)]
            });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("cycle"));
        }
    }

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

    private static UpsertTechnologyPrerequisiteDto Prerequisite(string code, TechnologyPrerequisiteKind kind)
    {
        return new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = code, PrerequisiteKind = kind };
    }

    private async Task UpsertAsync(params UpsertTechnologyDto[] technologies)
    {
        ServiceResultBase result = await SendAsync(technologies);

        Assert.That(result.HasSucceeded, Is.True, $"Upsert failed: {string.Join("; ", result.Errors)}");
    }

    /// <summary>
    /// Sends one request over a fresh context, so stored rows are read back through the collation rather than found already tracked.
    /// </summary>
    private async Task<ServiceResultBase> SendAsync(params UpsertTechnologyDto[] technologies)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new UpsertTechnologiesHandler(new NullLogger<UpsertTechnologiesHandler>(), context);

        return await handler.Handle(new UpsertTechnologiesRequest(technologies), CancellationToken.None);
    }
}
