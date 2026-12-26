using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.Military.SaveOrganisationStructure;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Military.Handlers;

/// <summary>
/// Saves (creates or replaces) the calling player's organisation structure for a single tag. The whole tier
/// set is replaced with the supplied tiers.
/// </summary>
/// <remarks>
/// Validation is structural (tier count, contiguity, positive multipliers) plus, for a tag with a movement domain, the rank ceiling: each tier's
/// compounded size may not exceed the soldier ceiling of the rank at its level. A tag with no domain has no ladder and saves unchecked. The
/// fan-out ≥ 2 design rule is not yet enforced; see the outstanding-work list.
/// </remarks>
public record SaveOrganisationStructureRequest(int PlayerId, int TagId, IReadOnlyCollection<SaveOrganisationTierDto> Tiers)
    : IRequest<ServiceResultBase>;

internal class SaveOrganisationStructureHandler(
    ILogger<SaveOrganisationStructureHandler> logger,
    AscendantEmpireContext context
) : IRequestHandler<SaveOrganisationStructureRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(SaveOrganisationStructureRequest request, CancellationToken cancelToken)
    {
        // The tag must exist and be an organisation group.
        Tag? tag = await context.Tags
            .FirstOrDefaultAsync(t => t.Id == request.TagId, cancelToken);

        if (tag is null || tag.TagType != TagType.MilitaryOrganisationalGroup)
        {
            return ServiceResultBase.NotFound($"No military organisation tag exists with id {request.TagId}.");
        }

        List<string> errors = Validate(request.Tiers);
        if (errors.Count > 0)
        {
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(SaveOrganisationStructureRequest), string.Join("; ", errors));
            return ServiceResultBase.Fail(errors);
        }

        // Domain-derived tier cap: a tier maps positionally to an officer rank, so the tier count may not
        // exceed what the tag's domain's rank ladder allows (the in-use rank count, capped at the structural
        // maximum). A tag with no domain is only bound by the structural maximum already checked above.
        if (tag.MovementDomain is not null)
        {
            IReadOnlyList<string> rankTitles = await OfficerRankLadder.GetInUseRankTitlesAsync(context, request.PlayerId, tag.MovementDomain.Value, cancelToken);
            int maxTiers = MilitaryOrganisationDefaults.MaxTiersForRankCount(rankTitles.Count);

            if (request.Tiers.Count > maxTiers)
            {
                logger.LogWarning("Rejected organisation save: {Count} tiers exceed the {Max}-tier cap for domain {Domain}.",
                    request.Tiers.Count, maxTiers, tag.MovementDomain.Value);
                return ServiceResultBase.Fail(
                    $"This organisation group's domain allows at most {maxTiers} tier(s); {request.Tiers.Count} were supplied.");
            }

            IReadOnlyList<int?> ceilings = await OfficerRankLadder.GetInUseRankCeilingsAsync(context, request.PlayerId, tag.MovementDomain.Value, cancelToken);
            List<string> sizeErrors = ValidateTierSizes(request.Tiers, ceilings);
            if (sizeErrors.Count > 0)
            {
                logger.LogWarning("Rejected organisation save for domain {Domain}. Errors: {Errors}", tag.MovementDomain.Value, string.Join("; ", sizeErrors));
                return ServiceResultBase.Fail(sizeErrors);
            }
        }

        PlayerOrganisationStructure? structure = await context.PlayerOrganisationStructures
            .Include(s => s.Tiers)
            .FirstOrDefaultAsync(s => s.PlayerId == request.PlayerId && s.TagId == request.TagId, cancelToken);

        if (structure is null)
        {
            structure = new PlayerOrganisationStructure
            {
                PlayerId = request.PlayerId,
                TagId = request.TagId,
            };
            context.PlayerOrganisationStructures.Add(structure);
        }

        // Upsert tiers by TierIndex: update the overlap in place (keeping their ids), insert new indices,
        // and delete any indices the request dropped. Only genuinely added/removed tiers churn; the
        // structure row itself always keeps its id. (For a freshly-created structure, Tiers is empty, so
        // every request tier is an insert.)
        Dictionary<int, PlayerOrganisationStructureTier> existingByIndex =
            structure.Tiers.ToDictionary(t => t.TierIndex);

        HashSet<int> requestIndices = [.. request.Tiers.Select(t => t.TierIndex)];

        foreach (SaveOrganisationTierDto tier in request.Tiers.OrderBy(t => t.TierIndex))
        {
            if (existingByIndex.TryGetValue(tier.TierIndex, out PlayerOrganisationStructureTier? row))
            {
                row.Name = tier.Name;
                row.NamePlural = tier.NamePlural;
                row.Multiplier = tier.Multiplier;
            }
            else
            {
                structure.Tiers.Add(new PlayerOrganisationStructureTier
                {
                    TierIndex = tier.TierIndex,
                    Name = tier.Name,
                    NamePlural = tier.NamePlural,
                    Multiplier = tier.Multiplier,
                });
            }
        }

        // Delete the tiers whose index is no longer present in the request.
        List<PlayerOrganisationStructureTier> tiersToRemove =
            [.. existingByIndex.Values.Where(t => !requestIndices.Contains(t.TierIndex))];

        foreach (PlayerOrganisationStructureTier tier in tiersToRemove)
        {
            structure.Tiers.Remove(tier);
            context.PlayerOrganisationStructureTiers.Remove(tier);
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Saved organisation structure ({TierCount} tiers) for player {PlayerId}, tag {TagId}.",
            request.Tiers.Count, request.PlayerId, request.TagId);

        return ServiceResultBase.SuccessNoContent();
    }

    /// <summary>
    /// Checks each tier's compounded size (the running product of multipliers from tier 1 up to it) against the soldier ceiling of the rank at the same level.
    /// </summary>
    /// <remarks>
    /// Tier index matches rank level directly, which holds because the in-use ranks are always contiguous from level 1. A null ceiling imposes nothing.
    /// The comparison is inclusive. The running size is a long clamped to <see cref="int.MaxValue"/> between tiers, which no int ceiling can reach, so a chain
    /// of large multipliers cannot overflow into a false pass.
    /// </remarks>
    private static List<string> ValidateTierSizes(IReadOnlyCollection<SaveOrganisationTierDto> tiers, IReadOnlyList<int?> ceilings)
    {
        List<string> errors = [];
        long compoundedSize = 1;

        foreach (SaveOrganisationTierDto tier in tiers.OrderBy(t => t.TierIndex))
        {
            compoundedSize *= tier.Multiplier;

            int? ceiling = tier.TierIndex <= ceilings.Count ? ceilings[tier.TierIndex - 1] : null;
            if (ceiling is not null && compoundedSize > ceiling.Value)
            {
                errors.Add($"Tier {tier.TierIndex} would hold {compoundedSize} troops, over the {ceiling.Value} its rank may command.");
            }

            compoundedSize = Math.Min(compoundedSize, int.MaxValue);
        }

        return errors;
    }

    /// <summary>
    /// Structural validation: 1..MAX_TIERS tiers, indices contiguous from 1 with no gaps or duplicates, every
    /// name and plural non-blank, short enough to store and unlike any other tier's, and every multiplier at least 1.
    /// </summary>
    private static List<string> Validate(IReadOnlyCollection<SaveOrganisationTierDto> tiers)
    {
        List<string> errors = [];

        if (tiers.Count == 0)
        {
            errors.Add("A structure must have at least one tier.");
            return errors;
        }

        if (tiers.Count > PlayerOrganisationStructureTier.MAX_TIERS)
        {
            errors.Add($"A structure may have at most {PlayerOrganisationStructureTier.MAX_TIERS} tiers.");
        }

        // Indices must be exactly 1..n.
        List<int> indices = [.. tiers.Select(t => t.TierIndex).OrderBy(i => i)];
        for (int position = 0; position < indices.Count; position++)
        {
            if (indices[position] != position + 1)
            {
                errors.Add("Tier indices must run contiguously from 1 with no gaps or duplicates.");
                break;
            }
        }

        foreach (SaveOrganisationTierDto tier in tiers)
        {
            if (string.IsNullOrWhiteSpace(tier.Name))
            {
                errors.Add($"Tier {tier.TierIndex} has no name.");
            }

            if (string.IsNullOrWhiteSpace(tier.NamePlural))
            {
                errors.Add($"Tier {tier.TierIndex} has no plural name.");
            }

            if (tier.Name?.Length > PlayerOrganisationStructureTier.NAME_MAX_LENGTH)
            {
                errors.Add($"Tier {tier.TierIndex}'s name is longer than {PlayerOrganisationStructureTier.NAME_MAX_LENGTH} characters.");
            }

            if (tier.NamePlural?.Length > PlayerOrganisationStructureTier.NAME_MAX_LENGTH)
            {
                errors.Add($"Tier {tier.TierIndex}'s plural is longer than {PlayerOrganisationStructureTier.NAME_MAX_LENGTH} characters.");
            }

            if (tier.Multiplier < 1)
            {
                errors.Add($"Tier {tier.TierIndex} must have a multiplier of at least 1.");
            }
        }

        errors.AddRange(FindSharedLabels(tiers, tier => tier.Name, "name"));
        errors.AddRange(FindSharedLabels(tiers, tier => tier.NamePlural, "plural"));

        return errors;
    }

    /// <summary>
    /// One error for each label carried by more than one tier, ignoring case and surrounding spaces. Blanks are reported separately.
    /// </summary>
    private static IEnumerable<string> FindSharedLabels(IReadOnlyCollection<SaveOrganisationTierDto> tiers, Func<SaveOrganisationTierDto, string> getLabel, string labelKind)
    {
        return tiers
            .Where(tier => !string.IsNullOrWhiteSpace(getLabel(tier)))
            .GroupBy(tier => getLabel(tier).Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(sharing => sharing.Count() > 1)
            .Select(sharing => $"Tiers {string.Join(", ", sharing.Select(tier => tier.TierIndex).Order())} share the {labelKind} \"{sharing.Key}\".");
    }
}
