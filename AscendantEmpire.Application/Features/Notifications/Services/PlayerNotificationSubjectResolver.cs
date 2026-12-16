using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Notifications;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Notifications.Services;

/// <summary>
/// Resolves what a notification's subject points at into the display name it currently carries.
/// </summary>
/// <remarks>
/// <para>
/// The one place that knows how to turn a subject into a name, which is why it is here rather than inside the handler. A notification stores a type and an id
/// rather than a name precisely so that every writer is spared this: whatever process raises a Settlement notification should not also have to know how to look
/// a Settlement's name up.
/// </para>
/// <para>
/// One query per subject type actually present, narrowed to the ids in play, and skipped entirely for a type nothing references — the same shape as
/// <c>TechnologyGrantTargetResolver</c>, which does this across its catalogues.
/// </para>
/// </remarks>
internal static class PlayerNotificationSubjectResolver
{
    /// <summary>
    /// Loads the current display name of every subject named.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="subjects">The distinct subjects to resolve. Duplicates are harmless.</param>
    /// <param name="cancellationToken">Cancels the work in flight.</param>
    /// <returns>A name per subject that still exists. A subject that has gone is simply absent.</returns>
    public static async Task<IReadOnlyDictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string>> LoadAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<(PlayerNotificationSubjectType SubjectType, int SubjectId)> subjects,
        CancellationToken cancellationToken)
    {
        Dictionary<(PlayerNotificationSubjectType SubjectType, int SubjectId), string> namesBySubject = [];

        int[] technologyIds = [.. subjects
            .Where(subject => subject.SubjectType == PlayerNotificationSubjectType.Technology)
            .Select(subject => subject.SubjectId)
            .Distinct()];

        if (technologyIds.Length > 0)
        {
            var technologies = await context.Technologies
                .AsNoTracking()
                .Where(technology => technologyIds.Contains(technology.Id))
                .Select(technology => new { technology.Id, technology.DisplayName })
                .ToArrayAsync(cancellationToken);

            foreach (var technology in technologies)
            {
                namesBySubject[(PlayerNotificationSubjectType.Technology, technology.Id)] = technology.DisplayName;
            }
        }

        int[] settlementIds = [.. subjects
            .Where(subject => subject.SubjectType == PlayerNotificationSubjectType.Settlement)
            .Select(subject => subject.SubjectId)
            .Distinct()];

        if (settlementIds.Length > 0)
        {
            var settlements = await context.Settlements
                .AsNoTracking()
                .Where(settlement => settlementIds.Contains(settlement.Id) && settlement.Name != null)
                .Select(settlement => new { settlement.Id, settlement.Name })
                .ToArrayAsync(cancellationToken);

            foreach (var settlement in settlements)
            {
                namesBySubject[(PlayerNotificationSubjectType.Settlement, settlement.Id)] = settlement.Name!;
            }
        }

        return namesBySubject;
    }
}
