using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions;

/// <summary>
/// An immutable snapshot of everything the context-action strategies need to judge a selected Force.
/// </summary>
/// <remarks>
/// <para>
/// Built <b>once</b> per request and handed to every strategy, so the strategies themselves are pure synchronous functions and the toolbar costs
/// a fixed number of queries no matter how many action types exist. This differs deliberately from the end-turn
/// <c>IPossibleActionCheck</c> pipeline, where each check opens its own context — acceptable once per turn, but not on every Force click.
/// </para>
/// </remarks>
internal sealed record ForceActionContext
{
    /// <summary>The Force the player has selected, and whose toolbar is being built.</summary>
    public required ForceActionForce SelectedForce { get; init; }

    /// <summary>
    /// The other Forces sharing the selected Force's campaign map tile, excluding the selection itself.
    /// </summary>
    /// <remarks>Empty when the Force stands alone. Carried for the actions which combine or transfer between Forces.</remarks>
    public required IReadOnlyCollection<ForceActionForce> OtherForcesOnTile { get; init; }

    /// <summary>
    /// The part of <see cref="OtherForcesOnTile"/> that is selected alongside this Force.
    /// </summary>
    /// <remarks>
    /// For an action whose offer depends on the rest of the selection, such as Manage Cargo handing goods between the selected Forces. Not required, unlike its
    /// siblings, so a context built for a selection of one need not name it.
    /// </remarks>
    public IReadOnlyCollection<ForceActionForce> OtherSelectedForcesOnTile { get; init; } = [];

    /// <summary>
    /// The MapResources on the selected Force's tile that this Player could take from, in slot order.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On the context rather than on <see cref="ForceActionForce"/>, unlike the tile's terrain. A Force is projected straight out of EF, and a collection of
    /// records per row is not a shape that projection can take; the context is composed in memory, where joining a second read by tile costs nothing. It
    /// also keeps the builder's own query to scalars, which is what holds its tests on the in-memory tier - see <c>docs/testing.md</c>.
    /// </para>
    /// <para>
    /// Everything that decides takeability is already applied - a quantity of its own, discovered, past any research requirement, and at least one yield the
    /// Player's switches leave on - so a strategy reading this asks only how many there are, never whether they count.
    /// </para>
    /// <para>Empty on a tile holding nothing takeable, which is most of them.</para>
    /// </remarks>
    public required IReadOnlyCollection<TakeableMapResource> TakeableMapResourcesOnTile { get; init; }

    /// <summary>
    /// The piles of dropped Assets lying on the Force's tile.
    /// </summary>
    /// <remarks>
    /// The truth, not the Player's memory: a Force standing on the tile sees it. On the context for the same reasons as
    /// <see cref="TakeableMapResourcesOnTile"/>, and empty on most tiles.
    /// </remarks>
    public required IReadOnlyCollection<TileAssetPile> TileAssetsOnTile { get; init; }

    /// <summary>
    /// Whether an enemy Force the Player has spotted shares the tile.
    /// </summary>
    /// <remarks>
    /// An unspotted enemy is never reported, so nothing built from this context can give one away.
    /// </remarks>
    public bool HasSpottedEnemyOnTile { get; init; }

    /// <summary>
    /// Whether a Battle is being fought on the tile, whoever is fighting it.
    /// </summary>
    public bool IsBattleUnderWayOnTile { get; init; }

    /// <summary>
    /// Whether a people the Player has not met is in reach, on the tile or beside it.
    /// </summary>
    /// <remarks>
    /// Only what the Player can see counts, so this is false, not a hint, when the only people near are hidden.
    /// </remarks>
    public bool CanMakeContact { get; init; }

    /// <summary>
    /// The officers of the selected Force's Command. Empty for one of only unled Units.
    /// </summary>
    public IReadOnlyCollection<ForceActionOfficer> CommandOfficers { get; init; } = [];
}

/// <param name="MaxSoldiers">The most troops the officer may lead. Null means there is no limit.</param>
internal sealed record ForceActionOfficer(bool IsCommander, int? MaxSoldiers);

