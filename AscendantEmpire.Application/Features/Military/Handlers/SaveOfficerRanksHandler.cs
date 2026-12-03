using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.Military.SaveOfficerRanks;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Military.Handlers;

/// <summary>
/// Bulk-saves the calling player's officer rank titles and in-use flags, updating the seeded rows in place.
/// </summary>
/// <remarks>
/// The server owns which levels exist and which are unlocked, so a save never inserts, deletes or unlocks a row.
/// </remarks>
public record SaveOfficerRanksRequest(int PlayerId, IReadOnlyCollection<SaveOfficerRankDto> Ranks) : IRequest<ServiceResultBase>;

internal class SaveOfficerRanksHandler(
    ILogger<SaveOfficerRanksHandler> logger,
    AscendantEmpireContext context
) : IRequestHandler<SaveOfficerRanksRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(SaveOfficerRanksRequest request, CancellationToken cancelToken)
    {
        List<string> errors = Validate(request.Ranks);
        if (errors.Count > 0)
        {
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(SaveOfficerRanksRequest), string.Join("; ", errors));
            return ServiceResultBase.Fail(errors);
        }

        List<DomainType> requestDomains = [.. request.Ranks.Select(r => r.MovementDomain).Distinct()];

        List<PlayerOfficerRank> existing = await context.PlayerOfficerRanks
            .Where(r => r.PlayerId == request.PlayerId)
            .Where(r => requestDomains.Contains(r.MovementDomain))
            .ToListAsync(cancelToken);

        Dictionary<(DomainType Domain, int Level), PlayerOfficerRank> existingByKey =
            existing.ToDictionary(r => (r.MovementDomain, r.Level));

        List<string> rowErrors = ValidateAgainstStoredRows(request.Ranks, existing, existingByKey);
        if (rowErrors.Count > 0)
        {
            logger.LogWarning("Stored-row validation failed for {Request}. Errors: {Errors}", nameof(SaveOfficerRanksRequest), string.Join("; ", rowErrors));
            return ServiceResultBase.Fail(rowErrors);
        }

        foreach (SaveOfficerRankDto dto in request.Ranks)
        {
            PlayerOfficerRank row = existingByKey[(dto.MovementDomain, dto.Level)];

            if (!string.IsNullOrWhiteSpace(dto.Title))
            {
                row.Title = dto.Title;
            }

            row.InUse = dto.InUse;
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Saved {Count} officer rank row(s) for player {PlayerId}.", request.Ranks.Count, request.PlayerId);

        return ServiceResultBase.SuccessNoContent();
    }

    /// <summary>
    /// Checks the posted ranks against the stored rows: every level must already exist, a level put in use must
    /// be unlocked, and the resulting in-use levels in each domain must run contiguously from level 1.
    /// </summary>
    /// <remarks>
    /// The contiguity check runs over the state after the save, so a stored level the payload omits still counts
    /// at its stored in-use value. Level 1 must be in use, since an empty set would leave a tier no rank commands.
    /// </remarks>
    private static List<string> ValidateAgainstStoredRows(
        IReadOnlyCollection<SaveOfficerRankDto> ranks,
        List<PlayerOfficerRank> existing,
        Dictionary<(DomainType Domain, int Level), PlayerOfficerRank> existingByKey)
    {
        List<string> errors = [];

        foreach (SaveOfficerRankDto rank in ranks)
        {
            if (!existingByKey.TryGetValue((rank.MovementDomain, rank.Level), out PlayerOfficerRank? row))
            {
                errors.Add($"Rank level {rank.Level} ({rank.MovementDomain}) does not exist for this player.");
            }
            else if (rank.InUse && !row.IsUnlocked)
            {
                errors.Add($"Rank level {rank.Level} ({rank.MovementDomain}) is not unlocked and cannot be put in use.");
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        Dictionary<(DomainType Domain, int Level), bool> postedInUse = ranks.ToDictionary(r => (r.MovementDomain, r.Level), r => r.InUse);

        foreach (IGrouping<DomainType, PlayerOfficerRank> domainRows in existing.GroupBy(r => r.MovementDomain))
        {
            List<int> inUseLevels = [.. domainRows
                .Where(r => postedInUse.GetValueOrDefault((r.MovementDomain, r.Level), r.InUse))
                .Select(r => r.Level)
                .Order()];

            if (inUseLevels.Count == 0 || !inUseLevels.SequenceEqual(Enumerable.Range(1, inUseLevels.Count)))
            {
                errors.Add($"The in-use rank levels for {domainRows.Key} must be contiguous from level 1.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Shape-validates the posted ranks: levels in range, no duplicate (domain, level), and a non-blank title on
    /// any level that is in use.
    /// </summary>
    private static List<string> Validate(IReadOnlyCollection<SaveOfficerRankDto> ranks)
    {
        List<string> errors = [];

        foreach (SaveOfficerRankDto rank in ranks)
        {
            if (rank.Level < 1 || rank.Level > PlayerOfficerRank.MAX_LEVEL)
            {
                errors.Add($"Rank level {rank.Level} ({rank.MovementDomain}) is out of range 1..{PlayerOfficerRank.MAX_LEVEL}.");
            }

            if (rank.InUse && string.IsNullOrWhiteSpace(rank.Title))
            {
                errors.Add($"Rank level {rank.Level} ({rank.MovementDomain}) is in use but has no title.");
            }
        }

        List<string> duplicates = [.. ranks
            .GroupBy(r => new { r.MovementDomain, r.Level })
            .Where(g => g.Count() > 1)
            .Select(g => $"Rank level {g.Key.Level} ({g.Key.MovementDomain}) is specified multiple times.")];

        errors.AddRange(duplicates);

        return errors;
    }
}
