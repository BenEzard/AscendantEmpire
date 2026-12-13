using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Structures.Handlers;
using AscendantEmpire.BackendContracts.Structures;
using AscendantEmpire.Domain.Entities.Structures;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Structures.Handlers;

/// <summary>
/// Tests how the Structure upsert matches codes against the catalogue and against each other.
/// </summary>
/// <remarks>
/// In-memory: the handler reads the whole catalogue and matches codes itself, so nothing here depends on the database's collation.
/// </remarks>
[TestFixture]
internal class UpsertStructuresHandlerTests : InMemoryTestBase
{
    [Test, Description("A code whose casing alone changed edits the stored row and keeps its stored casing, since a second row would be refused by the case-insensitive index.")]
    public async Task ShouldUpdateTheStoredRowWhenOnlyTheCasingOfTheCodeChangedAsync()
    {
        UpsertStructureDto structure = StructureSeedData.Build().First();

        ServiceResultBase created = await UpsertAsync(structure);
        ServiceResultBase updated = await UpsertAsync(structure with { Code = structure.Code.ToUpperInvariant(), Name = "Renamed" });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Structure stored = context.Structures.Single();

        Assert.Multiple(() =>
        {
            Assert.That(created.HasSucceeded, Is.True, string.Join("; ", created.Errors));
            Assert.That(updated.HasSucceeded, Is.True, string.Join("; ", updated.Errors));
            Assert.That(stored.Code, Is.EqualTo(structure.Code));
            Assert.That(stored.Name, Is.EqualTo("Renamed"));
        });
    }

    [Test, Description("Two codes differing only in case are refused by name, rather than passing validation and colliding on the unique index.")]
    public async Task ShouldRejectCodesDifferingOnlyInCaseWithinOneRequestAsync()
    {
        UpsertStructureDto structure = StructureSeedData.Build().First();

        ServiceResultBase result = await UpsertAsync(structure, structure with { Code = structure.Code.ToUpperInvariant() });

        Assert.Multiple(() =>
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains(structure.Code));
        });
    }

    private async Task<ServiceResultBase> UpsertAsync(params UpsertStructureDto[] structures)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new UpsertStructuresHandler(new NullLogger<UpsertStructuresHandler>(), context);

        return await handler.Handle(new UpsertStructuresRequest(structures), CancellationToken.None);
    }
}
