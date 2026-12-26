using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>
/// Code-defined default military organisation configuration: the officer rank ladders seeded for every
/// new player, and the fallback organisation structure returned for a tag that has no saved structure yet.
/// </summary>
/// <remarks>
/// <para>
/// These mirror the defaults in <c>docs/design/units/military-organisation.md</c>. They live in code (rather
/// than the database) by design — see the "code-defined constants" decision — so they version with the
/// application and can seed a game without any catalogue rows being present.
/// </para>
/// </remarks>
public static class MilitaryOrganisationDefaults
{
    /// <summary>A single default rank level within a domain's ladder.</summary>
    /// <param name="Level">1-based seniority level.</param>
    /// <param name="Title">The default title for this level in the given domain.</param>
    /// <param name="MaxSoldiers">Hard soldier ceiling, or null for the top rank (no ceiling of its own).</param>
    /// <param name="MaxAttachedSpecialists">The specialist attachment cap at this rank.</param>
    public record RankDefault(int Level, string Title, int? MaxSoldiers, int MaxAttachedSpecialists);

    /// <summary>A single default tier within the fallback organisation structure.</summary>
    /// <param name="TierIndex">1-based tier index (smallest first).</param>
    /// <param name="Name">The default (cosmetic) tier label.</param>
    /// <param name="NamePlural">The plural of the default label.</param>
    /// <param name="Multiplier">Tier 1: base troop count. Tiers above: fan-out of the tier below.</param>
    public record TierDefault(int TierIndex, string Name, string NamePlural, int Multiplier);

    /// <summary>
    /// The movement domains a new player's rank ladders are seeded for. NearEarthOrbit is intentionally
    /// excluded for now (no title set defined yet).
    /// </summary>
    public static readonly IReadOnlyList<DomainType> SeededDomains =
    [
        DomainType.Land,
        DomainType.Water,
        DomainType.BelowWater,
        DomainType.Air,
    ];

    // Shared, domain-independent numeric defaults, indexed by level - 1. The top rank's ceiling is null
    // because it is governed by its max number of Units, not a soldier count.
    private static readonly int?[] _maxSoldiersByLevel = [44, 220, 1_000, 3_200, 10_000, null];
    private static readonly int[] _maxSpecialistsByLevel = [1, 3, 5, 10, 12, 15];

    // Per-domain rank titles, level 1..6 (low to high). Water is used for BelowWater as a placeholder until
    // a distinct submariner title set is chosen.
    private static readonly string[] _landTitles = ["Lieutenant", "Captain", "Major", "Colonel", "Major General", "General"];
    private static readonly string[] _seaTitles = ["Ensign", "Lieutenant", "Commander", "Captain", "Commodore", "Admiral"];
    private static readonly string[] _airTitles = ["Pilot Officer", "Flight Lieutenant", "Squadron Leader", "Wing Commander", "Air Commodore", "Air Marshal"];

    /// <summary>
    /// The default rank ladder for a domain: <see cref="PlayerOfficerRank.MAX_LEVEL"/> levels, every level
    /// in use, seeded with the domain's default titles and the shared ceiling/specialist defaults.
    /// </summary>
    public static IReadOnlyList<RankDefault> RanksForDomain(DomainType domain)
    {
        string[] titles = TitlesForDomain(domain);

        List<RankDefault> ranks = [];
        for (int level = 1; level <= PlayerOfficerRank.MAX_LEVEL; level++)
        {
            int index = level - 1;
            ranks.Add(new RankDefault(
                Level: level,
                Title: titles[index],
                MaxSoldiers: _maxSoldiersByLevel[index],
                MaxAttachedSpecialists: _maxSpecialistsByLevel[index]));
        }

        return ranks;
    }

    /// <summary>
    /// The fallback organisation structure (the doc's "Infantry" shape: 10 / 50 / 100 / 500 / 2000) returned
    /// for a tag with no shape of its own that the player has not yet customised. Land-flavoured tier labels.
    /// </summary>
    public static readonly IReadOnlyList<TierDefault> DefaultStructureTiers =
    [
        new TierDefault(1, "Company", "Companies", 10),
        new TierDefault(2, "Platoon", "Platoons", 5),
        new TierDefault(3, "Battalion", "Battalions", 2),
        new TierDefault(4, "Regiment", "Regiments", 5),
        new TierDefault(5, "Division", "Divisions", 4),
    ];

    /// <summary>
    /// The organisation shapes authored per tag, which override <see cref="DefaultStructureTiers"/> for the tags named here.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>ranged</c> fields far smaller formations than infantry, and stops short of the full depth because a skirmishing group has no larger formation to
    /// field, not because the rank ladder runs out.
    /// </para>
    /// <para>
    /// Every fan-out above tier 1 is at least 2, which is the design's floor: a tier containing one of the tier below would duplicate it. See
    /// <c>docs/design/units/military-organisation.md</c>.
    /// </para>
    /// </remarks>
    private static readonly Dictionary<string, IReadOnlyList<TierDefault>> _structureTiersByTagCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ranged"] =
        [
            new TierDefault(1, "Squad", "Squads", 5),
            new TierDefault(2, "Platoon", "Platoons", 2),
            new TierDefault(3, "Company", "Companies", 3),
        ],
    };

    /// <summary>The codes of the tags that carry an authored shape of their own.</summary>
    public static IReadOnlyCollection<string> AuthoredStructureTagCodes => _structureTiersByTagCode.Keys;

    /// <summary>
    /// The default organisation structure for one tag: its own authored shape where it has one, and the common fallback otherwise.
    /// </summary>
    public static IReadOnlyList<TierDefault> StructureTiersForTag(string tagCode)
    {
        return _structureTiersByTagCode.TryGetValue(tagCode, out IReadOnlyList<TierDefault>? tiers)
            ? tiers
            : DefaultStructureTiers;
    }

    /// <summary>
    /// The maximum number of tiers a hierarchy may have, given how many unlocked officer ranks are in use in its
    /// domain, floored at 1 and never above <see cref="PlayerOrganisationStructureTier.MAX_TIERS"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Tier N is commanded by a Rank-N officer, and the extra top rank belongs to the <c>Command</c> layer. Holding one rank back part-way up the ladder
    /// therefore made an earned level buy nothing, so each level adds exactly one tier.
    /// </para>
    /// <para>
    /// The floor is a separate guarantee that a domain can always field a bottom tier, since a cap of zero would refuse every structure a player could author.
    /// The ladder reads fall back to the bottom level rather than to nothing, so a zero no longer arrives from them; the clamp stands as a guard against a
    /// caller that computes the count some other way.
    /// </para>
    /// </remarks>
    public static int MaxTiersForRankCount(int unlockedInUseRankCount)
    {
        return Math.Clamp(unlockedInUseRankCount, 1, PlayerOrganisationStructureTier.MAX_TIERS);
    }

    private static string[] TitlesForDomain(DomainType domain) => domain switch
    {
        DomainType.Land => _landTitles,
        DomainType.Air => _airTitles,
        // Water and BelowWater both use the naval title set for now (BelowWater is a placeholder).
        DomainType.Water => _seaTitles,
        DomainType.BelowWater => _seaTitles,
        _ => _landTitles,
    };
}
