# Force Context Action Toolbar

When a Force is selected on the campaign map, the toolbar shows the actions appropriate to that Force
**in its current context**. The backend decides what is possible and why; the frontend decides how it
looks and what interaction follows.

This is the design for the toolbar as a whole. It offers **Split Force**, **Movement Mode**, **Create Village**, **Establish Camp**, **Battle**, **Initiate Battle**, **Make Contact**, **Manage Cargo** and **Cancel Activity**, and is built to take more.

The battle map has a toolbar of its own, with its own `BattleActionType`. Its actions arrive with the battle map, on each group of `GroupSteps`, and `BattleSplitRules` decides when a split is offered. Only the `ContextActionToolbar` strip and the split dialog are shared with this one. See [Dividing a Command or a unit](../battle-map/combat.md#dividing-a-command-or-a-unit).

## Status

| Part | State |
|---|---|
| Backend pipeline — `ForceActionType`, context, strategy interface, aggregator, DI | Built |
| `GET /force-orders/actions` — contracts and endpoint | Built |
| Frontend — api module, query hook, action registry, disabled rendering, `useForceSelection` wiring | Built |
| Multi-Force selection — a toolbar that judges the whole selection | Built — see [Aggregating over a selection](#aggregating-over-a-selection) |
| Split Force — availability | Built — see [The Split Force strategy](#the-split-force-strategy) |
| Movement Mode — availability, options endpoint and picker | Built — **F-84**, see [The Movement Mode strategy](#the-movement-mode-strategy-f-84) |
| Create Village and Establish Camp — availability, gated on capability tags | Built — see [The settlement strategies](#the-settlement-strategies--create-village-and-establish-camp-ud-56) |
| Battle — availability, and opening the battle map | Built — see [The Battle strategy](#the-battle-strategy-comm-1) |
| Initiate Battle — availability and the attack endpoint | Built — **CM-82**, see [The Initiate Battle strategy](#the-initiate-battle-strategy-cm-82) |
| Make Contact — availability, the contact endpoint and the introduction card | Built — **D-1**, see [The Make Contact strategy](#the-make-contact-strategy-d-1) |
| Manage Cargo — availability, options endpoint, write handler and dialog | Built — **F-34**, **F-42**, **F-40** and **RS-60**, see [The Manage Cargo strategy](#the-manage-cargo-strategy-f-34) |
| Cancel Activity — availability, confirmation and the cancel endpoint | Built — **CD-18**, see [The Cancel Activity strategy](#the-cancel-activity-strategy-cd-18) |
| Executing a split — split handler and dialog, the same for every Force | Built — see [Executing a split](#executing-a-split) |
| Executing a settlement founding — the settle endpoint, the name dialog and construction | Built — **CD-1**, see [settlements.md](../settlements.md#founding-one) |

Every action the toolbar offers now executes. See [Open questions](#open-questions) for what is
deliberately left unsettled.

## Terminology

Per [Terminology.md](../../Terminology.md), a **Force** is whatever occupies a tile and moves as one, which is always a `Command`. A Unit by itself is a Command of one. That is what the player selects and what this toolbar acts on, so everything here is named `Force*`.

The pipeline works on flat projections, one for each Unit. A selected Command is sent as all of its Units, and each is judged by itself. A strategy that needs to know a Unit serves beside others reads `CommandId` on the projections, as Split Force does.

## Context: the surrounding code

**Frontend.** [`ContextActionToolbar.tsx`](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/ContextActionToolbar.tsx)
is a presenter over `{key, label, icon, onClick}`, and the decisions live in
[`useForceSelection.tsx`](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/hooks/useForceSelection.tsx).
Every action on the toolbar comes from the backend; there are no client-side actions. Choosing between
stacked Forces is the [force selection bar](force-selection-toolbar.md)'s job, not an action's.

**Backend.** `CompiledUnitTemplate.OrganisationTagId` resolves the military organisation tag at compile
time precisely so that "spawn and sizing rules read this single column rather than re-deriving from
components" — which is what the split rule reads.

## The pattern

This is the Strategy pattern, and the codebase already has one instance of it:
`IPossibleActionCheck` + `EndCampaignTurnPossibleActionService` under
[`Features/Turns/Services/EndCampaignTurnPossibleActions/`](../../../AscendantEmpire.Application/Features/Turns/Services/EndCampaignTurnPossibleActions/) —
a DI-injected `IEnumerable<T>`, ordered, aggregated, with a `try`/`catch` per check so one broken
subsystem cannot take down the pipeline. This toolbar mirrors that structure so there is one
recognisable idiom for "ask every subsystem what is possible", with two deliberate departures.

### Departure 1 — strategies do not touch the database

Every end-turn check opens its own `DbContext`. That is fine when the pipeline runs once per turn; it
is wrong here, where it runs on every Force click. Instead a `ForceActionContext` is built **once**
per request and handed to every strategy, so the strategies are pure synchronous functions.

The number of queries is fixed, regardless of how many action types exist. It also puts the entire rule layer in testing tier 1 (no database) under [testing.md](../../testing.md), leaving only the context builder exposed to EF.

### Departure 2 — one strategy serves both the read and the write

This is the separation of responsibilities the ticket asks for. If `GET /actions` decides "you can
split" in one code path and the split handler re-validates in another, the two drift the moment a rule
changes. So a strategy exposes a single `Evaluate(context)`:

- the **list** endpoint calls it to render availability;
- the **execute** handler calls it again, against a freshly built context, before doing anything.

The frontend never decides legality. It renders a decision and echoes back an intent.

```
GET  /force-orders/actions?id=1&id=2 ─┐                                  ┌─► IForceActionStrategy.Evaluate()
                                       ├─► ForceActionContextBuilder ────┤     (pure, per Force)
POST /force-orders/split-formations ───┘   (fixed cost, one ctx / Force) └─► ForceActionAggregator.Aggregate()
                                                                               (folds them into one verdict)
```

## Backend design

Lives in `Features/ForceOrders/ContextActions/`, mirroring the end-turn folder's layout.

### `ForceActionType` — a new enum, deliberately not `ForceOrderType`

`ForceOrderType` describes **orders that span multiple turns** — a persisted `ForceOrder` row with
progress, movement steps and a status the turn processor advances. A context action is something the
player does **now**. Executing one *may* raise a `ForceOrder` (choosing "Move" would), but it need not:
splitting resolves immediately and consumes the turn without ever becoming a standing order.

Conflating the two would force every immediate action to invent a spurious order type, and would tie
the toolbar's vocabulary to the turn processor's. So `ForceActionType` is its own enum in
`Domain/Enums/Forces/`, alongside `ForceOrderType`. Where a correspondence exists it is a mapping the
executing handler performs, not an identity — and the numeric values are deliberately *not* aligned
between the two enums, so no one is tempted to cast one to the other.

Values are spaced in hundreds, as `ForceOrderType`'s are, and **double as the static display order**
the ticket requires — so ordering cannot drift with DI registration order. A low band is reserved for
frontend-only affordances — actions with no backend rule behind them that still need a stable slot in
the same sequence. The backend never emits a value from it. The band is currently empty.

```
None        = 0
// 1–999 reserved for frontend-only affordances; the backend never emits these.
SplitForce = 1000
```

### `IForceActionStrategy`

```
ForceActionType ActionType { get; }
ForceActionAvailability? Evaluate(ForceActionContext context);
```

### `ForceActionContext`

An immutable snapshot carrying everything any strategy needs:

- the selected Force — size (healthy + injured), movement points remaining, tile, owner;
- its `CompiledUnitTemplate` with the resolved `OrganisationTag` (leadership model, unled sizes) and
  its `CampaignMovementPoints`;
- the **other Forces on the same tile**, each with its compiled template and movement points — the
  second factor the ticket names, and what Combine/Merge will need;
- the **capability tag codes** the compiled template grants, unioned across its components, so an action
  tied to a piece of equipment can ask whether the Force is carrying it (added in UD-56);
- the **tile's terrain** — its biome's water flag and its geography type — so an action can judge where
  the Force is standing without a second query (added in UD-56);
- the **takeable MapResources on the tile** — what this Player could load up from, each with the Assets it
  yields them and at what rate (added in F-34). On the context rather than on the Force, because the Force
  record is built inside an EF projection and this is composed in memory;
- whether a **spotted enemy** shares the tile, and whether a battle is under way there. These are flags rather than the enemy Forces themselves, and an unspotted enemy is never reported, so no action can give one away;
- whether **somebody not met is in reach** (`CanMakeContact`), again a flag rather than who they are. The tile owner's name reads "An Unknown People" until they have been met.

Turn state is deliberately absent; see [open question 1](#1-should-the-toolbar-respect-whose-turn-it-is).

### Three states, not two

The nullable return matters. There are three outcomes, not two:

| Result | Meaning | Example |
|---|---|---|
| `null` | Structurally irrelevant — omit from the list entirely | A commissioned Force can never split as unled |
| `IsEnabled: false` + reasons | Applicable, but blocked right now | "Unit has already moved this turn." |
| `IsEnabled: true` | Available | — |

Without the `null` case, every Force's toolbar becomes a wall of greyed-out buttons explaining actions
it will never have. The distinction is roughly "could this ever be true for this Force?" — structural
facts hide the action, mutable state disables it.

## Aggregating over a selection

The player may have several Forces selected at once — see
[the selection bar's multi-select](force-selection-toolbar.md#multi-select). An action offered over a
selection is **one order covering all of them**, so each action is judged against every selected Force
and the verdicts folded together.

`IForceActionStrategy` is **per-Force**, deliberately. `Evaluate` judges one `ForceActionContext` and
knows nothing about selections; everything multi-Force lives in `ForceActionAggregator` instead, so a new
action type only has to answer for one Force.

| Every selected Force's verdict | Toolbar shows |
|---|---|
| all `null` | nothing — the action is omitted |
| all available | enabled |
| anything else | disabled, with the collected reasons |

The three outcomes are not symmetrical, and each asymmetry is load-bearing:

* **Hidden only when no Force could ever take it.** Hiding as soon as *one* Force could not would make
  buttons vanish as the player adds Forces to the selection, with nothing said about why.
* **Enabled only when every Force can take it.** Pressing the button is one order over the selection; a
  partial order is not what the player asked for.
* **Everything else disabled with reasons**, because that is the only state that can explain itself.

A Force the action is structurally irrelevant to still contributes a reason —
`'Split Force' does not apply to Warband.`, matching what `EvaluateActionAsync` already says for the
single-Force case. Passing it over silently would leave the player looking at a disabled button whose
listed reasons all name *other* Forces.

Reasons are deduplicated. Most name their own Force ("Settler B is too small to split.") and so
distinguish themselves, but a configuration error such as an Unled organisation with no authored base
size is a fact about the **tag**, and every Force sharing that tag reports it word for word.

The aggregator is pure and static, and both the list endpoint and the execute-time re-check go through
it — the same reasoning as [Departure 2](#departure-2--one-strategy-serves-both-the-read-and-the-write).
If the two folded differently, an action could render enabled and then be refused on execution.

### The context builder is all-or-nothing

`BuildAsync` takes the whole selection and returns `null` if **any** Force in it is missing, wiped out
or another player's — which the service reports as a 404. Quietly dropping the bad id would render a
toolbar that judged fewer Forces than the player has selected, which is worse than an error.

It costs a **fixed number of queries** whatever the size of the selection. The selected Forces, the Player's other Forces on their tiles, what lies on those tiles, the spotted enemies and any battle there are each read once for every tile together, then grouped in memory. The builder does *not* require the selection to share a tile, even though the bar can only produce same-tile selections today — grouping by tile costs nothing and leaves cross-tile selection free to arrive later.

### `ForceActionAvailability`

`IsEnabled` plus `DisabledReasons` — a **collection** of strings, so a Force failing both the size and
the movement rule is told both at once rather than fixing one to discover the other. A strategy
evaluates all of its rules and returns every failure.

## The Split Force strategy

| Rule | Read from | Outcome when it fails |
|---|---|---|
| A lone commissioned Unit is several whole formations of the smallest tier | `InitialStrength` + the player's structure for the tag | **Hidden** (`null`) — structural, cannot change this turn |
| A lone unled Unit has `Healthy + Injured >= 2 × UnledBaseSize` | tag + troop counts | Disabled: *"…is too small to split."* |
| Unled Units can leave, or a junior officer can lead the smallest part that can be cut off | the Command's officers and every Unit's formations | Disabled: *"This force has no junior officer who can lead a second one."* |
| Not in battle | Force | Disabled: *"…is in battle."* |
| No campaign movement points spent this turn | Force vs. compiled template | Disabled: *"…has already moved this turn. Splitting requires a full turn."* |

A Unit serving in a Command beside others skips the first two rules, because the Command can be divided between its Units.

The officer rule only needs the smallest part, because the commander can lead whatever stays behind. The exception is a Command from the developer's spawn tool with more troops than any rank may lead, where Split can be offered although no division can be confirmed.

Note the last rule is *full* movement, not *any* movement — splitting costs the whole turn, so
`CampaignMovementRemaining` must still be **at least** the template's `CampaignMovementPoints`. Because
unspent movement carries, that does not prove the Force has not moved — see
[unit-movement.md](unit-movement.md#movement-in-context-actions).

A tag that is `Unled` but has no authored base/max sizes is a configuration error, matching how
[`UnledSpawnRules`](../../../AscendantEmpire.Application/Features/Units/Classes/UnledSpawnRules.cs)
already treats it, rather than silently skipping the guardrail.

The floor is `UnledSplitRules.MINIMUM_DIVISIONS × UnledBaseSize`, read from the same constant the write
path validates against, so the button and the handler cannot disagree about what is too small to divide.

### Executing a split

`SplitFormationsDialog` shows the Force as the same tree of formations the Forces page draws, and every tree in it is one Force the split would produce. `SplitSelectedForceDialog` opens it for every Force, once each Unit's design and organisation have loaded. The rules for what can be cut are in [military-organisation.md](military-organisation.md#splitting-and-merging).

- **Cut** — clicking the line above a Unit, formation or base group moves it into a new tree to the right.
- **Drag** — any of them can be dropped on any other tree. A tree whose last piece leaves is removed.
- **Join** — the plus between two trees puts them together, in the place of the left one.
- **Reset** — puts everything back as it was when the dialog opened.

A formation rejoins the Unit it was cut from when both are in the same tree. Two formations of a commissioned Unit without that Unit stay apart, as Units of their own. Each piece's card shows its health bar and the troops it would have, which the server works out again for itself. The figures on the formations inside a piece are approximate when it has losses, because rounding can move a soldier or so once one is cut out.

On the campaign map, each tree with commissioned Units shows the officers who would go with it, each in a box above the troops they lead, [as when recruiting](../settlements.md#recruiting). Officers can be folded but not cut or dragged. An officer's part of a Unit can be cut out like any formation, unless it is not whole formations. A tree that no officer can lead says so, and the split cannot be confirmed until every tree has one. `GET /force-orders/actions/split-force/officers?commandId=1` returns the officers of one of the player's own Commands, and 404 for anybody else's. The dialog shares them out by the [same rules as the server](military-organisation.md#who-leads-each-force). In a Battle no officers are shown, and the Units of a tree stand side by side.

An unled Unit is a tree of its base groups, so a settler party of 100 is four groups of 25. Troops that don't fill a group ride on the last one, and groups in the same tree always join into one Unit, so no Force is ever smaller than a base group and only one carries the leftover.

[`UnledSplitRules`](../../../AscendantEmpire.Application/Features/Units/Classes/UnledSplitRules.cs) owns
the invariant from [military-organisation.md](military-organisation.md): at least two groups, every group
at least one quantum, the sizes accounting for every soldier in the Force, and at most one group carrying
the remainder. `UnledMaxSize` is not among the checks — a split only ever shrinks a Force, so it cannot
breach a ceiling the Force already sat under. `Max` is merging's constraint.

The same class owns where the wounded land, by largest-remainder apportionment across the groups with ties
going to the earlier one. The dialog previews that apportionment with the same algorithm but never sends
it: letting a player choose where the casualties go would let them concentrate every one into a group they
then disband.

**One Force, not a selection.** One dialog divides one Force, so a selection of several is turned away with a toast rather than pooled. A Command counts as one Force. After a split the selection is cleared, because it describes the Force as it was.

The dialog posts to `POST /force-orders/split-formations`: every Unit of the Force, and each resulting Force as a list of pieces. A piece is a Unit id, a size, and whether it is the part the existing Unit becomes. `SplitFormationsHandler` checks that:

- the Units are the player's own, it is the player's Turn, and this strategy allows the split, with a refusal in the words the disabled button would have shown;
- they are every living Unit of one Force, and the pieces name exactly those Units;
- each Unit's pieces add up to its size, follow its organisation, and each come away with some troops;
- every resulting Force with commissioned Units has an officer who can lead it, with a refusal naming each one that has not;
- no Unit has changed since it was read, so two requests sent together cannot divide the same troops twice.

Each Unit survives as the piece that keeps the original. The other pieces are created through `IForceLifecycleWriter`, which records each in `MovementHistory` as a `Created` event, or a player watching the ground would never learn of them.

The first resulting Force keeps the original Command and every other gets a new one, even a Unit by itself, so a split never leaves a Command empty. A Command whose last Unit is destroyed or absorbed is deleted, along with its orders. Everyone who could see the original Force can see each resulting one, and every Unit's movement is spent. One completed `ForceOrder` is written against the original Command, as every order is given to a Command and never to a Unit, with the first resulting Force's Units as `Primary` participants and the others as `Result`.

## The Movement Mode strategy (F-84)

Lets the Player change how the selected Forces travel. `MovementMode = 1050`, so it sits after Split Force. What each mode does is in [unit-movement.md](unit-movement.md#movement-mode).

| Rule | Read from | Outcome when it fails |
|---|---|---|
| The Force is not in battle | `ForceActionForce.IsInBattle` | Disabled: *"…is in battle."* |
| The Force is not building | `ForceContextActionService`, as for every order | Disabled: *"This force is building a …"* |

It is never hidden, because every Force has a mode. Movement is not a rule, since changing mode is free.

The button toggles a popover above the toolbar listing the four modes, each with its step cost and what it does to being seen and to spotting others. Choosing one applies it to every selected Force and closes the popover. A refusal keeps it open and shows the server's reason. It also closes on Escape or a press outside it.

- **Current mode:** marked when every selected Force is in it. If they are in different modes, none is marked.
- **Stealth refused:** disabled, with the reason, when any selected Force is conspicuous.
- **Stealth delayed:** when a selected Force has already acted this Turn in a more visible mode, Stealth says it will not hide it until its next Turn, although its steps cost the extra point straight away. It can still be chosen.

`GET /force-orders/actions/movement-mode/options?id=1&id=2` answers the last two, as `stealthRefusal` and `isStealthDelayed`. The refusal comes from `StealthRefusalQuery`, as the order's does, so both use the same words. The delay comes from `MovementModeRules.HasActedOutsideStealth`, which counts the current mode as well as those already left. Another Player's Force is a 404, so nothing about how it travels is given away.

The current mode comes from the campaign map read, which masks it for a Force the Player does not own. Each Force's mode is also [an icon on the force selection bar](force-selection-toolbar.md#the-movement-mode-icon), which is where a builder shows as Unafraid. A change is written into the cached map, so both update without reading the map again.

`MovementModePicker` knows nothing of the campaign map, so that the battle map's picker (F-109) can reuse it. `SelectedForceMovementModePicker` connects it to the selection.

## The settlement strategies — Create Village and Establish Camp (UD-56)

Two actions, one for each settlement tier the player can reach at the start of the game. They are separate
`ForceActionType` members rather than one parameterised action, because the player is choosing between two
outcomes rather than configuring one.

| | Create Village | Establish Camp |
|---|---|---|
| Enum value / display order | `CreateVillage = 1100` | `EstablishCamp = 1200` |
| Capability that unlocks it | `create-settlement` | `create-early-camp` |
| Minimum troops | 60 — the starting 100 can drop off a camp and lose a few people, but cannot split into two villages | 25 — one settler base group |

### Rules

| Rule | Read from | Outcome when it fails |
|---|---|---|
| Compiled template grants the capability | `Compiled.Capabilities` | **Hidden** (`null`) — a fielded Force cannot pick up camping gear |
| Tile's biome is not water | tile's `Biome.IsWater` | Disabled: *"…is on water, and a village must be founded on land."* |
| Tile's geography is not `Mountainous` | tile's `CampaignMapGeographyTypeId` | Disabled: *"…is in mountainous terrain, which cannot be settled."* |
| `CampaignMovementRemaining > 0` | Force | Disabled: *"…has no campaign movement left this turn."* |
| `Healthy + Injured >= minimum` | soldier counts | Disabled: *"…has 24 troops, and a camp needs at least 25."* |

The last three are shared, and live in `SettlementFoundingRules` rather than being written twice.

Three points worth keeping straight:

- **Water is the biome's flag only**, deliberately narrower than the movement layer's `MovementTargetTile.IsWater`,
  which also counts a geography carrying `CampaignGeography.IsWater` — Deep Water and Shallow Water today. Entering
  a tile and settling it are different questions, and sharing one definition would mean a later change to the
  movement rules quietly moved this one.
- **The mountain rule cannot currently fire.** `Mountainous` is seeded with `CampaignGeography.IsTraversable`
  clear, so no Force can stand on one to be refused. It is written anyway,
  because the rule is about settling rather than walking and should already be right the day mountains become
  passable.
- **Movement is *any* remaining, not a full turn** — unlike Split Force. The value can legitimately be negative
  (a Force pays a tile's whole cost on entry and may go into debt), so a Force in movement debt is correctly
  refused.

### Gated on capabilities, not on a component

Both read `CompiledUnitTemplateCapability.TagCode`, not a component code and not a template id. The two tags are
`TagType.Ability` rows authored onto the `camping-materials` equipment component — the first concrete use of the
Capability Grants concept in [tags-and-modifiers.md](../unit-design/tags-and-modifiers.md). A second component
granting the same ability lights the action up with no code change, and the settler's organisation tag stays what
it is: a statement about how the formation is led, not about what it is carrying.

The consequence to remember: **these tags are catalogue data, not seed data.** They are authored through the
Entity Setup Tool and are absent from `Features/DatabaseSeeding/SeedData/`. On a fresh database nobody has
authored them on, no template compiles with them and both actions simply never appear. That is correct, not a
fault — but it is the first place to look if the buttons are missing.

### Executing them

UD-56 delivered **availability only**, because there was no Settlement entity to create. **CD-1 built the
rest.** Both buttons now open one dialog — a settlement needs a name, so neither can simply post — and the
dialog calls `POST /force-orders/settle` with the force, the tier and the name. See
[settlements.md](../settlements.md#founding-one) for what founding does.

Two things about it are worth knowing from here:

- **The handler re-runs this very strategy** through `IForceContextActionService.EvaluateActionAsync`
  before it founds anything, and refuses with the reasons it collects. So a refusal's wording is the
  wording the disabled button would have shown, and the rules live in exactly one place.
- **It founds through `IStructureLifecycleWriter`** rather than adding the row itself. That writer records
  the founding in `structure.StructureHistory` as it makes it, which is what lets another player watching
  the ground be told a village went up there — see
  [intelligence-and-sightings.md](../intelligence-and-sightings.md). A founding written any other way
  would be invisible to every other player, silently.

**One force, not a selection.** A settlement takes one name and one population, so the dialog is offered
only for a single-force selection; a larger one is turned away with a toast rather than pooled or founded
from an arbitrary member. This is the one place the toolbar's "an action over a selection is a single
order covering all of them" rule does not hold, and the frontend is what enforces it — the endpoint takes
one force id, so there is nothing for the backend to aggregate.

## The Battle strategy (COMM-1)

Offers a **Battle** button to a Force that is fighting in a battle. `Battle = 1300`, so it sits after the
settlement actions.

| Rule | Read from | Outcome when it fails |
|---|---|---|
| The Force is in battle | `ForceActionForce.IsInBattle`, projected as `BattleId != null` | **Hidden** (`null`) |

There is no disabled state: a Force in battle always has a battle to open. "In battle" is read off the Force's `BattleId` rather than by looking for an open `Battle` on its campaign tile, because `BattleId` is also what refuses the Force a campaign step, and the two must never disagree. With several Forces selected, the aggregator's usual rules apply: the button is enabled only when every selected Force is in battle.

Clicking it opens the [battle map](../../campaign-and-battle-maps.md#vision) in place of the campaign map, with the first selected Force selected on it. A battle map the Player has already fought on can also be opened from its tile, with **View Battle Map** on the tile toolbar, which selects nothing.

A Force is in battle from the moment one starts, before it is deployed on the battle map — see [unit-movement.md](unit-movement.md#battles-on-entry) and [Spotting and battle](../campaign-map/vision.md#spotting-and-battle). A Force in battle stays on the campaign map (`GetPlayerCampaignMapHandler` includes Forces in battle), which is what lets it be clicked at all.

## The Initiate Battle strategy (CM-82)

Offers an **Initiate Battle** button to a Force sharing its tile with an enemy the Player has spotted. `InitiateBattle = 1310`, so it sits beside Battle.

| Rule | Read from | Outcome when it fails |
|---|---|---|
| The Force is not in battle | `ForceActionForce.IsInBattle` | **Hidden** (`null`) |
| A spotted enemy shares the tile | `ForceActionContext.HasSpottedEnemyOnTile` | **Hidden** (`null`) |
| No battle is under way on the tile | `ForceActionContext.IsBattleUnderWayOnTile` | Disabled: *"A battle is already under way here."* |

The second rule must hide the button, never disable it: a greyed-out button would tell the player that somebody is hiding on the tile. Movement is not a rule, because the Force attacks where it already stands.

`POST /force-orders/initiate-battle` takes the attacking Forces and nothing else. Every selected Force attacks, and every enemy Force on the tile defends, whether spotted or not. At least one must be spotted for the attack to go ahead, and without one the refusal is the same whether the tile is empty or an enemy is hiding on it. The attackers are placed on the battle map by their latest step onto the tile (`IBattleEntryDirectionReader`), or as if stepping North when they have none.

The button attacks at once, with no dialog.

## The Make Contact strategy (D-1)

Offers a **Make Contact** button to a Force near a people its Player has not met. `MakeContact = 1320`, so it sits after Initiate Battle. What contact does is in [foreign-relations.md](../foreign-relations.md#first-contact).

| Rule | Read from | Outcome when it fails |
|---|---|---|
| The Force is not in battle | `ForceActionForce.IsInBattle` | **Hidden** (`null`) |
| Somebody not met is in reach | `ForceActionContext.CanMakeContact` | **Hidden** (`null`) |

There is no disabled state, because a greyed-out button would tell the player there is somebody to find. Movement is not a rule, since talking costs none, and a Force that is building may do it (`IsOfferedWhileBuilding`).

**In reach** means on the Force's own tile or any of the eight around it, wrapping where the map wraps: a Force the Player has spotted, or a tile or standing Structure inside the Player's current Sight. A claimed tile does not count. `IContactReachReader` gathers the facts and `ContactReachRules` decides. It reads nothing further once everybody has been met, and works out Sight only when an unmet people's land or Structure is actually adjacent.

`POST /force-orders/make-contact` takes the Forces and nothing about who is met, because the client cannot tell one unknown people from another. One press introduces everybody in reach. With `onlyOnSharedTile` it introduces only the peoples with a spotted Force on the same tile, which is what the encounter dialog sends. Reach is worked out again on the server, and the refusal is the same whether the land is empty or somebody is hiding there.

## The Manage Cargo strategy (F-34)

Offers a **Manage Cargo** button to a Force standing on a tile holding a MapResource it could load up from, or selected with Forces where any of them is carrying cargo — taking, exchanging and giving up goods all happen in the one dialog. The action type is still `TakeResources = 1400`, so it sits after Battle; only the player-facing name changed (**RS-60**). It is the first thing in the codebase that puts anything into a Force's cargo bank — see [asset-banks.md](../asset-banks.md#force-cargo).

| Rule | Read from | Outcome when it fails |
|---|---|---|
| The Force is not in battle | `ForceActionForce.IsInBattle` | **Hidden** (`null`) |
| The tile holds something takeable, or a selected Force carries cargo | `ForceActionContext.TakeableMapResourcesOnTile`, `CarriedWeightRaw` on `SelectedForce` and `OtherSelectedForcesOnTile` | **Hidden** (`null`) |
| It has a healthy individual to carry | `ForceActionForce.HealthyCount` | Disabled: *"… has no healthy individuals to carry anything."* |
| It holds a full turn | `ForceActionForce.HasFullMovement` | Disabled: *"… has already moved this turn. Managing cargo costs a full turn."* |

Hidden rather than disabled on the first two, by the usual rule: most tiles hold nothing takeable and no one carrying anything, and nothing the Force does this turn can change that. A Force carrying nothing is still offered the button when selected with one that is, since it is the one goods are handed to. Cargo on an unselected tile-mate does not count, because the dialog plans only the selection. The write path re-checks only the Forces that receive, through `IForceContextActionService.EvaluateActionForAsync` with the whole order as the selection, so a receiver on a bare tile still sees its giver's cargo.

### What makes a MapResource takeable

`ITakeableMapResourceReader` is the single answer, read by the context builder for the button, by the
options endpoint for what the dialog promises, and by the write handler before it charges anything. A
MapResource reaches a Force only if all of these hold:

- it has a `Quantity` of its own, above zero — a Distribution or a stratified seam keeps its amount in
  child rows, so neither is takeable yet. Timber holds a slot on every forest tile, so forests mostly
  will not offer the button;
- this Player has **discovered** it (`PlayerKnownMapResource`);
- its type does not require research to extract, or this Player has researched it
  (`PlayerMapResourceTypeKnowledge.ResearchedOnRound`);
- at least one of its yields survives that Player's `PlayerMapResourceSwitch` rows, is rated above zero,
  and names an Asset a bank can hold. An instance left with no live yield is withheld: taking it would
  strip the tile for nothing.

The true `Quantity` never leaves the backend. The dialog is told what the tile holds as **Assets**, at the quantity this Player's own estimate supports and flagged `isEstimate` where it is fuzzed: `MapResourceEstimationRules` fuzzes the instance quantity and the yield's rate prices the Asset from there, the same order the support indicator works in. So a plan can ask for more than is really there, which is what makes the shortfall below an ordinary outcome rather than an error.

### How much, and what it costs

`TakeResourcesRules` holds the arithmetic, so what the dialog offers and what the write performs cannot disagree:

- **Carrying Capacity binds the load.** A Force carries its healthy individuals times its design's per-individual `CarryingCapacity`, and each Asset's own `CarryingWeight` prices what fills it — **RS-41** for both figures, `ForceCarryingCapacityCalculator` for the sum. A plan that would overload a Force is refused whole rather than clamped: the dialog priced every drag against that same budget, so clamping would quietly rewrite the player's division instead of telling them it will not stand.
- **Each Asset is charged against its instance on its own.** A unit of a MapResource gives `MapResourceTypeYield.AmountPerUnit` of each of its live yields, so taking an Asset costs the instance that amount's worth of units, **rounded up** — the only direction that cannot credit a Force with more than the patch paid for. Taking the berries therefore lowers what is left of everything else that patch would have given, and a co-yield the player did not ask for is simply not extracted. That is the same waste their own yield switches already allow.
- **A short patch is served in ascending Force id.** Each Force's request is met in full before the next is offered what is left — first come, first served rather than levelled: levelling spreads one quantity fairly across stores the same Player owns, and this is several Forces drawing on one patch. Ascending id rather than the order the client listed them, so the same plan against the same patch always divides the same way. A Force that arrives at an emptied patch takes nothing, keeps its movement and is still named in the result, carrying its whole shortfall.
- **An Asset is drawn from the instances holding it in tile slot order**, so a tile with two patches of the same thing empties the first before touching the second rather than halving both.
- **A pile is drawn down before any patch.** Goods dropped on the tile earlier (a `TileAsset`) meet the demand first, in the same ascending Force id order, and only what they cannot supply is charged against the MapResources.
- **Picking up or receiving costs the whole turn; giving away and dropping are free.** `CampaignMovementRemaining` is zeroed on every Force that ends up with something it did not have, exactly as a split does, and left alone on one that only handed goods over. Picking anything up costs the full turn however little it is; charging proportionally is a task of its own.

### What the dialog is told, and what it posts

`GET /force-orders/actions/take-resources/options?id=1&id=2` returns the two things the dialog draws: the tile's Assets — id, name, icon, quantity, `isEstimate`, `carryingWeight` — and each selected Force, with the template its artwork comes from, its healthy and injured counts, how much of its turn is left, its Carrying Capacity and what it is already carrying. Assets rather than takeable MapResources, because the player moves Assets between a tile and a row of holds and which patch an Asset came off is the backend's business. It is an endpoint of its own because a per-action payload on the list endpoint would make every action's contract the union of every action's needs.

`POST /force-orders/take-resources` takes a **destination rather than a list of movements**: each Force, and the Assets it should be carrying once the order is done. The handler diffs that against what each Force really holds, nets one Force's losses against another's gains to find the exchange, and draws only the remainder off the tile. Movements would make the client decide which Force funded which, and the backend has to be able to divide a short patch anyway — so it owns the whole division, and the client owns only the intent.

The button always opens the dialog, whatever the tile holds, since a plan is per Force and per Asset and there is nothing the toolbar could sensibly decide on the player's behalf. What the dialog was shown is never trusted: the tile is read again through `ITakeableMapResourceReader` before anything is charged, so a patch emptied since it opened supplies nothing and the plan comes back short rather than being refused.

**Assets a Force gives up that no other Force takes are dropped (F-39)**, derived from what is left over rather than sent by the client, since a hold can carry a fraction of a unit the dialog shows rounded down. `ITileAssetDropService` routes each Asset in turn: on a tile in the Player's own completed Settlement's territory it is credited to that Settlement's network; what the network cannot place goes back into a MapResource on the tile that yields that Asset alone; whatever is still left lies on the tile as a pile of whole units, the fraction discarded. A pile amalgamates with any pile of the same Asset there and records the round it was last added to. The result reports the three under `banked`, `returned` and `dropped`. The dialog's Drop target sits beside a Destroy target that is disabled until **F-49**.

The options endpoint pools a pile's exact amount with the tile's estimated MapResources per Asset, and a tile holding only a pile offers the button to an empty Force.

One transaction covers every change: the quantity off each pile and MapResource, the Assets out of the giving holds and into the receiving ones, the drop, and the movement off each Force that received. Givers are debited before any receiver is credited, so goods passed along do not have to fit in both holds at once.

Deliberately **not** a `ForceOrder`: a context action resolves now, and nothing reads a `Gather` order today. Like the other actions here, it is gated on whose turn it is at the write path alone — see [open question 1](#1-should-the-toolbar-respect-whose-turn-it-is).

## The Cancel Activity strategy (CD-18)

One action cancels whatever a Force is engaged in across turns. It is hidden from a Force engaged in nothing and otherwise always enabled. Building a settlement is the only activity so far.

Each activity is an `IForceActivity`, which says whether it is underway, what the button is called, what the player is asked to confirm, and how to cancel itself. **A new activity is one class and one registration**: the strategy, the endpoint and the frontend need no change.

It differs from most strategies in two ways:

- **It is offered to a builder.** `ForceContextActionService` disables every action for a Force that is building unless the strategy sets `IsOfferedWhileBuilding`, as Make Contact also does.
- **Its wording comes from the backend.** `LabelFor` gives the label for one Force, such as "Abandon construction", and `ConfirmationFor` gives the text of the confirmation, sent as `confirmationMessage`. A selection whose Forces disagree gets the general label, and a selection of several gets no confirmation.

`POST /force-orders/cancel-activity` takes the Force alone, because the server knows what it is doing. It checks the owner and the turn, then has the activity cancel itself in one transaction. What abandoning a settlement does is in [settlements.md](../settlements.md#abandoning-one-that-is-unfinished).

The client cancels for one Force at a time, since the confirmation describes what that Force will lose.

## Frontend design

### Contract

`GET /force-orders/actions?id=1&id=2`, game and player read from the token via `TryGetGameContext`,
returned under an `{ actions: [...] }` envelope to match the existing `{ ranks }` / `{ tags }`
convention. Enums serialise as their string names.

The query parameter is named simply **`id`**, and carries the whole selection as a repeated parameter. The ids are `UnitInstance` ids: each selected Force is sent as all of its Units.

```
actionType:      "SplitForce"
label:           "Split Force"
displayOrder:    1000
isEnabled:       false
disabledReasons: ["Unit has already moved this turn. Splitting requires a full turn."]
```

Fetched **per selection** and cached by React Query on `["forceContextActions", "1,2"]` — the ids
sorted and joined, so selecting the same Forces in a different order hits the same entry and the key
stays a primitive rather than a fresh array identity each render. Invalidated after anything that
changes a Force's size or movement.

The frontend builds the query string with `URLSearchParams` rather than axios's `params` option, which
is the obvious thing to reach for and is wrong here: axios serialises an array as `id[]=1&id[]=2`, and
`[FromQuery(Name = "id")]` binds only the repeated `id=1&id=2` form.

### Icons and labels are the frontend's job

The frontend keeps **one registry keyed by `actionType`** holding the icon, the label, and the
interaction to run. All three are presentation concerns the backend would otherwise have to know
about — including the fact that Split cannot simply fire a request.

The backend still sends `label`, which is used for an action type the registry doesn't know about yet, and for Cancel Activity, whose wording depends on what the Force is doing. An unknown action gets a correct tooltip and accessible name but only a generic icon.

### Icon-only buttons

The button draws **the icon alone**. The label is never rendered as text — it reaches the player through
the `Tooltip` on hover and through the button's `aria-label`, which is also what a screen reader
announces.

The toolbar floats over the campaign map, so its height is map the player can't see. Captioning every
button cost a second row of text for a name the tooltip was already giving, and made each button a wide
slab; dropping it roughly halves the bar's height. The tooltip is what carries the name, and it has to
be there regardless — it is the only place the `disabledReasons` can go.

### Disabled rendering

`ContextActionToolbar` gains a disabled state rather than filtering unavailable actions out: the
button is non-interactive, its icon renders greyscale (`filter: grayscale(1)` plus reduced opacity),
and its tooltip appends the `disabledReasons` to the label. This is the whole point of the backend
returning reasons — the player learns *why* an action is unavailable without having to guess.

The disabled button carries `pointer-events: none`. That looks backwards but is what makes the reasons
reachable: browsers don't dispatch mouse events over a disabled button, so without it the `Tooltip`'s
wrapping span never receives the `mouseenter` that shows the tooltip. Making the button transparent to
hit-testing lets the span take the hover instead; the span also carries the `not-allowed` cursor for the
same reason. The full tooltip text is duplicated into the button's `aria-label` because a disabled
button isn't focusable and so can't announce its own reason.

### Splitting needs parameters

A Force can be divided in many ways, so the button opens a dialog and only the dialog posts. `SplitFormationsDialog` needs no endpoint of its own: the troops come from the map, and the base group and formation sizes from the designs and organisations the client already reads for the Forces page. The division and the preview of its troops stay in memory, and nothing is sent until the player confirms. See [Executing a split](#executing-a-split).

## Testing

| Component | Tier | Count |
|---|---|---|
| `SplitForceStrategy` | 1 — no database | 11 — per-Force only; selections are the aggregator's concern |
| `MovementModeStrategy` | 1 — no database | 6 — never hidden, blocked only by a battle, whatever its movement |
| `GetMovementModeOptionsHandler` | 2 — in-memory | 19, in `SetMovementModeHandlerTests` — the same refusal as the order, a delay from a current or a left mode, and another Player's Force not found |
| `MovementModePicker`, `SelectedForceMovementModePicker` | Vitest | 10 — the current, mixed, refused and delayed states, closing, and a choice sent, shown or refused |
| `SettlementFoundingRules` | 1 — no database | 11 — the shared boundaries: exactly at the troop minimum, movement at zero and in debt, hills allowed |
| `CreateVillageStrategy` | 1 — no database | 8 — hidden without the capability, the 60-troop threshold, each rule's reason |
| `EstablishCampStrategy` | 1 — no database | 10 — the same, at 25 troops, plus that camp and village unlock separately |
| `BattleStrategy` | 1 — no database | 3 — its type and label, hidden out of battle, enabled in battle whatever its movement |
| `InitiateBattleStrategy` | 1 — no database | 6 — its type and label, hidden without a spotted enemy and while in battle, offered whatever its movement, blocked by a battle under way |
| `InitiateBattleHandler` | 2 — in-memory | 10 — every enemy on the tile defends, the whole selection attacks, a hidden enemy refused exactly as an empty tile is, and every other refusal |
| `ForceActionAggregator` | 1 — no database | 9 — the folding rules; hide/enable/disable, reason collection, dedupe, a selection of one |
| `ForceContextActionService` | 1 — no database | 13 — fake strategies; ordering, omission, fault isolation, re-validation, every Force judged, judging part of a selection |
| `ForceActionContextBuilder` | 2 — in-memory | 34 — including a spotted enemy reported and an unspotted one not, a battle under way on the tile, capability codes, an empty capability set, the tile's terrain, whether the Force is in battle, which tile-mates are selected, and each Force's own tile's takeable MapResources |
| `ContextActionToolbar` | Vitest | 6 — disabled rendering, reason text, ordering, icon-only rendering |
| `forceActionRegistry` | Vitest | 4 — every known type gets an icon and this build's label; unknown types fall back |
| `ForceSelectionToolbar` | Vitest | 17 — ordering, troop count, fade, clickability when spent, ctrl/⌘+click, multiple pressed entries |
| `useForceSelection` | Vitest | 18 — own-forces-only filtering, default selection, the gesture trace, pinning, id-set identity, both settlement tiers opening the dialog, a multi-force selection turned away, and Manage Cargo always opening the dialog |

Executing a split adds its own:

| Component | Tier | What it covers |
|---|---|---|
| `UnledSplitRules`, `UnitDivisionRules` | 1 — no database | which divisions are legal, and how troops and wounded are shared |
| `SplitFormationsHandler` | **3 — containerised** | the Units and Commands left standing, a lone unled Unit in and out of a Command, cargo, sightings, the order, and every refusal |
| `splitFormationsModel`, `splitForceModel` | Vitest | cutting, moving and joining pieces, base groups and their leftover, and the troop preview |
| `SplitFormationsDialog`, `SplitSelectedForceDialog` | Vitest | the gestures, a lone settler party divided and rejoined, what is posted, and the refusal shown |

Executing a founding (CD-1) adds its own:

| Component | Tier | Count |
|---|---|---|
| `SettlementTierRules` | 1 — no database | 6 — each foundable tier's action and structure code, the growth tiers refused, codes unique and all seeded |
| `ConstructionRateCalculator` | 1 — no database | 16 — the anchor rate, each term's scaling, the movement cap, the floors, and work-to-turns rounding up |
| `StructureSeedData` | 1 — no database | 11 — codes unique, every row buildable with art and sight, and the village and camp calibrations asserted as arithmetic |
| `BuildingStructure` | 2 — in-memory | 13 — the per-turn step, the rate recalculated from the builder, no builder no progress, completion moving the builder into the settlement, uneven division, no-work kinds, the tile claimed, only this player's, failures isolated |
| `SettleForceHandler` | **3 — containerised** | 14 — what founding leaves behind, the settler kept or split off as the builder, orders cleared, the Primary slot razed, the quoted turns, and every refusal |
| `CreateSettlementDialog` | Vitest | 9 — the name required and trimmed, capped at 30, the refusal shown and dropped on edit, both tiers |
| `ObservedStructure` | Vitest | 6 — art by code, the name label, no label without a settlement, the completion bar |
| `structureImages` | Vitest | 4 — every seeded kind has its own distinct sprite, and an unknown or absent code has none |
| `settleForceApi` | Vitest | 4 — the body carries only force, tier and name; the tier goes as its name; failures pass through |

Taking resources (F-34) adds its own:

| Component | Tier | Count |
|---|---|---|
| `TakeResourcesRules` | 1 — no database | 13 — the per-individual rate, the overflow guards, ascending-id shares, the zero share still reported |
| `TakeResourcesStrategy` | 1 — no database | 12 — hidden in battle, where there is no cargo to manage and where only an unselected tile-mate carries any, offered on a bare tile to a carrier and to an empty Force selected with one, each disabled reason, enabled at full movement |
| `TakeableMapResourceReader` | 2 — in-memory | 16 — the quantity gate, Distribution and stratified skipped, discovery per Player, research honoured both ways, switches both ways, an Asset no bank can hold |
| `AssetBankCargoService` | 2 — in-memory | 9 — a new balance, a top-up, pooling, a bank staged in the same unit of work, a settlement bank refused, and that it saves nothing itself |
| `GetTakeResourcesOptionsHandler` | 2 — in-memory | 11 — the promised gain and its rate, capped at the quantity, the selection pooled, two resources in slot order, every refusal |
| `TakeResourcesHandler` | **3 — containerised** | 25 — the patch charged, the hold created and reused, each yield credited, the shares in id order, a Force that gets nothing left alone, only receivers judged against the whole order, and every refusal |
| `takeResourcesApi` | Vitest | 5 — the repeated `id=` form, the body, and the figures off the wire |
| `ManageResourcesDialog` | Vitest | 10 — the list and what each gives, no amounts, the pick sent, nothing decided for the player, the refusal shown |

`TakeResourcesHandler` is on the containerised tier because the take runs in an explicit transaction and
the two rules that keep a Force from ending up with two holds — `CK_AssetBank_KindTargetXor` and
`UX_AssetBank_UnitInstance` — are constraints only a real database enforces.

`SettleForceHandler` is the other fixture here on the containerised tier, and all three of `testing.md`'s
triggers apply at once: the founding runs in an explicit transaction, the lifecycle writers allocate their
sequences with raw SQL, and the name's uniqueness index is only a rule when a database is enforcing it.
`BuildingStructure` stays on the in-memory tier by substituting the writer, which is where the raw SQL is.

Keeping the rules pure confines the tier question to a single class, and that class sits on the
in-memory tier. `CompiledUnitTemplate` owns EF complex types (`Attack`/`Resistance`) which the in-memory
provider cannot materialise, but the builder only ever projects **scalars** off it and never reads a
damage profile, so the provider is untroubled. This is recorded in [testing.md](../../testing.md). If a later change
makes the builder read a damage profile, those tests will fail in the query shaper and must move to
tier 3.

## Open questions

Raised during implementation and deliberately left open.

### 1. Should the toolbar respect whose turn it is?

Nothing in the toolbar's pipeline checks the turn, so it offers actions to a player outside their own turn, and the write path refuses them. Turn enforcement for the toolbar belongs in the context, probably as a blanket rule ahead of the per-action strategies rather than repeated in each one.

Every handler that writes a Force order asks `IOwnCampaignTurnService`, which returns the player's open turn or a refusal. The handler supplies only what the player was trying to do, such as "cancel this". A new write path does the same.

### 2. Hunt is parked

Hunt is not on the toolbar. It wants to come back as its own strategy gated on a compiled capability tag
— see [tags-and-modifiers.md](../unit-design/tags-and-modifiers.md), concept 3. The registry carries a
`TODO` marking the spot.
