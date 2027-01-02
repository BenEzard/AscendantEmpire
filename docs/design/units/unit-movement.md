# Unit Movement

The source of truth for how Units move, on both the campaign map and the battlefield map: the rules, how
they are stored, and where the code enforces them. Other documents link here rather than restating any of it.

Each rule is marked as either **built** (enforced by the code named beside it) or **design** (intended, not
yet enforced). For what a Force *is*, see [military-organisation.md](military-organisation.md); for how a
template's movement stats are assembled, see [unit-design-system.md](../unit-design/unit-design-system.md).

## Shared foundations

### Two pools

A Unit has two separate movement pools:

| Column | Spent on | Allowance from |
|---|---|---|
| `UnitInstance.CampaignMovementRemaining` | The campaign map | `CompiledUnitTemplate.CampaignMovementPoints` |
| `BattleUnit.BattleMovementRemaining` | A battlefield map | `CompiledUnitTemplate.BattlefieldMovementPoints` |

They are kept apart because they are spent on different maps against different costs, and a Unit drawn into a Battle still holds the campaign movement it will need once the Battle releases it. The battle pool exists only during a Battle, and each piece of a [divided Unit](../battle-map/combat.md#dividing-a-command-or-a-unit) has its own.

### Representation

Every movement value — both pools and both allowances — is a raw fixed-point `long` on the Scale 1,000
convention of [`ScaledAmount`](../../../AscendantEmpire.Application/Helpers/ScaledNumerics/ScaledAmount.cs): a
stored `1000` means 1.0 MP. This matches every other movement, power and hitpoint value in the system, so a
pool and its allowance compare directly with no conversion.

- **"None left" needs no conversion.** `<= 0` / `> 0` hold at any scale.
- **"One whole point" is `ScaledAmount.Scale`.**
- **Decimal MP exists only at the API boundary.** The read handlers (`GetPlayerForcesHandler`,
  `GetForcesByLocationHandler`, the campaign map read) and `StepForceHandler`'s result convert raw values to
  decimal MP, so no client needs to know the convention.

### Creation

A new Unit starts with its **campaign pool full**: `CampaignMovementRemaining` set to its template's `CampaignMovementPoints`. `SpawnUnitHandler` does this for a spawned Unit, and `GameSetupService` for each player's starting Units.

### Movement domain

A Unit's `DomainType` — Land, Water, BelowWater, Air, NearEarthOrbit — comes from its body component and is
copied onto the compiled template. It decides which terrain the Unit may enter; see
[Entering a tile](#entering-a-tile--built).

### Vocabulary

- **Full move** — the Unit expends all of its movement points.
- **Partial move** — some movement points remain at the end of the turn.
- **Skipped move** — none of the Unit's movement points are expended.
- **Movement bonus** — a beneficial terrain improvement (road, railroad) or technology that lets the Unit move
  further.
- **Movement penalty** — an obstacle that slows movement (wooded or swampy areas).
- **Movement sap** — an obstacle that, once crossed, consumes *all* remaining movement points for the turn
  regardless of how many there were. Nothing is a sap today.
- **Movement obstacle** — something that blocks movement entirely, by its nature (e.g. a mountain) or by an
  aspect of the Unit (e.g. chariots cannot enter swamps without a road).

---

## Campaign Movement

### The allowance

A template's campaign allowance is **authored** on its body component (`UnitComponentBody.CampaignMovementPoints`)
and copied unchanged onto `CompiledUnitTemplate.CampaignMovementPoints` by `CompileUnitTemplateHandler`. A human
body is authored at `1000` (1.0 MP).

Health damage does **not** affect a Unit's speed.

### Stepping a Force — built

A Force moves on the campaign map one tile at a time, through `POST /force-orders/step` (`StepForceHandler`).
The request names the Force and one of eight compass directions; the server resolves the neighbour against the
Force's current tile, so a client can never name a distant destination. On a map that wraps, stepping off one
edge arrives at the other (`MapDirections.TryGetNeighbour`); on one that does not, there is no tile that way. A
diagonal step costs the same as an orthogonal one, apart from the rivers it crosses (see [Rivers](#rivers--built)).

In the client, the player steps the selected Force with the **numpad** (`useNumpadMovement`) or by **holding**
one of the eight tiles around it (`GameUI`'s `onTileHold`). Only one Force moves at a time: with several
selected, the client says so rather than moving any. Holding a tile further away says it is out of reach.

A step is refused, in this order, when:

1. the Force does not exist, or belongs to another player;
2. it has no troops left;
3. it is in battle;
4. it holds **no campaign movement** (`CampaignMovementRemaining <= 0`) — see [The entry gate](#the-entry-gate--built);
5. it is not this player's turn, or the turn has no open `PlayerTurn` row to record the step against;
6. the step runs off a non-wrapping edge of the map;
7. the tile cannot be entered, or the step cannot be taken because of a river — see
   [Entering a tile](#entering-a-tile--built) and [Rivers](#rivers--built);
8. the step would strand the Force for too long — see [Stranding](#stranding--built).

A step that passes is paid for, recorded and answered:

- The step's **whole** cost — the tile's cost adjusted for any river crossed or followed, then for the Force's [Movement Mode](#movement-mode) — comes off `CampaignMovementRemaining`, and the balance may go negative.
- The new position goes through `IForceLifecycleWriter.MoveAsync`, which stages the tile change and a `Moved`
  row in `units.MovementHistory` together; `UnitInstance.CampaignMapTileId` is init-only, so nothing else can
  move a Force. See [intelligence-and-sightings.md](../intelligence-and-sightings.md).
- The response carries the Force's new tile, remaining movement and allowance, the rivers the step crossed and
  ran along (`RiverCrossed`, `RiverAlong`), plus a re-run of the fog-of-war read, so the client redraws what the
  player can now see.

### Entering a tile — built

`MovementEntryRules.GetEntryRefusal` is the single answer to "may a Force of this domain enter this tile?". The
fog-of-war read asks it too — an observer blinded by dense terrain reveals exactly the neighbours its domain
could never have entered (see [campaign-map/vision.md](../campaign-map/vision.md#standing-in-dense-terrain)) — so what the map
reveals and what a step refuses can never disagree.

**Impassable tiles are refused for every domain**, before any domain rule is consulted:

- a geography with `IsTraversable = false` — only **Mountainous** today, refused as "Mountain terrain cannot be entered.";
- a biome with `IsTraversable = false` — only **Void** today.

The ground and what is painted on it each answer for themselves, and either one is enough. The one rule that
combines them is `CampaignTileImpassability`, which the per-Round territory pass reads too, so the ground a Force
is refused is exactly the ground that seals an enclosure ring. **Movement cost does not decide this**:
`CampaignGeography.IMPASSABLE_MOVEMENT_COST` (999) is the cost an untraversable geography carries as data, and the
geography validator holds the two in step, but nothing reads the cost to answer the question.

**Then the domain decides**, through one `IMovementDomainStrategy` per `DomainType`:

| Domain | May enter | Notes |
|---|---|---|
| Land | Dry ground only | Water is refused outright; crossing needs a ford, bridge or transport, none of which exist. Crossing a river takes the right tag (see [Rivers](#rivers--built)). |
| Water | Water only | As a step, may also sail up a Large river onto bank tiles (see [Rivers](#rivers--built)). Beaching onto an ordinary coast will be a landing action, not a move. |
| BelowWater | Water only | Same as Water, rivers included. Shallow water and depth are undesigned. |

The table is the **tile** rule, which fog of war shares. A step is judged by `MovementStepRules.GetStepRefusal`,
which applies the same impassability check and then asks the domain's `GetStepRefusal`. That differs from the tile
rule only where rivers are concerned, so a blinded observer's reveal is unaffected by them.
| Air | Anything passable | Still pays the tile's cost, and still cannot cross a mountain. |
| NearEarthOrbit | Anything passable | Behaves as Air until orbital movement is designed. |

A tile is **water** when either its biome is (`CampaignBiome.IsWater` — Coastal, Ocean) or its geography is
DeepWater or ShallowWater, so a hand-edited map that sets only one still refuses a land Force.

### Tile cost — built

```
MovementCost = Geography.MovementCost + (Biome.MovementCost − 1)
```

The geography is the ground and the biome modifies it, so a biome contributes only its excess over the neutral
cost of 1 (`MovementTargetTile.MovementCost`). The seeded values:

| Geography | Cost | | Biome | Cost |
|---|---|---|---|---|
| Flat | 1 | | Grassland, Arid, Coastal, Ocean | 1 |
| Hilly | 2 | | Desert | 1.1 |
| Deep Water, Shallow Water | 1 | | Ice, Tundra | 1.2 |
| Mountainous | 999 (not traversable) | | Woodland | 1.5 |
| | | | Forest | 2 |
| | | | Jungle | 3 |
| | | | Void | 99 (not traversable) |

So Flat Grassland costs 1, Flat Desert 1.1, Flat Tundra 1.2, Flat Woodland 1.5, Hilly Forest 3, and **Hilly Jungle 4** — the dearest passable tile the seeded terrain can produce.

What a **step** costs is decided by the Force's domain strategy (`GetStepCost`): the tile cost for Air and orbit, the tile cost adjusted for rivers for Land, and a flat sailing cost for a ship on a river. See [Rivers](#rivers--built). The Force's [Movement Mode](#movement-mode) then adjusts that whole cost.

### Rivers — built

Rivers run **between** tiles, along their edges. Each river edge is **Medium** or **Large**. A tile stores only its
South and East edges (`SouthRiver`, `EastRiver`), so each edge is stored once; see
[tiles.md](../campaign-map/tiles.md#rivers) for the model.

**Geometry** (`RiverMovementRules.Evaluate`, over a `RiverEdges` snapshot of the 3×3 block around the Force):

- An **orthogonal** step **crosses** the edge the two tiles share.
- A **diagonal** step from A to D, with B beside A horizontally and C beside it vertically, crosses only when the
  river separates A from D, i.e. when both ways round the corner cross it. The width crossed is
  `min(max(A|B, B|D), max(A|C, C|D))`, so a river that merely ends at the corner is never crossed, and the Force
  takes the easier way.
- An **orthogonal** step runs **along** a river when, on one side, both tiles have a river on their edge parallel
  to the step. The run is as wide as its narrower half; if both sides qualify, the wider wins. A diagonal step never
  runs along a river.

**What each domain makes of it:**

| Domain | Crossing Medium | Crossing Large | Along |
|---|---|---|---|
| Land, cannot swim | **Refused** | **Refused** | −0.25 (Medium), −0.5 (Large) |
| Land, can swim | +1 (`MEDIUM_RIVER_CROSSING_COST`) | **Refused** | As above |
| Land, `amphibious` | no extra cost | no extra cost | As above |
| Water, BelowWater | no effect | no effect | May sail up a Large river (below) |
| Air, NearEarthOrbit | ignored | ignored | ignored |

**Who can swim.** A Unit can swim when it is `water-borne`, or when it is `can-learn-swimming` and its Player has discovered the Swimming technology. `SwimmingRules` decides this for both maps, live on every step, so a discovery reaches Units already in the field. A `drownable` swimmer, one carrying too much, still crosses on the campaign map but cannot swim on a [battle map](#tile-cost). See [movement tags](../unit-design/tags-and-modifiers.md#movement-tags).

A Land step costs `max(MINIMUM_STEP_COST, tile cost + crossing − along)`, with `MINIMUM_STEP_COST` at 0.25. A step can both cross a tributary and run along a main river; both apply. The constants are on `RiverMovementRules`.

**Sailing up Large rivers.** A **bank tile** is a land tile with a Large river on one of its edges. A ship may stand on
one, reached and left by these steps only (`RiverMovementRules.GetSailingRefusal`):

- **Water → land**, orthogonally, onto a tile with a Large river on a side parallel to the step — a river mouth.
- **Land → land**, orthogonally, along a continuous Large river.
- **Land → water**, orthogonally, always, so a ship can never be stranded on a river.
- No diagonal step may involve land.

A step onto a bank tile costs a flat `RIVER_SAILING_COST` (0.5), ignoring the land's terrain. Steps onto water pay
the water tile's cost.

**Not built:** bridges and ferries, which will make a Large river crossable for other Land Forces, and any penalty for crossing while `drownable`. Rivers cut supply (see [unit-support-and-supply.md](unit-support-and-supply.md#supply-chains)), which waits on the supply system.

### The entry gate — built

A Force may enter any tile its domain permits **whenever it holds any movement at all**. The tile's cost is
what the Force *pays*, not what it must be holding first: the whole cost comes off on entry and the balance may
go negative. A slow Force therefore crosses expensive ground by going into debt and waiting it out, rather than
being permanently barred from ground whose cost exceeds its whole allowance.

A Force sitting on zero, or still in debt, may enter nothing.

### Stranding — built

How long a tile holds a Force is `MovementTargetTile.TurnsHeld`:

```
TurnsHeld = stepCost < remaining ? 0 : floor((stepCost − remaining) ÷ allowance) + 1
```

`stepCost` is the step's cost with rivers and [Movement Mode](#movement-mode) included, the same figure the Force is charged. `TurnsHeld` is the number of turn-ends the Force spends standing there before it can leave, and is exactly the turn on
which [replenishment](#replenishment--built) brings the balance back above zero. The comparison is not strict
on `remaining`, because landing on exactly 0 strands a Force for a turn just as debt does. A Force with no
allowance is held for ever (`int.MaxValue`).

`StepForceHandler` refuses a step whose `TurnsHeld` would exceed **`_MAX_STRANDED_TURNS` (6)**. That refuses nothing under the seeded terrain and exists to bound a future high-cost biome. Hilly Jungle holds a 1 MP Force entering on its full allowance for 4 turns, or 5 in Stealth. Swimming a Medium river to get there in Stealth holds it for 6, the longest possible. It is kept out of `MovementEntryRules` deliberately: a rule that varied with how much movement a Force held would make revealed terrain appear and disappear from the map as the Force tired.

`TurnsHeld` is the single count the step preview and the supply projection are meant to read. Neither exists
yet.

### Carry — built

Movement left over at the end of a turn is **carried** into the next, up to a maximum of **1** point. There is
no separate carry column: what the Force is still holding when its turn opens *is* the carry.

- On a **partial** move, the leftover carries, capped at 1.
- On a **skipped** move — the Force still holds its whole allowance — nothing carries, and it opens the next
  turn on the plain allowance. Sitting still does not accumulate movement.
- **Debt** carries in full and uncapped, so an overspent Force pays it back rather than having it forgiven.

A Force may therefore legitimately sit **above** its allowance (a carry on top of it) or **below zero** (debt).
Neither is an error.

### Replenishment — built

At the start of the **owning player's turn** — not the start of the round — every one of that player's Forces is
given its full allowance plus its carry. `MovementReplenishment.ReplenishCampaignMovement` is the rule, a pure
static pinned without a database:

| Leftover when the turn opens | Carry |
|---|---|
| At or above the allowance | 0 — resets to the plain allowance |
| Above 1, below the allowance | Exactly 1 |
| Anything else (a fraction, exactly 1, zero, or debt) | The leftover, in full |

`ReplenishMovementPoints` is the start-of-campaign-turn process that applies it:

- It runs **last** in the start-of-turn pipeline — `AlertSentries` (10,000), `CheckUnitSupply` (20,000),
  `ReplenishMovementPoints` (30,000) — so a supply verdict exists before any allowance is handed out. See
  [Fuel](#fuel).
- Forces standing on a battlefield map **are** replenished, so a Force does not emerge from a long Battle frozen
  in place. Wiped-out Forces are not.
- `UnitInstances.CampaignMovementReplenishedOnRound` makes it run **once per Round**. That stamp is load-bearing:
  a second run in one Round would see a leftover at or above the allowance, bank nothing, and destroy the carry
  the first run granted.
- A Force whose template has no compiled snapshot is skipped and left unstamped, so it is retried next Round,
  rather than failing the pipeline and blocking the player's turn.
- `UnitInstance` has no row version, so two overlapping runs for one player would both write. Campaign turns are
  handed over one at a time, so this is not reachable today.

Replenishing per player keeps the carry alive through the other players' turns, and computes the allowance
against state that is true at the moment it is spent.

### Scenarios

`MP` = the Unit's movement points, `MC` = the tile's movement cost, `Held` = its `TurnsHeld`.

| Scenario | Walkthrough |
| --- | --- |
| Warrior onto Plain (MP=1, MC=1) | T1: MP after `= 0`. T2: MP `= 1` and it moves. **Held 1.** |
| Warrior onto Plain+Forest (MP=1, MC=2) | T1: MP after `= −1`. T2: MP `= 0`, no move. T3: MP `= 1`, moves. **Held 2.** |
| Warrior onto Flat Jungle (MP=1, MC=3) | T1: MP after `= −2`. Moves again on T4. **Held 3.** |
| Warrior onto Hilly Jungle (MP=1, MC=4) | T1: MP after `= −3`, then `−2`, `−1`, `0`; moves again on T5. **Held 4.** The dearest seeded tile. |
| Cavalry onto Plain (MP=2, MC=1) | T1: MP after `= 1` — can move another tile. **Held 0.** T2: MP `= 2`. |
| Cavalry onto Forest (MP=2, MC=2) | T1: MP after `= 0`. **Held 1.** T2: MP `= 2`, can move. |
| Cavalry (MP=2.2) into Hilly Jungle from a full allowance | T1: MP after `= −1.8`. T2 opens on `0.4` and it may move. **Held 1.** |
| The same Cavalry, holding only 0.2 when it enters | T1: MP after `= −3.8`. T2 opens on `−1.6` and cannot move; T3 opens on `0.6`. **Held 2** — the price of a permissive gate. |
| Cavalry (MP=2.2) spending two whole tiles a turn | The 0.2 it cannot spend carries, so it opens on 2.2, 2.4, 2.6, 2.8, then **3.0** — a third move on turn 5 — and starts over at 2.2. This is what makes a fractional allowance worth having. |
| The same Cavalry, skipping a turn | It ends the turn holding all 2.2, which is at its allowance, so it banks nothing and opens the next turn on 2.2. |
| The same Cavalry, stranded on 1.5 by a tile it cannot afford | The carry is capped at 1, so it opens on `2.2 + 1 = 3.2`, not 3.7. |
| A Unit that ended the turn 1.0 in debt | Debt carries in full: it opens on `allowance − 1.0`. |
| Warrior on Plain with road (MP=1, MC=1) — *design* | A road halves MC to `0.5`, so the Unit makes two moves in one turn (MP after move 1 `= 0.5`, after move 2 `= 0`). **Held 0, then 1.** Roads are not built. |

### Fuel

**Design, not enforced.** A body component requires **0 or 1** fuel type to power its movement. Supply is
reckoned by `CheckUnitSupply` at the start of the owning player's turn, before replenishment, and:

- a Unit whose body requires fuel it does not have receives **no campaign movement at all** that turn — its
  remaining movement is set to zero, not to the allowance and not to the carry;
- fuel used is the same regardless of movement bonuses, penalties or terrain;
- a Unit that does not move on the campaign map expends no fuel;
- when a Command has fuel for some but not all of its Units, it either stays put or leaves the unsupplied Units
  behind.

`CheckUnitSupply` is a stub and there is no asset system for it to read, so no Unit is denied movement for
want of fuel. The ordering that makes the rule implementable is in place and pinned by a test, and the rule is
recorded as a `TODO` on `ReplenishMovementPoints`. See [unit-support-and-supply.md](unit-support-and-supply.md)
for supply chains and the other support types.

### Commands

A Command moves as one Force: a step takes every Unit in it, and the Command's own tile, together or not at all. It moves at the speed of its **slowest** Unit — `MIN(members)`, derived on read rather than stored.

- Each Unit pays its own movement domain's cost for the tile, from its own remaining movement. A Command holds one domain, so today that is the same price for every Unit.
- The step is refused whole, naming each Unit at fault, or the Force where it holds one Unit, if any Unit has no troops, has no movement left, is in battle, is building, cannot enter the tile, or would be held there too long.
- Each Unit gets its own `Moved` history row. The rows of one step share a turn sequence number, and spotting rolls once, for the Command.
- Stepping onto a spotted enemy attacks with every Unit in the Command.
- The map and the needs-orders list each show a Command as one Force: its total troops, its lowest remaining movement and its strongest Unit's picture. A spotted enemy Command is shown the same way, with its movement masked.
- The selection bar shows each Unit of a Command, with [a border around them](force-selection-toolbar.md#a-command-is-a-bordered-group-of-units), and selects them together.
- Founding a settlement and cancelling an activity act on a single Unit, so the client offers them to a Command only while it holds one Unit. The server also refuses a founding by a Unit that shares its Command.

**Design, not built.** Where a Unit cannot enter a tile, the player can **separate** it from the Command and move the rest.

### Movement Mode

**Built:** each Command has a mode, held in `Command.MovementMode`. Its Player can change it, and it changes what a step costs, how easily the Force is spotted and how well it spots others.

| Mode | Step cost | Exposure | Detection | Meant for |
|---|---|---|---|---|
| `Normal` (the default) | ×1 | ×1 | ×1 | Ordinary travel |
| `ForcedMarch` | ×0.5 | ×2 | ×0.5 | Racing across safe ground |
| `Stealth` | +1 | ×0.4 | ×1 | Slipping past or closing in on an enemy |
| `Unafraid` | ×1 | Always spotted once in Sight | ×1 | Being seen on purpose |

The mode applies to the whole step cost, rivers included, and a Forced March never takes it below `MINIMUM_STEP_COST` (`MovementStepRules.ApplyMovementMode`). Each step costs what the Force's mode says when it is taken. The charge, the [stranding](#stranding--built) check and the `StepCost` sent to the client are all this figure. `RiverMovementCost` is its difference from what the ground alone would cost in the same mode. Taking resources and founding a Settlement cost the same in every mode.

**Spotting counts every mode the Force has acted in this Turn, as well as its current one** (`MovementModeRules`). The most visible of them sets its [exposure](../campaign-map/vision.md#the-chance-of-being-spotted) and the lowest sets its Detection, so a Force that Forced Marches and then switches to Stealth is still rolled for as a Forced March. Acting means spending movement, and one Unit acting counts for the whole Command. A mode chosen and left without acting in it has no effect. When the mode changes or building starts, the one left behind is added to `Command.ActedMovementModes` if any Unit's movement differs from its `CampaignMovementAtModeEntry`. The set lasts through the other Players' Turns and the start-of-Round roll, and is cleared when the Force's own next Turn opens.

`PUT /force-orders/movement-mode` (`SetMovementModeHandler`) takes the selected Forces and a mode. Naming any Unit of a Command changes the whole Command, and either every selected Force changes or none does. It costs no movement, can be done any number of times in a Turn, and the mode is kept from Turn to Turn.

The order is refused when:

- it is not the Player's own Turn, or a Force belongs to another Player;
- a Force is in battle;
- a Force is building. **A builder is always Unafraid**, whatever mode it was in. It returns to that mode if the building is cancelled;
- the mode is Stealth and any Unit with troops left in a selected Command has the `conspicuous` tag. The refusal names the design.

A new Force is Normal. Each Force a [split](military-organisation.md#who-leads-each-force) makes keeps the original's mode and the modes it acted in, and so do a camp's builder and the party it left.

In a Battle each group has [a mode of its own](#movement-mode-on-the-battle-map).

### Movement modifiers

**Not applied.** No unit bonus, penalty or modifier affects any step today. The tile cost, adjusted for [rivers](#rivers--built) and [Movement Mode](#movement-mode), is the whole price.

Nothing reads modifier data. The `MoveModifier` enum names the intended bonuses (`JungleCrasher`,
`ForestWalker`, `RiverRunner`, `Amphibious`, `IgnoreHillsPenalty`, `RoadAffinity`, `RailAffinity`,
`MagTubeAffinity`), and the legacy `CompiledDesignStats.ModifiersJson` column holds modifiers as JSON, but
`CompiledUnitTemplate` has no equivalent, nothing parses the JSON, and there is no authoring UI for movement
modifiers.

**Design.** Campaign movement bonuses and penalties also apply on the battlefield map.

### Battles on entry

**Partly built.** A step onto a campaign tile holding another player's Forces that the stepping player has spotted starts a Battle (`StepForceHandler`, through `IBattleEngagementService`). With none spotted, the step is an ordinary move and the Forces share the tile. See [Spotting and battle](../campaign-map/vision.md#spotting-and-battle).

- The Force pays for the step and moves onto the tile exactly as an ordinary step would.
- The tile's battle map is generated if it has never had one, and reused if it has. If it can't be generated, the
  step is refused and nothing moves.
- The attacker and every enemy Force on the tile, spotted or not, join the Battle (`BattleId`), which is what marks them as in battle — a Force in battle is refused any further campaign step. Each is given a deployment area but no battle map tile; see [battle-map/combat.md](../battle-map/combat.md#starting-positions--interim-placement).
- A `battle.Battle` is commenced with one participant per player, attacker first, each recording whether it had spotted the enemy (`HadSightAtCommencement`), and its history is recorded, all in the same transaction as the move.
- A step onto a tile that already has an open Battle is refused. Joining it instead is COMM-4.

Not built: there is no alliance model in battle, so any other player's Force is an enemy; fortifications don't trigger anything; and no battle turn queue is created (COMM-3). See [battle-map/combat.md](../battle-map/combat.md#triggering-a-battle).

### Multi-turn move orders

**Not built.** `POST /force-orders/move` (`MoveForceHandler`) resolves the destination tile, refuses a move outside the player's own turn, and then returns success without doing anything. `PathFinder` — a Dijkstra search over the eight-way grid with wrapping and per-edge boundary costs — is not registered in DI and has no production caller. `units.ForceOrders` and `units.ForceOrderMovementSteps` hold the tables such an order would use.

**Design.** Players may plan moves in advance while it is not their turn; when their turn starts, if no adverse
changes are detected, the pre-programmed moves are actioned automatically. See
[turn-structure.md](../turn-structure.md).

### What the client is told — built

The campaign map read (`PlayerForce` → `ObservedForce` → `IForceStub` / `DTForceStub`) carries, per Force:

| Field | Type | Meaning |
|---|---|---|
| `HasCampaignMovementRemaining` | `bool?` | `CampaignMovementRemaining > 0` |
| `CampaignMovementRemaining` | `decimal?` | What is left, in decimal MP. May be negative or above the allowance. |
| `CampaignMovementPoints` | `decimal?` | The allowance, as the denominator for the figure above. |
| `MovementMode` | `string?` | The Force's [mode](#movement-mode), by name. `Unafraid` while it is building. |

**All of them are `null` for a Force the viewer does not own.** How far an enemy can still move is intel the vision rules never granted; seeing that a Force is standing there is one thing, knowing whether it can still act is another. The client normalizer defaults a missing `hasCampaignMovementRemaining` to `true`, so nothing is faded on no evidence, and leaves the numbers `null`, so nothing is shown.

The boolean is a display hint, never authorisation: whether a Force may act is decided server-side against a
freshly built context.

The client uses these in four places:

- The [force selection bar](force-selection-toolbar.md) fades a Force with no movement left (it stays clickable),
  sorts it after those that still have some, and shows an `X / Y` figure. The numerator can legitimately exceed
  the denominator (`3.2 / 2.2`) because of carry.
- The same bar shows each Force's mode as an icon, and the [Movement Mode picker](force-context-action-toolbar.md#the-movement-mode-strategy-f-84) marks the current one.
- The tile tooltip lists `Force #id: X / Y MP` for the player's own Forces.
- A step's response updates the moved Force's remaining movement in place.

The end-of-turn check `CampaignRemainingMovementCheck` lists the player's Forces on the campaign map with
`CampaignMovementRemaining > 0`. It says a Force *has* movement, not that anywhere is open to it.

### Movement in context actions

Two context actions read campaign movement; their full rules are in
[force-context-action-toolbar.md](force-context-action-toolbar.md).

- **Split Force** needs a full turn: `CampaignMovementRemaining >= CampaignMovementPoints` (`HasFullMovement`).
  With carry this does not prove the Force has not moved — a Force can open above its allowance and, having
  moved, still sit at or above it. Tightening it needs the total granted this turn, which is not stored, so it is
  knowingly loose and pinned by a test.
- **Create Village** and **Establish Camp** need any movement at all (`> 0`), so a Force in debt is refused.

### Open questions

- How are roads, railroads and mag-tubes modelled, and do they halve the tile cost or bypass it?
- How do Land Forces cross water — fords, bridges, transport — and how do ships land on a coast?
- Should submarines be barred from shallow water, and should depth affect what can see them?
- Can Air Forces overfly mountains?
- How does orbital movement work, if not on the tile grid?

---

## Battle Movement

### The allowance — built

A template's battlefield allowance is **derived, never authored** (UD-52):

```
BattlefieldMovementPoints = MAX(0, Body.Power − SUM(Weight of fitted components))
```

Every piece of kit is paid for in tiles: a man carrying a knife crosses 6.5 tiles a turn, the same man with a
sword or spear 6, and in armour with a spear and shield 5.

Three things about the formula are easy to get wrong:

- **The body's own weight is excluded.** Power is what the body can move with *once it is already carrying
  itself*, so subtracting its weight again would charge for it twice. Only components fitted into the body's
  slots subtract. This is why `CompiledUnitTemplate.TotalWeight` (which *does* include the body) and the movement
  figure disagree — that is correct, not a bug.
- **It is floored at zero.** An over-loaded design stands still rather than acquiring negative movement.
- **Fractions are exact.** Everything is raw Scale 1,000, so 6.5 tiles is simply `6500`.

The **agreed calibration** — the numbers that make the design targets come out right:

| Item | Decimal | Raw |
|---|---|---|
| Body power (human) | 7.0 | 7,000 |
| Spear / sword | 1.0 | 1,000 |
| Knife | 0.5 | 500 |
| Armour | 0.5 | 500 |
| Shield | 0.5 | 500 |

Which yields: sword or spear alone **6.0** tiles, knife alone **6.5**, armour + spear + shield **5.0**. Power is
anchored at 7.0 because that makes the existing catalogue values (the human body's power, the primitive spear's
weight) correct as they stand. Only the spear exists as a component; the other weights are the calibration those
components should be authored with.

The arithmetic lives in **two places on purpose**:

- `BattleMovementCalculator` (`Features/UnitComponents/Services`) is authoritative. `CompileUnitTemplateHandler`
  calls it and writes the result into the snapshot, ignoring whatever sits on the body.
- `calculateBattleMovementPoints` (`features/unitdesign/model/battleMovement.ts`) mirrors it, because the designer
  shows the figure live as components are dragged in and out, before a save. `BattleMovementCalculatorTests.cs`
  and `battleMovement.test.ts` pin both to the same calibration cases; change one and you must change the other.

### Power has a second consumer

Battlefield movement is no longer the only thing that reads `Body.Power`. **Construction reads it too**, as how
hard a body can work:

```
BuildPointsPerTurn = Power × HealthyCount × MIN(1, CampaignMovementRemaining / CampaignMovementPoints)
```

`ConstructionRateCalculator` owns that, and it is what decides how long a settlement takes to go up — see
[settlements.md](../settlements.md#construction). Nothing else in the game reads Power: no cost and no combat
calculation touches it, though it is copied onto the compiled snapshot and surfaced in read and export
projections.

**So the 7.0 anchor now serves two calibrations at once.** Retuning it moves every battlefield allowance *and*
every build time, and the two are pinned by different fixtures — `BattleMovementCalculatorTests` /
`battleMovement.test.ts` for the tiles, `ConstructionRateCalculatorTests` and `StructureSeedDataTests` for the
build. Expect to re-anchor the `BuildPointsRequired` totals in `StructureSeedData` alongside any change to it.

Note which movement figure each uses: the battlefield allowance is derived *from* Power and weight, while the
construction rate reads Power and the **campaign** allowance. The two movement pools are separate (see
[Two pools](#two-pools)), so a change to one does not move the other.

`UnitComponentBody.BattlefieldMovementPoints` still exists as a column but is ignored; the Entity Setup Tool
shows the derived value read-only. Removing the column is tracked as **UD-53**.

### The pool — built

`ReplenishBattleMovement` fills `BattleUnit.BattleMovementRemaining` as each battle round opens, round 1 included. It covers every `BattleUnit` of that Battle with troops left, deployed or not and whoever owns it, and nothing carries over. Each step on the battle map spends from it, and it never goes below 0: unlike on the campaign map, there is no debt.

`Battle.MovementReplenishedOnRound` makes the restore happen once per round. It is held on the Battle, not the Unit, because battle round numbers restart with each Battle.

### Stepping a Force on the battle map — built

A deployed Force moves one tile at a time, through `POST /force-orders/battle-step` (`StepBattleForceHandler`). The request names any `BattleUnit` of the Force and one of the eight directions, and everything with troops left in that group moves with it. The Player steps the selected Force with the **numpad** or by **holding** one of the eight tiles around it, as on the campaign map.

Each Unit in the group pays its own [cost](#tile-cost) from its own pool, in the same save as the move and its history. A Force can keep stepping until one of its Units cannot afford another step. [Splitting a deployed Force](../battle-map/combat.md#dividing-a-command-or-a-unit) also spends battle movement: 1 from every Unit in the group, on top of the cost of the step for those that move. When a Unit is cut into formations, each piece starts with what the Unit had left and pays for itself.

A step is refused, and nothing changes, when:

- the Force belongs to another player, is not deployed or has no troops left;
- it is not the Player's own battle turn, or that turn has no open `PlayerTurn` row to record the step against;
- it would leave the area inside the red border;
- another Force with troops left is on the tile, whoever owns it. This gives away an enemy the Player has not seen;
- the ground cannot be read;
- any Unit in the group cannot enter the tile or cannot afford it. The reason names every Unit that cannot enter. However many Units have too little movement left, the Player is told once, for the whole Force: "This force has insufficient movement points remaining."

**History.** `IBattleMovementWriter` is the only writer of two append-only tables, which are deleted with the Game:

- `battle.BattleMovementHistory` has a row for each Unit that stepped: the Battle, the `BattleUnit`, its Unit, Command, owner and template, the tiles it left and entered, and the battle lane's `PlayerTurn`. The rows of one step share a `TurnSequence`.
- `battle.BattleMovementWitness` has one row per step for each other Player who saw it, however many Units stepped, so a Command is reported once. It says whether they saw the tile the step left, the one it entered, or both.

Who saw a step is worked out as it is made, from where the other Players' Forces stand. As on the campaign map, the acting Player's coalition is left out, and what one member of another coalition sees is recorded for all of its members. Unlike there, no spotting is needed: an enemy is seen on any tile a Unit watches, as on the live battle map ([Vision: fog of war](unit-mechanics.md#vision-fog-of-war)). No screen shows the history yet (COMM-19).

Each step also updates the `Battle` row, so a step and a deployment, or two steps, sent at the same moment cannot put two Forces on one tile. The step itself explores nothing: the client reads the battle map again after each one, and that read explores what the Force now sees. It sends no second step until the read is back.

### Movement Mode on the battle map

**Built:** each group has its own [mode](#movement-mode), held in `BattleUnit.MovementMode`, so groups of one Command can be in different modes. It changes what a step costs (see [Tile cost](#tile-cost)), and each step uses the mode the group is in when it steps. **Not built:** detection is the same in every mode (F-108), and the battle map has no picker for the mode (F-109).

Every `BattleUnit` starts the Battle in its Command's campaign mode, or `Unafraid` if it is building. Changing it never changes `Command.MovementMode`, which applies again when the Battle ends. [Dividing, rejoining and splitting](../battle-map/combat.md#dividing-a-command-or-a-unit) all keep the mode.

`PUT /force-orders/battle-movement-mode` (`SetBattleMovementModeHandler`) takes any `BattleUnit` of the group and a mode, and changes the whole group. It costs no battle movement and can be done any number of times in a battle turn. The order is refused when:

- it is not the Player's own battle turn, or the group belongs to another Player;
- the group is not deployed, or has no troops left;
- the mode is Stealth and a Unit of the group with troops left has the `conspicuous` tag. The refusal is worded as on the campaign map, and the other groups of its Command are not affected.

### Tile cost

**Built.** `BattleMovementRules.EvaluateStep` prices a step for one Unit, or refuses it with a reason the Player can read. It holds every number below.

```
cost = (ground multiplier + levels climbed), adjusted for Movement Mode
```

- The ground multiplier comes from the tile being entered. Level, open ground costs 1.
- Where slow ground also has a tree, only the higher of the two counts. If either is closed to the Unit, so is the tile.
- Each level climbed costs 1 more. Going down costs nothing extra.
- A diagonal step costs the same as a straight one.

**[Movement Mode](#movement-mode-on-the-battle-map)** adjusts the ground and the climb together. Forced March saves less here than on the campaign map, because nothing offsets it until detection is built (F-108). There is no minimum step cost, because no step comes near to being free. The 1 movement a split costs is the same in every mode, but the step of a part that moves is not.

| Mode | Step cost | Level, open ground |
|---|---|---|
| `Normal`, `Unafraid` | ×1 | 1 |
| `ForcedMarch` | ×0.75 | 0.75 |
| `Stealth` | +1 | 2 |

The tables below are the costs before the mode is applied.

**Ground** depends on the body's movement class. ✕ means the ground is closed.

| Ground | Foot | Mounted | Wheeled |
|---|---|---|---|
| Any plain land biome | 1 | 1 | 1 |
| Salt Flat, Oasis, Tall Grass, Clearing, Stream | 1 | 1 | 1 |
| Wadi | 1 | 1 | 1.5 |
| Beach | 1 | 1.5 | 2 |
| Scrub | 1 | 1.5 | 1.5 |
| Rocky Shore | 1.5 | 2 | ✕ |
| Dune Sea | 1.5 | 1.5 | 3 |
| Deep Snow | 2 | 2 | 3 |
| Marsh, Salt Marsh, Bog | 2 | ✕ | ✕ |
| Thicket | 2 | 3 | ✕ |
| Mangrove, Crevasse Field | 3 | ✕ | ✕ |
| A tree | 1.5 | 2 | ✕ |

**Rivers and lakes** depend on the Unit's tags, whatever its movement class. Who can swim is the same as on the [campaign map](#rivers--built), except that a `drownable` Unit cannot. `amphibious` works whatever the load.

| Ground | Cannot swim | Can swim | `amphibious` |
|---|---|---|---|
| Ford | 1 | 1 | 1 |
| Medium river, lake | ✕ | 2 | 1 |
| Major river | ✕ | ✕ | 1 |

**Affording a step.** A Unit needs the whole cost, with one exception: while it still has its full allowance it can always take one step onto ground it can enter, paying everything it has. This holds in every mode, however dear Stealth makes the step. A Unit with an allowance of 0 cannot move.

`BattleForceMovementQuery` lists the Forces a player could still move, for the prompts on ending a campaign turn and on ending a battle turn. It covers only Battles where it is currently their battle turn. A Unit can still move when it can afford level, open ground in its group's current mode, or has its full allowance if that is less, but never when its allowance is 0 (`BattleMovementRules.CanAffordOpenGround`). A group is left out when any of its Units cannot move, because the whole group is then stuck. The query does not look at the ground, so a listed Force may still have nowhere it can go.

A half point does not buy half a move: on open ground in Normal, 6.5 is six tiles with 0.5 left over. It counts on ground with a fractional cost, such as woods at 1.5.

### Rounds

**Built.** A battle is divided into rounds, and each player has one battle turn in each, normally starting with the attacker. During it they can move any of their Forces in any order, each as often as its movement allows. When a round opens, every Unit's movement points are restored (see [The pool](#the-pool--built)).

**Design.** A Unit can **pass** instead of moving, which can increase its strength. See [battle-map/combat.md](../battle-map/combat.md#battle-flow) for round limits and objectives.

### Terrain

**Built**, also in `BattleMovementRules`:

- **Only Land Units** can move. Any other domain is refused.
- **Closed to every Land Unit**, whatever its tags: the sea (Coastal, Ocean, Shallows and Reef), Void and Unknown.
- **Height.** Rivers and the sea count as height 0, so going from a river to a bank at height 1 is a climb of 1. A lake on high ground keeps its own height.
- **Slopes.** Wheeled Units cannot go up or down 2 levels at once. Foot and Mounted can.
- **Cliffs** are 3 levels or more. Going up needs `rock-climber` and going down needs `abseiler`. Wheeled Units can do neither, even with the tag.
- **Waterfalls** are cliffs where either tile is a Stream. Nobody can climb or descend one.
- **Diagonals** are refused when both tiles beside the step are closed to the Unit by their ground or height. Forces standing there and what those tiles would cost make no difference.

**Design.**

- Campaign-map movement bonuses and penalties also apply on the battle map.
- Passive fortifications (palisades, walls, moats, tank traps, horse sticks) block or slow movement, and roads
  speed it up. See [battle-map/battle-maps.md](../battle-map/battle-maps.md#fortifications).

### Boundaries and the safe zone

**Design.** A battlefield map carries a two-tile boundary on each side, taken from the neighbouring campaign tiles
(see [battle-map/battle-maps.md](../battle-map/battle-maps.md#tile-boundaries-sourced-from-neighbouring-tiles)).

- Nobody can cross the red border between the central tile and the boundary, attacker or defender (**built**, in `StepBattleForceHandler`). Leaving the battlefield will need a retreat, which is not built.
- Units placed within a boundary can attack into the central tile but may move only **within their boundary**.
- The 2×2 corner voids cannot be entered.
- A Unit that reaches the **safe-zone line** on the side opposite its entry has safely crossed the campaign tile.
  Once safe it cannot attack or be attacked, unless it re-enters from that side.

### Fuel

**Design, not enforced.**

- A Unit on the battle map expends fuel whether or not (and however much) it moves.
- A Unit **out of fuel** moves only **30%** of its normal distance per round.
- A Unit that **enters a battle unsupplied** carries two battle rounds' worth of fuel, and cannot move for the rest
  of that battle.
- A Unit that **enters a battle supplied** keeps that supply until the end of that player's next campaign turn.

### What the client is told — built

The battle map read (`GetPlayerBattleMapHandler`) carries battle movement and the battle's Movement Mode for the Player's own Units only, never an enemy's. The campaign map carries neither. Figures are decimal in the response.

- Each Unit on the map has `BattleMovementRemaining` and `BattleMovementPoints`, its allowance, and the `MovementMode` of its group. Units waiting to be deployed have none of these.
- `GroupSteps` has one entry for each group on the map, with the ids of its Units, a step for each explored tile around it, and the actions its toolbar offers. Unexplored tiles are left out.

| Step field | Type | Meaning |
|---|---|---|
| `Cost` | `decimal?` | The most any Unit of the group would pay, or `null` when the step would be refused |
| `IsBlocked` | `bool` | The tile cannot be entered: closed ground, a slope or cliff, a blocked diagonal, outside the red border, or another Force. One Unit that cannot enter is enough. It is `false` when the group only lacks the movement |
| `IsClosedByTerrain` | `bool` | The tile is blocked by the movement rules, rather than by another Force or the red border |
| `Refusals` | `string[]` | Why the step would be refused, in the words the step itself uses |
| `EntryRefusals` | list | Which Units cannot be split off onto the tile, and why. This includes lacking the movement for the step and the split together. A Unit's entry holds for any formation cut from it |

`BattleGroupStepRules` judges both these tiles and the step itself, so the two agree on ground and cost. Steps are sent whether or not it is the Player's battle turn. An enemy blocks a tile only when the group's own Force sees it, even if another of the Player's Forces does, because the map does not show it while this one is selected. Trying to step there is still refused.

The client works out no costs. `BattleMapScreen` shows the selected group in `BattleForceToolbar`, with its actions above ([Force context action toolbar](force-context-action-toolbar.md)), puts a dashed red border on each tile closed by its terrain, and describes the tile the group stands on in `BattleTileToolbar`, or a neighbouring one once it is clicked, without a request. `BattleForceToolbar` has one card for each unit template in the group, with the troops of its units added together. The movement of the unit with least left is on the card for a Force of one unit, and once below the cards, inside the border, for a Force of several. Clicking a card centres the map on the group. The side panel's **Forces** tab (`BattleForcesPanel`) has a card for each unit, and shows movement the same way. Clicking one centres the map on that unit, without selecting it. In both, a group's pictures are faded once any of its units has no movement left, because the whole group is then stuck. The other groups of its Command are not affected. These are separate from the campaign map's toolbars, which they resemble.

### Open questions

- Can a Unit attack **and** move in the same round? See [open-questions.md](../open-questions.md#combat-domains-and-unit-capabilities).