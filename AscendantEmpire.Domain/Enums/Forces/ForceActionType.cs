namespace AscendantEmpire.Domain.Enums.Forces;

/// <summary>
/// An action the player can take against a selected Force <b>right now</b>, as offered by the context action toolbar.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately separate from <see cref="ForceOrderType"/>. That enum describes orders which <b>span multiple turns</b> — a persisted
/// <c>ForceOrder</c> row carrying progress, movement steps and a status the turn processor advances. A context action is something the player
/// does immediately. Executing one <i>may</i> raise a Force order (choosing to move would), but it need not: splitting resolves there and then
/// and consumes the turn without ever becoming a standing order.
/// </para>
/// <para>
/// The numeric values are intentionally <b>not</b> aligned with <see cref="ForceOrderType"/>'s, so that neither enum can be cast to the other.
/// Where an action does correspond to an order, that is a mapping the executing handler performs explicitly.
/// </para>
/// <para>
/// Values are spaced in hundreds and double as the toolbar's <b>static display order</b>, so the sequence the player sees cannot drift with
/// dependency-injection registration order.
/// </para>
/// </remarks>
public enum ForceActionType
{
    None = 0,

    // 1–999 is reserved for frontend-only affordances which still need a stable slot in the display order but have no backend rule behind them
    // (for example "Select Force", which reopens the multi-Force selection dialog). The backend never emits a value from this band.

    /// <summary>
    /// Divide the selected Force into two or more smaller ones. Costs it the entire turn.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Named for the Force rather than the Unit deliberately. Both leadership models split at Unit level — a commissioned Unit detaches whole
    /// formations along its structure's tier lines, an unled one peels off whole multiples of its tag's base quantum — so <c>SplitUnit</c> would
    /// not have distinguished the two cases it appeared to. The player's intent is the single thing "divide what I have selected", so this is one
    /// action and one button, and <c>SplitForceStrategy</c> branches internally on the record type and the leadership model.
    /// </para>
    /// <para>
    /// That branching must stay <b>inside</b> the one strategy. <c>ForceContextActionService</c> aggregates one strategy per action type, so a
    /// second strategy claiming <see cref="SplitForce"/> would break both the ordering and the aggregation.
    /// </para>
    /// </remarks>
    SplitForce = 1000,

    /// <summary>
    /// Change how the selected Forces travel, trading speed, hiding and spotting against each other.
    /// </summary>
    /// <remarks>Free, and can be taken any number of times in a Turn. See <see cref="Forces.MovementMode"/>.</remarks>
    MovementMode = 1050,

    /// <summary>
    /// Found a village on the tile the selected Force stands on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Offered only to a Force whose compiled template grants the <c>create-settlement</c> capability, which the settler's
    /// <c>camping-materials</c> equipment component carries. Gating on a <b>capability tag</b> rather than on a component code or a template id is
    /// deliberate: it is the first concrete case of the Capability Grants concept in <c>tags-and-modifiers.md</c>, and it means a second component
    /// granting the same ability lights the action up with no code change at all.
    /// </para>
    /// <para>
    /// Sits above <see cref="EstablishCamp"/> in the toolbar because that is the order the ticket names them, not because a village outranks a camp.
    /// </para>
    /// </remarks>
    CreateVillage = 1100,

    /// <summary>
    /// Establish a camp on the tile the selected Force stands on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The smaller sibling of <see cref="CreateVillage"/>, gated on the <c>create-early-camp</c> capability and a much lower troop requirement. The two are
    /// separate action types rather than one parameterised action because the player is choosing between two outcomes, not configuring one.
    /// </para>
    /// </remarks>
    EstablishCamp = 1200,

    /// <summary>
    /// Open the Battle the selected Force is fighting in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Offered only to a Force that is currently engaged in a Battle, which is to say one standing on a battle map tile. A Force out of battle is hidden the button rather than shown
    /// it greyed out, because there is nothing it could ever do to make the button work other than be attacked.
    /// </para>
    /// <para>
    /// The button opens the battle map, with the Force selected on it.
    /// </para>
    /// </remarks>
    Battle = 1300,

    /// <summary>
    /// Attack the enemy Forces sharing the selected Force's tile, starting a Battle.
    /// </summary>
    /// <remarks>
    /// Offered only where the Player has spotted an enemy on the tile. It is hidden rather than greyed out otherwise, as a greyed-out button would give away a Force nobody has spotted.
    /// </remarks>
    InitiateBattle = 1310,

    /// <summary>
    /// Introduce the Player to every people they have not met within reach of the selected Force.
    /// </summary>
    /// <remarks>
    /// Offered only where the Player has spotted one of their Forces, or can see their land, on the tile or beside it. Hidden rather than greyed out otherwise, for the same reason as
    /// <see cref="InitiateBattle"/>.
    /// </remarks>
    MakeContact = 1320,

    /// <summary>
    /// Take a MapResource off the tile the selected Force stands on, into the Force's cargo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Shown to players as <b>Manage Cargo</b>. Offered to a Force standing on a tile that holds at least one MapResource it could take from, or where any of
    /// the Player's Forces is carrying cargo. A takeable MapResource has a quantity of its own, is discovered by this Player, is not held back by a research
    /// requirement, and gives at least one Asset their switches leave on. A Distribution or a stratified instance holds its amount in child rows rather than a
    /// quantity, and neither is takeable yet.
    /// </para>
    /// <para>
    /// The button always opens a dialog, which plans the whole selection at once: what each Force takes off the tile, hands to another, or gives up.
    /// </para>
    /// </remarks>
    TakeResources = 1400,

    /// <summary>
    /// Cancel whatever the selected Force is engaged in, such as building a Settlement.
    /// </summary>
    /// <remarks>
    /// One action for every activity. The button is labelled for the activity, and each activity decides what cancelling it costs.
    /// </remarks>
    CancelActivity = 1500
}
