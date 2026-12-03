using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>
/// Reads a player's in-use officer rank ladder for a domain — the basis for an organisation hierarchy's tier
/// cap and its per-tier rank titles.
/// </summary>
public static class OfficerRankLadder
{
    /// <summary>
    /// The unlocked, in-use rank titles for a player, in a domain, ordered by level (index 0 = level 1). When the
    /// player has no persisted rows for the domain (e.g. an un-seeded game), only the bottom level's default title is returned.
    /// </summary>
    /// <remarks>
    /// The fallback is the bottom level alone because returning the whole default ladder would hand an unseeded domain full tier depth for free.
    /// </remarks>
    public static async Task<IReadOnlyList<string>> GetInUseRankTitlesAsync(
        AscendantEmpireContext context,
        int playerId,
        DomainType domain,
        CancellationToken cancelToken)
    {
        List<(int Level, string Title, bool InUse, bool IsUnlocked)> rows = await context.PlayerOfficerRanks
            .AsNoTracking()
            .Where(r => r.PlayerId == playerId && r.MovementDomain == domain)
            .OrderBy(r => r.Level)
            .Select(r => new ValueTuple<int, string, bool, bool>(r.Level, r.Title, r.InUse, r.IsUnlocked))
            .ToListAsync(cancelToken);

        List<string> inUseTitles = [.. rows.Where(r => r.InUse && r.IsUnlocked).OrderBy(r => r.Level).Select(r => r.Title)];

        if (inUseTitles.Count == 0)
        {
            return [.. MilitaryOrganisationDefaults.RanksForDomain(domain).Take(1).Select(d => d.Title)];
        }

        return inUseTitles;
    }

    /// <summary>
    /// The soldier ceilings of the unlocked, in-use ranks, in the same order and under the same filter as
    /// <see cref="GetInUseRankTitlesAsync"/> (index 0 = level 1). A null entry means that rank has no ceiling.
    /// </summary>
    /// <remarks>
    /// This query deliberately mirrors <see cref="GetInUseRankTitlesAsync"/> (same filter, order and fallback) so the lists stay index-aligned;
    /// the tests pin that mirroring from either side.
    /// </remarks>
    public static async Task<IReadOnlyList<int?>> GetInUseRankCeilingsAsync(
        AscendantEmpireContext context,
        int playerId,
        DomainType domain,
        CancellationToken cancelToken)
    {
        List<(int Level, int? MaxSoldiers, bool InUse, bool IsUnlocked)> rows = await context.PlayerOfficerRanks
            .AsNoTracking()
            .Where(r => r.PlayerId == playerId && r.MovementDomain == domain)
            .OrderBy(r => r.Level)
            .Select(r => new ValueTuple<int, int?, bool, bool>(r.Level, r.MaxSoldiers, r.InUse, r.IsUnlocked))
            .ToListAsync(cancelToken);

        List<int?> inUseCeilings = [.. rows.Where(r => r.InUse && r.IsUnlocked).OrderBy(r => r.Level).Select(r => r.MaxSoldiers)];

        if (inUseCeilings.Count == 0)
        {
            return [.. MilitaryOrganisationDefaults.RanksForDomain(domain).Take(1).Select(d => d.MaxSoldiers)];
        }

        return inUseCeilings;
    }
}