/// <summary>
/// One Force as the context-action strategies see it: its current strength and movement, plus the parts of its compiled template that bear on
/// what it may do.
/// </summary>
internal sealed record ForceActionForce
{
    public required int UnitInstanceId { get; init; }

    public required int PlayerId { get; init; }

    public required int CampaignMapTileId { get; init; }

    public required int CommandId { get; init; }

    /// <summary>The Unit's full size, which sets a commissioned Unit's formations whatever it has lost since.</summary>
    public int InitialStrength { get; init; }

    /// <summary>The Force's own name, or the compiled template's display name when it has not been named.</summary>
    public required string DisplayName { get; init; }

    public required int HealthyCount { get; init; }

    public required int InjuredCount { get; init; }

    /// <summary>Movement points left this turn, raw fixed-point on the Scale 1,000 convention.</summary>
    public required long CampaignMovementRemaining { get; init; }

    /// <summary>
    /// The Force's full per-turn movement allowance, copied from its compiled template. Raw fixed-point on the same Scale 1,000 convention as
    /// <see cref="CampaignMovementRemaining"/>, so the two compare directly.
    /// </summary>
    public required long CampaignMovementPoints { get; init; }

    /// <summary>
    /// The weight the Force can carry in all, its Player's technologies already applied. Raw fixed-point.
    /// </summary>
    /// <remarks>
    /// Filled by the builder from <c>IForceCarryingCapacityReader</c> rather than projected, since the budget is the design's per-individual figure put
    /// through the modifier formula and that is not arithmetic a query can do. Zero for a Force the reader could not price.
    /// </remarks>
    public long CarryingCapacityRaw { get; init; }

    /// <summary>
    /// The weight one individual of the Force carries, its Player's technologies already applied. Raw fixed-point.
    /// </summary>
    /// <remarks>
    /// What a casualty costs the budget, which is why it is carried beside the total rather than left to be divided out of it: a Force of nothing but wounded
    /// has a budget of zero and still has a per-individual figure.
    /// </remarks>
    public long CarryingCapacityPerIndividualRaw { get; init; }

    /// <summary>
    /// The weight the Force is already carrying, raw fixed-point.
    /// </summary>
    /// <remarks>
    /// On the Force rather than in a take-specific read, so a later strategy that cares what a Force is hauling finds it where every other Force fact
    /// already is.
    /// </remarks>
    public long CarriedWeightRaw { get; init; }

    /// <summary>
    /// The military organisation tag resolved onto the Force's compiled template, or null when its template carries none.
    /// </summary>
    public required ForceActionOrganisation? Organisation { get; init; }

    /// <summary>
    /// The capability tag codes the Force's compiled template grants, unioned across its components.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is how an action tied to a piece of equipment finds out whether the Force is carrying it — <c>create-early-camp</c> from the settler's camping
    /// materials, for example. Matching a capability rather than a component code or a template id means a second component granting the same
    /// ability, or a rename of the one that does today, costs no code change.
    /// </para>
    /// <para>
    /// Empty rather than null when the template grants nothing, so a strategy never has to null-check before asking.
    /// </para>
    /// </remarks>
    public required IReadOnlyCollection<string> CapabilityTagCodes { get; init; }

    /// <summary>Whether the biome of the tile the Force stands on is water.</summary>
    public required bool TileIsWater { get; init; }

    /// <summary>Whether the ground the Force stands on can be crossed at all, from <see cref="CampaignGeography.IsTraversable"/>.</summary>
    public required bool TileGeographyIsTraversable { get; init; }

    /// <summary>The geography's display name, used to explain a refusal in terms the player recognises.</summary>
    public required string TileGeographyName { get; init; }

    /// <summary>The Player who owns the tile the Force stands on, or null when nobody does.</summary>
    /// <remarks>Ownership only: a tile another Player merely claims is still open to settle.</remarks>
    public int? TileOwnedByPlayerId { get; init; }

