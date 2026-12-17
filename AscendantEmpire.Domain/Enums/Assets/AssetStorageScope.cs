namespace AscendantEmpire.Domain.Enums.Assets;

/// <summary>
/// Where the quantity behind an <c>Asset</c> is held, and so what a debit against it has to go looking for.
/// </summary>
/// <remarks>
/// <para>
/// A property of the catalogue row rather than of the bank holding it. Tangible stock moves into a settlement's bank the moment the first settlement is
/// founded, research and culture points stay player-level for the whole game, people are held as population segments and the services are never stored at all -
/// so the scope cannot be a phase of the game or a kind of bank, because all of them have to coexist from the first turn onwards.
/// </para>
/// <para>
/// This is what lets the drawdown service route a debit without hardcoding which Assets are not spendable from a bank, and it keeps the
/// <c>Asset</c> row a pure label: where its number comes from is resolved at read time, outside the catalogue.
/// </para>
/// </remarks>
public enum AssetStorageScope
{
    /// <summary>
    /// Held in <c>AssetBankBalance</c>, in the bank of the settlement that holds it, and spendable across whatever that settlement's network reaches - so
    /// subject to road and river connectivity.
    /// </summary>
    /// <remarks>The default, and nearly every Asset in the catalogue.</remarks>
    SettlementBank = 1,

    /// <summary>
    /// Held once per Player for the whole game, outside any bank, and unaffected by connectivity.
    /// </summary>
    /// <remarks>
    /// Experience points are the case: <c>PlayerResearchState.UnspentDirectedPoints</c> and <c>UnspentDiffusionPoints</c> already hold them, and
    /// <c>PlayerUnusedExperience</c> the typed-per-kind remainder. An Asset marked this way gets <b>no</b> balance row - a second store would be a second
    /// source of truth for one number, with the research pipeline writing the one the panel is not reading.
    /// </remarks>
    Player = 2,

    /// <summary>
    /// Has no stored balance anywhere. The read path resolves the figure from whatever already records it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The services - Army, Airforce and Navy - counted off the force rosters, which stay their only source so that a soldier has one home.
    /// </para>
    /// <para>
    /// Our Slaves, Interned and P.o.W. - our people held by another Player - read from that Player's subjugated <c>PopulationSegment</c> rows by nationality,
    /// so that a captive is stored once, by whoever holds them.
    /// </para>
    /// </remarks>
    Derived = 3,

    /// <summary>
    /// Held as <c>PopulationSegment</c> rows in an asset bank: a head count of one status, of one nationality, controlled since one Round, split healthy and sick.
    /// </summary>
    /// <remarks>
    /// Civilians, and the subjugated Slaves, Interned and P.o.W. a Player holds of other Players' people. They are held, not spent, so the drawdown service
    /// refuses them, and they get no balance row.
    /// </remarks>
    PopulationBank = 4
}
