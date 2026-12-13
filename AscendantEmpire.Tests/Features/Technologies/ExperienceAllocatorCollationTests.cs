using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Classes;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Entities.Technologies;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Pins <see cref="ExperienceAllocator"/> against an experience type stored in a casing other than the one the code names.
/// </summary>
/// <remarks>
/// Containerised because the in-memory provider compares strings ordinally and would not return the row at all. Everything else about the allocator is covered by
/// <see cref="ExperienceAllocatorTests"/>.
/// </remarks>
[TestFixture]
internal class ExperienceAllocatorCollationTests : SqlServerTestBase
{
    [Test, Description("Experience accrues to a type stored in another casing, since a refusal is only logged and the Player would silently lose the whole Turn's points.")]
    public async Task ShouldAccrueWhenTheTypeIsStoredInAnotherCasingAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var exploration = new ExperienceType
        {
            Code = ExperienceTypeCodes.EXPLORATION.ToUpperInvariant(),
            DisplayName = "Exploration",
            IconPath = string.Empty,
            SortOrder = 10
        };

        context.ExperienceTypes.Add(exploration);
        await context.SaveChangesAsync();

        ServiceResultBase result = await new ExperienceAllocator(new NullLogger<ExperienceAllocator>()).AccrueAsync(
            context,
            gameId: 1,
            playerId: 7,
            new Dictionary<string, int> { [ExperienceTypeCodes.EXPLORATION] = 3 },
            CancellationToken.None);

        // Read from the tracker, because saving would need a whole Game and Player behind the row.
        PendingExperienceAccrual? accrual = context.PendingExperienceAccruals.Local.SingleOrDefault();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(accrual?.ExperienceTypeId, Is.EqualTo(exploration.Id));
            Assert.That(accrual?.Points, Is.EqualTo(3));
        }
    }
}