    /// <summary>The faction name of the tile's owner, to name them in a refusal. Null when nobody owns it, and "An Unknown People" when the Player has not met them.</summary>
    public string? TileOwnerFactionName { get; init; }

    /// <summary>Whether the Force is fighting in a Battle, which is to say standing on a battle map tile.</summary>
    /// <remarks>
    /// Read off the Force's battle map tile rather than by looking for an open Battle on its campaign tile, because the tile is what every other part of the game treats as "in battle" - it is
    /// what refuses the Force a campaign step - and the two must never disagree about the same Force.
    /// </remarks>
    public required bool IsInBattle { get; init; }

    /// <summary>
    /// The name of the Structure kind this Force is building, or null when it is building nothing.
    /// </summary>
    public string? BuildingStructureName { get; init; }

    /// <summary>
    /// The catalogue code of the Structure kind this Force is building, or null when it is building nothing.
    /// </summary>
    public string? BuildingStructureCode { get; init; }

    public bool IsBuilding => BuildingStructureName is not null;

    /// <summary>The Force's current size — every soldier still standing, hurt or not.</summary>
    public int TotalStrength => HealthyCount + InjuredCount;

    /// <summary>The weight the Force could still take on, raw fixed-point.</summary>
    public long FreeCarryingCapacityRaw => ForceCarryingCapacityCalculator
        .CalculateFreeCapacity(ScaledAmount.FromRaw(CarryingCapacityRaw), ScaledAmount.FromRaw(CarriedWeightRaw))
        .RawValue;

    /// <summary>Whether the Force's compiled template grants the named capability.</summary>
    /// <remarks>
    /// Ordinal, because these are authored codes rather than display text and culture must play no part. Case-insensitive, to agree with the collation they are stored under.
    /// </remarks>
    public bool HasCapability(string tagCode)
    {
        return CapabilityTagCodes.Contains(tagCode, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether the Force is holding at least a full Turn's movement allowance.</summary>
    /// <remarks>
    /// <para>
    /// Actions which cost a whole Turn require this rather than merely "some movement left".
    /// </para>
    /// <para>
    /// <b>This is no longer proof that the Force has not moved this Turn.</b> It used to be: before F-14 the remaining value could never exceed the
    /// allowance, so the comparison was an equality in all but name. Now that unspent movement is carried into the next Turn and added on top of the
    /// allowance, a Force can open its Turn above it — and having moved, still sit at or above it. Tightening this needs the total the Force was
    /// actually granted this Turn, which is not stored, so it is knowingly left loose. See the F-14 follow-up.
    /// </para>
    /// </remarks>
    public bool HasFullMovement => CampaignMovementRemaining >= CampaignMovementPoints;
}

/// <summary>
/// The authored sizing and leadership rules of a Force's military organisation tag.
/// </summary>
/// <remarks>Flattened off the tag so the strategies never touch an EF entity, keeping them pure and trivially testable.</remarks>
internal sealed record ForceActionOrganisation
{
    public required int TagId { get; init; }

    /// <summary>The tag's stable code, e.g. <c>settler</c>.</summary>
    public required string Code { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>How formations under this tag are led. Null is treated as commissioned.</summary>
    public required LeadershipModel? LeadershipModel { get; init; }

    /// <summary>The indivisible group size for an unled tag; null otherwise.</summary>
    public required int? UnledBaseSize { get; init; }

    /// <summary>The largest a single unled Force may be; null otherwise.</summary>
    public required int? UnledMaxSize { get; init; }

    /// <summary>The troops in one formation of each tier the Player may field, smallest first. Filled only for the commissioned Units of a selected Command.</summary>
    public IReadOnlyCollection<int> TierSizes { get; init; } = [];

    /// <summary>Whether this tag's formations are unled, and so sized in whole multiples of <see cref="UnledBaseSize"/>.</summary>
    public bool IsUnled => LeadershipModel == Domain.Enums.UnitDesigns.LeadershipModel.Unled;
}
