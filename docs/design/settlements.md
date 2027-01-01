# Settlements

## Types of settlement

In rough order of growth:

- Camp
- Village
- Hamlet
- Town
- City
- Major City

Only the first two can be **founded**. The rest are reached by growth, which is not built. The tier is
stored on the settlement rather than inferred from the structure standing on its tile, because growth
moves the tier and the artwork together and the row has to say which it is without a join.
`SettlementTierRules` is the single place that maps a tier to the toolbar action whose rules judge it
and the `structure.Structures` code that stands for it.

## Founding one

A settler founds a settlement where it stands. The action is offered by the context-action toolbar —
Create Village and Establish Camp, gated on the `create-settlement` and `create-early-camp`
capabilities the settler's camping-materials component carries — and is taken through
`POST /force-orders/settle`, which carries the force, the tier and — for a tier that has one — the
player's name for it. Nothing else: the game and player come from the game token, and the tile is
wherever the force is standing.

**Only a village is named.** A camp is a place the settlers stopped rather than one they founded, so it
carries no name: Establish Camp founds outright, and only Create Village opens a dialog to ask for one.
`SettlementTierRules.IsNamed` is the single place that says which tiers are which; the server drops any
name sent for one that is not named, so the rule cannot be sidestepped by a client that ignores it.

**One settler, not a selection.** A settlement takes one name and one founding cohort, so there is nowhere to put a second of either; a selection of several forces is turned away rather than pooled.

**Settlers sharing a Command split off first.** Founding acts on one Unit, and a builder has to stay put, so settlers in a Command with other Units are refused and the player is told to split them off. A Unit with no troops left still counts as one of the others. The server refuses this before anything changes.

The order is judged by re-running the very strategy that rendered the button, so a refusal's wording is
the one the disabled button would have shown. The rules themselves — the capability, the troop minimum,
the terrain, the movement — are in
[units/force-context-action-toolbar.md](units/force-context-action-toolbar.md).

What founding does, in one transaction:

- razes whatever already held the tile's **Primary slot**, which keeps that structure's history and reports its loss to anyone watching. The client asks first, for a camp as well as a village: pressing the button shows the standing structure and the one replacing it, and nothing is sent unless the player agrees. The check is the client's alone, so the endpoint itself replaces without asking;
- **sets the settlers to building it** — the founding force itself, or a party split off it; see [What the founding costs](#what-the-founding-costs) below;
- founds the settlement's structure at 0%, with its opening build rate;
- writes the settlement — its name, its tier, the round it was founded in and the player who founded it. Nobody lives in it until it is built.

A name is **unique within the game**, trimmed, and at most 30 characters — short because it is drawn as
a label above the settlement, and a long one would cover its neighbours. A duplicate is refused by name
so the player knows which name to change. Uniqueness is enforced by an index filtered to the rows that
have a name, so any number of camps may stand unnamed in one game.

The dialog's own check is only that something was typed; it never trims. What a name may be is the
server's to judge, and it judges what it is sent, so the stored name is what its refusals are written
about. The button is never disabled — an empty name is answered with a message rather than a button that
will not press.

**A settlement's people are population segments in its asset bank** — one row per group sharing a status (the catalogue asset: Civilians, or the subjugated Slaves / Interned / P.o.W.), a nationality (whose people they are) and the round the holder took control of them (null for civilians), each counted healthy and sick. Two captures in different rounds are two rows, so each group keeps its own clock; people arriving as a group the bank already holds add to it. A settlement holds nobody while it is being built, and on completion the builder's people become a segment in its new bank, the force's injured arriving as the settlement's sick. A force carries the same three facts as columns, since it is always a single cohort. See [asset-banks.md](asset-banks.md) and [assets-data-model.md](assets-data-model.md#what-the-figures-will-come-from).

Ownership of a settlement is the **structure's** `OwnedByPlayerId`, which a capture moves. The
settlement row records only who *founded* it, which never changes.

### What the founding costs

A **village** takes everyone who founds it, however many they are: the whole force becomes its builder in the Command it already has, and its standing orders are cleared.

A **camp** is a party that stopped rather than a force that ended, so a column strong enough to spare them drops one off and marches on. When the force holds at least **twice the camp minimum** — 50, for a minimum of 25 — exactly 25 are split off into a new force on the same tile, which builds the camp, and the rest keep their Command, their movement and their orders. The new force has a Command of its own, spotted by every player who had spotted the party it left. Below that, the whole force builds the camp like a village.

The threshold is twice the minimum because that is the same as saying *the founders only split off when
what remains could still found another camp*. That is what settles the boundary: at exactly 50 the
force survives, because the 25 left behind are still a legal founding party.

Either way the settlers are counted **once**: they are a force while they build and a population segment in the settlement's bank once it is built, never both. The founders are drawn from the healthy first, so a column does not settle its wounded and march on with the able-bodied.

The minimum is authored per tier in `SettlementTierRules`, and is the same number twice over: what a
force is refused for lacking, and what is deducted when it splits.

### The settlers stay on the map until the building is finished

The force building a settlement is its **builder**, linked to the structure through `UnitInstance.BuildingStructureInstanceId`. That link is the whole of the "building" state, and it persists across turns:

- **A builder takes no orders except to abandon the building.** Every other action on the toolbar is shown disabled with the reason, a campaign step is refused, and it is left off the needs-orders list.
- **A builder is fed like any other force**, off the tile it stands on. A half-built settlement does nothing to help it, nor any force that accompanied it. See [campaign-map/tile-yield.md](campaign-map/tile-yield.md).
- **On completion the builder's people become a population segment in the settlement's bank**, healthy as healthy and injured as sick, as the cohort the force was, and the builder leaves the map. Watching players are told of the completed settlement, not of a destroyed force.
- **Whatever the builder was carrying goes into the settlement's bank**, then into the rest of its network where the bank has no room. See [asset-banks.md](asset-banks.md#force-cargo).

A structure has at most one builder. A structure with none makes no progress: it is discontinued.

### A builder that would take too long gives up

At the end of each of the owner's turns, before any work is added, `BuildingStructure` estimates how many turns the builder needs to finish what is left, the same way the toolbar does. **More than 10, and the builder abandons the work** — typically because starvation or wounds have left it too few healthy hands. The limit applies to settlements only; a structure that is not a settlement's keeps its builder however long it takes:

- **The builder leaves the map**, with whatever it was carrying. It is absorbed rather than destroyed, so watching players are not told of a force lost.
- **The structure and its settlement stay**, discontinued at the progress they reached and earning nothing that turn.
- **The owner is notified** that the settlers building the settlement have abandoned the work.

### Abandoning one that is unfinished

The player can abandon the construction from the builder's toolbar, after a confirmation. It is the first activity behind the general [Cancel Activity action](units/force-context-action-toolbar.md#the-cancel-activity-strategy-cd-18), and `SettlementConstructionActivity` holds its consequences:

- **The settlement row is deleted**, which frees its name. An unfinished settlement has no bank, territory or parent to undo.
- **The structure is soft-deleted as `Abandoned`**, which frees the tile's Primary slot while its history and sightings keep their foreign keys. A structure razed to make room for the settlement is not restored.
- **The builder is free again**, with the movement it has left, and is back on the needs-orders list. A camp's split-off builder stays its own force.
- **A builder that split off its founder the same turn loses its remaining movement.** Split Force costs a whole turn, and founding a camp only to abandon it would otherwise be a free way to split.

Players who watched are not told of a destruction: see [intelligence-and-sightings.md](intelligence-and-sightings.md#structures).

## Construction

A settlement goes up over the following turns rather than appearing finished. **How long it takes is not a property of the building** — it is a property of who builds it.

The `Structure` catalogue carries `BuildPointsRequired`, the work a kind takes. At the end of each of the owner's turns the `BuildingStructure` process works out the builder's figure, `BuildPointsPerTurn`, from the builder as it stands, stores it on the structure, and adds it to the structure's `BuildPointsProgress` until the total is met:

```
BuildPointsPerTurn = Power × HealthyCount × MIN(1, CampaignMovementRemaining / CampaignMovementPoints)
```

`Power` comes off the force's compiled template, copied there from its body — the same value the
battlefield movement derivation uses, and its only other consumer (see
[units/unit-movement.md](units/unit-movement.md)). Each term is a lever:

- **A stronger body builds faster.** The human body is Power 7.0.
- **More hands build faster**, and **only the healthy count**. The injured are carried, not put to work — as a settlement's sick do not work its fields.
- **A force that marched to the spot builds less** than one that was already standing there. The
  fraction is **capped at one whole turn**, because unspent movement carries over: without the cap a
  force opening its turn above its allowance would out-build a fresh one for no reason anybody designed.
  A force in movement debt contributes nothing.

### The calibration

**200 healthy humans on a full turn make 1,400 points.** Everything in the catalogue is anchored to
that:

| Kind | `BuildPointsRequired` | Anchored on |
| --- | --- | --- |
| Village | 1,200 | 100 healthy humans — the settlers a player starts with — full turn → **2 turns**, with 200 points to spare |
| Camp | 75 | 25 healthy humans — the smallest force allowed one — full turn → **1 turn**, even with just over half the movement spent |

The village's spare points are for hunger: builders eat before they build, so a party that loses a few people on the second turn still finishes on time.

Which makes a village cost:

| Force | Movement | Points/turn | Turns |
| --- | --- | --- | --- |
| 200 humans | full | 1,400 | 1 |
| 100 humans | full | 700 | 2 |
| 100 humans | half spent | 350, then 700 | 3 |
| 75 humans — the starting settlers after dropping off a camp | full | 525 | 3 |
| 75 humans | half spent | 262.5, then 525 | 3 |
| 60 humans — the minimum | full | 420 | 3 |
| 60 humans | half spent | 210, then 420 | 4 |

The **owner's** turns, not rounds: the process runs at the end of one player's turn and touches only that player's structures, so a player who has not taken a turn builds nothing. A village founded during turn 4 by 100 healthy humans on a full turn is at 58% when turn 4 ends, reaches 100% when turn 5 ends, and is **complete during turn 6** — a building finished at an end-of-turn is usable the turn after, so a build that needs part of a third turn costs the whole of it. That is why the turn figure the player is quoted rounds up.

A build whose work does not divide evenly into the rate — three turns of 33.33 — finishes on its last
turn rather than needing an extra one to close the rounding gap.

### The rate follows the builder

The rate is recalculated every turn, so it follows the builder: one that loses people to casualties or hunger builds slower. The movement fraction is what the builder ends the turn with. A builder never moves, so only the founding turn is reduced by the march to the spot, and every turn after it is a full one. Where a camp splits off a larger force, the rate is the **settlers who stayed**, not the column that marched on.

The turn count the player is quoted assumes exactly that: the current turn with the movement the builder has left, then full turns. `ConstructionRateCalculator.EstimateTurnsToComplete` works it out, both at founding and for the progress line the [force selection bar](units/force-selection-toolbar.md#building-progress) shows while the settlement goes up.

- **Nothing can reinforce a slow build.** Marching another force onto the tile does not help; a force on the tile adding its labour is a natural follow-up, not something the model does today.

A kind with `BuildPointsRequired` of 0 needs no building and is finished at the end of the turn it was
founded in: a marker that is planted rather than raised, which is how the totem pole is authored. Its
progress never moves off 0, so `CompletedOnTurnId` is what says it is up.

**Work is stored, not a percentage.** `StructureInstance.BuildPointsProgress` is on the same raw
Scale-1,000 as the two figures above, so a turn's advance is a plain addition and being finished is an
exact comparison: a build takes exactly the turns `CalculateTurnsToComplete` promised the player when
they founded it, and a part turn at the end is still a whole turn of waiting. The percentage the UI
draws is derived on the way out. The intelligence snapshots keep their own `CompletionPercent`, because
an observer sees roughly how far along a structure is rather than its build points.

Every advance goes through `IStructureLifecycleWriter`, which writes the `Progressed` or `Completed`
row alongside the change. That is what puts construction into the intelligence feed: a watching player's
known-structure marker follows the progress, and the completion is reported to them, while progress
alone raises no report. See
[intelligence-and-sightings.md](intelligence-and-sightings.md#structures).

Construction is otherwise free. Nothing is *spent* to raise a structure — the work is the only cost.
No structure carries an acquisition cost or an upkeep, and a settlement has no bank to draw one from until it is finished.

### An unfinished settlement is not yet a settlement

The settlement's row exists from the moment it is founded, and it is drawn on the map with its name, where it has one, from then on — a progress bar on the sprite is how an unfinished one is told apart from a finished one. Its name is taken from then on too. It does nothing else a settlement does until its structure is complete (`StructureInstance.CompletedOnTurnId`):

- It owns no territory, so it harvests nothing and feeds no force.
- It has no asset bank, so it is in no network and nothing can be credited to it or spent from it.
- It is no camp's parent, and a camp has no parent of its own.
- Its people count towards research as the force building it, not as a population segment.
- Double-clicking it does not open the Settlement Manager.

`BuildingStructure` changes all of that when the structure completes, in one transaction: it writes the territory, moves the builder in, and has `ISettlementCompletionService` create the bank, stand the tier's [storage building](buildings.md#the-catalogue) in it, choose a camp's parent, recompute the player's networks and bank the builder's cargo. If that fails, the turn's construction is rolled back and the turn reports the failure.

A query over settlements that must not see a building site uses `SettlementQueryExtensions.WhereComplete()`.

## What a player sees

A named settlement is drawn on the campaign map with its name beneath it, by `SettlementLabelOverlay`,
which draws over the whole grid rather than inside the tiles: a name is wider than the 50px tile its
settlement stands on, and the tiles clip their own contents. The name is shown to **anyone who can see
the tile**: a settlement cannot be concealed, so withholding its name would hide what the player can
plainly observe. No rule enforces this — the map read reports structures only on tiles an observer can
see, so being in the response is the permission. A camp has no name and so draws no label.

The *sighting report* raised when another player witnesses a founding names the kind rather than the
settlement — "Red Empire founded a village at (4, 1)". Threading the name through the sighting fold is
not done.

## Territory

A settlement owns the tiles around it. It starts with a **radius** of owned tiles, and after that
**growth is the mechanism and selection is the direction**: growing a tier grants a number of new
tiles, and the player chooses where they go rather than the radius simply enlarging.

The radius is a property of the **tier**, authored in `SettlementTierRules`: a camp owns the ground it
stands on, and a village that tile plus a **1-tile radius** — the eight neighbours, on the same
eight-way adjacency movement and enclosure use. The grown tiers have no authored radius yet, and a
tier without one takes its own tile alone rather than a guessed amount of ground.

The territory is written when construction finishes, by the `BuildingStructure` end-of-turn process.
It takes every tile in the radius it can, and passes over the rest:

| Tile in the radius | What happens |
| --- | --- |
| Unclaimed | Owned, through the settlement |
| Claimed, by anyone | Owned, and **every claim on it is extinguished** — the two never coexist |
| Mountain or water | Owned. Both are ordinary terrain for ownership ([tile-ownership.md](campaign-map/tile-ownership.md#water)) |
| Void | Skipped — nothing can ever own it |
| A rival's owned or occupied ground | Skipped. Ownership is exclusive and earned, so building beside a neighbour is not a conquest of them |

So a village hemmed in by a rival, a coastline or the map's edge simply gets a smaller territory,
rather than the founding being refused for a reason the player cannot read off the map.

A tile owned through a settlement carries that settlement, which is what lets Settlement-scoped
modifiers reach it (see [campaign-map/tiles.md](campaign-map/tiles.md#biome)). Conquering a
settlement's own tile transfers its whole territory at once; razing it abandons that territory
instead. The states, the transfer rules and the rebellion period are in
[campaign-map/tile-ownership.md](campaign-map/tile-ownership.md).

### Expansion order

The player chooses which of a settlement's territory tiles are worked, and in what order, on the Settlement Manager's Territory page. The order is stored per settlement in `settlement.SettlementExpansionTiles`, one row per tile, and is read and replaced through `GET` and `PUT /settlements/{id}/expansion-order`.

**Each row records who chose the tile**, as its `Selection`:

- **Player** — chosen by the player. Worked first, in the player's order, and never moved by the game.
- **Auto** — chosen by the game. Worked after the player's tiles, and chosen again every round.
- **Excluded** — never worked, even if workers are left spare. It has no order number.

A territory tile with no row is the game's to pick.

**The settlement's own tile is always 1, and always Player.** It is written as 1 when construction finishes, in the same transaction as the territory, and the read puts it first whether or not its row exists. It cannot be excluded.

**The `PUT` takes two lists of coordinates**: the player's tiles after the own tile, in order, and the Excluded tiles. It refuses the whole save if either list names the own tile, a tile outside the territory, a tile off the map or a tile twice, or if a tile is in both. A tile named in neither is left to the game: an Auto tile stays Auto, a Player tile becomes Auto after those, and an Excluded tile loses its row. That lasts until the next harvest, which picks all of them only on merit.

**On the page**, clicking a tile selects it and changes nothing else. A bar beside the grid shows and sets its selection: **Work this tile**, **Let the game choose** or **Don't use**. The player's tiles carry their numbers, Auto tiles a dashed ring and Excluded tiles a cross.

**The order is where the workers go.** The harvest fills the settlement's own tile and the Player tiles in order, each up to its labour requirement, then picks Auto tiles afresh when it has workers left — see "Labour" below.

**Each numbered tile carries a status**, written by every harvest from the workers it placed there: **Planned** with none, **Partially Harvested** with fewer than the tile's requirement, **Harvested** with the whole requirement. A new pick is Planned until the next harvest; a tile keeps its status wherever it is moved in the order. The status is shown, not read: what a tile yields follows its workers.

**The order never implies ownership.** A numbered tile the settlement has since lost is left out when the order is read, and the numbers close up; the next save rewrites the list without it. A captured settlement keeps its order, Excluded tiles included, which then belongs to whoever holds it.

## Harvest

A settlement draws food and materials off the tiles of its own territory, and banks what it draws. This is the only thing that credits an asset bank from the land, and it is what a settlement lives on.

### When it runs

At the **start of every Campaign Round**, before any player's turn, as the first process of the start-of-round pipeline. The pipeline is game-scoped rather than player-scoped, so one pass harvests for every settlement in the game, each against its own owner's values.

Gathering at the start of the round and eating at the end of it is the shape of a round: resources are gathered first, and units and populations are fed out of what was gathered.

The population eats out of the bank at the **end** of the round, not off the tiles, which is what makes the harvest the thing a settlement lives on — see "The meal" below. What the harvest leaves over grows the population — see "Growth" below.

### What is harvested

Every **managed** tile carrying this settlement in `CampaignMap.OwnedBySettlementId` — its own tile and whatever of its radius it was able to take — on which no Battle is being fought. A territory tile that is occupied is wild land and is not harvested, and a Disputed one is not harvested by anyone. So:

- A **camp** has a territory radius of 0, so it harvests the single tile it stands on.
- An **unfinished** settlement is not harvested for, and owns no tiles to harvest.

### The take

Territory is **managed land** — see [campaign-map/tile-yield.md](campaign-map/tile-yield.md#managed-and-wild-land): it gives its full yield every round and never depletes. The MapResource patches on it are a stock and do deplete — see "MapResources on the territory" below. Per tile and for each of the seven resources the settlement takes `yield to the owner × MIN(1, workers ÷ requirement)` — see "Labour" below. The yield is the biome's base with the owner's `PlayerYieldModifier` rows for that resource applied — `Base + Base × ΣPercent + ΣFlat` — plus the river bonus for the four foods ([campaign-map/tile-yield.md](campaign-map/tile-yield.md#rivers)). Nothing is written to the tile: not `Taken`, not `FedOnRound`.

A yield modifier, food or material, raises the harvest of every tile in step with its staffing.

#### Materials

**The material bases are what a people gets out before any technology.** A tile with Stone 2 yields 2 a round to a player with no modifiers, and 20 to one holding a +900% Stone modifier. Material grants are authored in `TechnologyYieldModifierGrant` beside the food ones and reach the player through the same reconcile; grants from several technologies sum.

A partly worked tile gives the same share of its materials as of its food, since one crew works the whole tile. A fractional take banks as a fraction.

Each maps to the generic asset of its kind, the same three the game's starting stock is denominated in:

| Biome value | Asset |
| --- | --- |
| Wood | `ConstructionMaterials.Wood.Logs.GenericLog` |
| Stone | `ConstructionMaterials.Stone.RawRock.GenericRock` |
| Bone | `RawMaterials.RawMaterials.Bone` |

A village banks the material yield of the tiles it works every round, indefinitely.

#### MapResources on the territory

A MapResource patch standing on a worked tile is harvested with it. Unlike the biome yield, a patch is a **stock**: what the settlement takes comes off the patch's own quantity, and the patch regrows at the end of the round by the rules in [campaign-map/map-resources.md](campaign-map/map-resources.md#renewable). The same crew works the tile and its patches, so a patch gives the tile's staffed fraction of its take; it needs no workers of its own.

**Which patches.** The same ones the owner could order a Force to take with Take Resources: discovered by the owner, researched where the type requires research, and with at least one yield the owner has switched on whose Asset a bank can hold. Only **renewable** patches worked by **Gather, Hunt, Fell or Fish** are harvested; a non-renewable patch, a stratified seam (Mine) and Capture are not. A Distribution such as Timber is harvested, though Take Resources cannot take one. A patch on a tile its type has no habitat for is skipped and logged.

**Two take modes.** A patch's **regrowth** is what it would grow this round at its current quantity, `MAX(MINIMUM_GROWTH, quantity × GrowthPercentage)`, counted even at its ceiling where regeneration grows nothing. Then:

- **Strip:** `MIN(quantity, (regrowth + stripRate × FirstWorkedQuantity) × MIN(1, workers ÷ requirement))`. On a fully staffed tile the patch runs down over a number of rounds that depends on its strip rate and growth rather than its size, then goes dormant and may die under the ordinary dormancy and reseed rules. This is the early game.
- **Sustainable:** `MIN(quantity, regrowth × MIN(1, workers ÷ requirement))`. The patch holds steady. This is managed land, unlocked by technology.

**`FirstWorkedQuantity`** is what the patch held when a settlement first worked it, a Distribution's being its total. It is recorded on the instance by the first harvest whose credit goes through, and stays fixed while the patch is worked: a neighbour spreading into the patch makes it last longer rather than strip faster, and a new owner inherits it. It is cleared when the patch is exhausted, so one that reseeds or is revived starts afresh.

The growth is that of the habitat covering the tile, without the owner's `PlayerMapResourceModifier`. **Every settlement strips today.** The mode is meant to be a settlement setting with a Player-wide default, which is still to be built; both rules exist in `SettlementPatchHarvestCalculator`.

**The strip rate** is per extraction method, raised by tools: `Base + Base × ΣPercent + ΣFlat`, floored at 0, from the owner's `PlayerExtractionModifier` rows. A modifier names one method, or none for every method; its flat part is in percentage points. Nothing grants extraction modifiers yet. The bases:

| Method | Base strip rate | Rounds to empty a fully staffed patch |
| --- | --- | --- |
| Gather | 12% of `FirstWorkedQuantity` | 7 to 8 |
| Hunt, Fish | 4.5% of `FirstWorkedQuantity` | About 20, or 14 for a fast grower such as game birds, since the regrowth is taken too |
| Fell | 2% of `FirstWorkedQuantity` | Nearly 50 |

Berries are an early windfall, most of which arrives within a first village's golden age. Hunting and fishing carry it for the medium term, and a forest is a long-term feature of the land.

**A short crew makes a patch last much longer.** It takes only its staffed share of the regrowth, while the patch regrows in full, so below a certain staffing the patch never runs out. A few workers can live off a herd that a full crew would hunt out.

A rate rather than a per-worker amount, because patches worked the same way differ in size by orders of magnitude. It is a share of what the patch first held rather than of its ceiling, because most patches start well below their ceiling and a share of that would empty a small one in a round or two.

**What it gives.** A single-quantity patch gives `take × amountPerUnit` of each yield switched on, and is charged the whole take: a yield switched off is extracted and lost. A Distribution's take is shared across its Assets in proportion to their amounts, each share floored to whole units, and it is charged only what the floors give, so a rare wood is only felled once its share reaches a whole unit. A take that covers everything left clears the patch, fractions included, so it can go dormant ([Extraction](campaign-map/map-resources.md#extraction)). The Assets are banked and recorded with the tile's yield, and the patch is charged only once the settlement's credit goes through.

**The yield bonus.** Technology can give a Player's settlements the chance of a better harvest from one MapResource. Without one, a harvest gives exactly what is described above. Each technology raises the maximum, and the bonuses add up: with ThrowingStick's 10 points, Game Birds give anywhere from 100% to 110% of the normal yield, every amount in between equally likely. Every round makes one roll per Player and MapResourceType, so all of a Player's Game Birds patches do equally well that round, and running the round again gives the same roll. The bonus raises every Asset the patch gives. It never changes what the patch is charged, so the patch lasts exactly as long, and a yield switched off still gives nothing. A Distribution gets no bonus, and neither does a Force taking or feeding from the patch.

The bonuses are the owner's `PlayerMapResourceModifier` rows for `MaximumYieldBonus`, each for one MapResourceType on one biome and geography or on all of them. They are derived from `technology.TechnologyMapResourceYieldGrant`. The arithmetic is in [PatchYieldBonusRules](../../AscendantEmpire.Application/Features/Settlements/Classes/PatchYieldBonusRules.cs).

**Forces on the same patch.** No rule of its own. The harvest runs at the start of the round, so a Force taking or feeding from the patch during the round gets what is left, and a Force that strips it lowers what regrows for the settlement next round.

With an example berry patch at its ceiling of 1,000 when first worked, and growth of 10%, stripping at 12% on a fully worked tile takes 220, 206, 192, 178, 164, 150, 137 and then the last 35: exhausted in the eighth round.

### Labour

**The workers are the healthy people of every status** — civilians, slaves, the interned and prisoners alike. The sick do not work. Effective labour is the sum over groups of `healthy × productivity`, where productivity comes from the ration the holder feeds the group (see [Rations](#rations)), rounded down once over the settlement rather than per group.

**Each tile has a labour requirement**: the workers it takes to work it fully. It comes from the biome's `CampaignBiome.LabourRequirement`, set by the database seed and not by the Biome editor, with the owner's `PlayerLabourModifier` rows applied in the same shape as the yield modifiers — `Base + Base × ΣPercent + ΣFlat` — a part-worker rounding up and the result floored at 1. Nothing grants labour modifiers yet; technology that lowers the requirement is still to be authored.

| Biome | Requirement |
| --- | --- |
| Desert, Ice | 20 |
| Coastal, Arid, Tundra | 30 |
| Grassland, Ocean | 40 |
| Woodland | 45 |
| Forest | 50 |
| Jungle | 60 |

**Workers fill tiles in expansion order**, own tile first, then the player's tiles, then the Auto ones, each up to its requirement before the next gets any. A tile with `W` workers yields `MIN(1, W ÷ requirement)` of its full yield, of every resource it offers: one crew works the whole tile. An occupied or Disputed Player tile keeps its place in the order but takes nobody, and its workers pass on. The game never picks such a tile as Auto.

**Auto-selection.** Workers left over once the own tile and every Player tile are full go to the best other tile of the territory that is not Excluded, then the next best, until they are placed or the territory runs out. Best is the most food per worker, priced in rations through the people's Food set, then the most materials per worker, then the lowest tile id. Per worker means the tile's full yield divided by its requirement, compared exactly, so rounding never makes a tie. A tile's patches count at their fully staffed strip take this round: food the people eat as rations, anything else as materials. A yield bonus counts at its average, half the maximum, so a lucky roll does not move workers.

**Auto tiles are picked again every round.** Last round's picks get no preference, so workers move when a technology improves another tile or a patch runs out. A partly used patch does not hold its workers; a player who wants it finished can make the tile theirs. The picks are written to `SettlementExpansionTiles` as Auto, numbered after the player's tiles, and replace every earlier Auto row, so a tile not picked again loses its row. Player and Excluded rows are never moved. Workers still left over after that are spare: each harvest writes their number to `Settlement.SpareWorkers`, and the Territory page says so when an Excluded tile could have employed them.

The allocator is `SettlementWorkAllocation`; `SettlementHarvestCalculator` applies the staffed fraction.

### Details

- **The owner is the Structure's owner** — `StructureInstance.OwnedByPlayerId`, which is where a settlement's ownership lives and what a conquest moves. A captured settlement therefore harvests against its new owner's values from the round after it changes hands, which in practice means its materials at the new owner's yield.
- **Rounding goes against the settlement**, in thousandths, the same way the tile's own arithmetic rounds against the tile.
- **Water in a territory harvests normally.** A tile is harvested for whatever its biome has a base value for, so an owned coastal tile gives its Fish and no rule is needed to tell land from water. How much Fish depends on the owner's technologies, and an ocean tile gives none before Outrigger Canoe: see [Fishing the sea](campaign-map/tile-yield.md#fishing-the-sea).

### Where it lands

Through `IAssetBankCreditService`, as a credit arriving at the settlement, which is the one path anything is credited by. So the stock spreads across the settlement's **network** rather than into its own bank alone, favouring the emptiest banks, and is bounded by each receiving settlement's own storage capacity. A camp's harvest can therefore come to rest in the village it is attached to.

**What does not fit is wasted.** A credit meeting a full network reports the remainder as unplaced and writes nothing for it; the harvest records that figure as lost and lets the round continue, because a store overflowing is an ordinary consequence of a small settlement on rich ground rather than a reason to refuse a round.

### What the player sees of the harvest

The Settlement Manager's **Stockpile page** graphs what the settlement's harvest put into store each round, one line per asset, from `GET /settlements/{settlementId}/asset-inputs`. A pane beside the graph lists every asset stored over those rounds alphabetically, and clicking one turns its line on or off. The five with the largest totals start on, and **Select None** turns every line off.

- It covers the latest 20 rounds, the current one included, and starts no earlier than the round the settlement was founded or the game's first [recorded round](asset-banks.md#records-per-round). A round with nothing stored is zero.
- The harvest counts wherever in the network it was banked, less what was lost for want of storage.
- Only the harvest counts. A camp's harvest is on the camp's graph, not its parent's. Camp deliveries, forces' deposits and captured stock are on neither, because they are not recorded per round.
- A captured settlement shows only what it has harvested for the player holding it now.

### A worked example

A village of 100 healthy people on nine grassland tiles — Forage 40, Hunt 10, Wood, Stone and Bone 4 each, 40 workers to work one fully — whose owner has no modifiers, with one unit of any food feeding one person for a round. The first two tiles in the order take 40 workers each and the third the last 20; the other six are Planned.

| | Tiles 1 and 2 (40 workers) | Tile 3 (20 workers) | In all |
| --- | --- | --- | --- |
| Forage harvested | 40 each | 20 | 100 |
| Hunt harvested | 10 each | 5 | 25 |
| Food the population eats | | | 100 |
| **Food left over** | | | **25** |
| Wood, Stone and Bone harvested | 4 each | 2 each | 10 each |

The tile toolbar shows the full Forage 40, Hunt 10 on each of those tiles; the third is Partially Harvested and gives half of it.

### Own Forces on territory

A settlement's own Forces standing on its territory eat from its bank, then its network, then their own loads — not from the tile — see [campaign-map/tile-yield.md](campaign-map/tile-yield.md#feeding-a-force). The harvest and those Forces therefore never compete for a tile.

### The meal

At the **end of every Campaign Round** (`FeedSettlements`, after the borders are settled and before the asset totals are recorded), everyone in every finished settlement eats: healthy and sick, every status. What one person eats is the standard human body's food requirement — the seeded `human-food` set at the body's per-person quantity — so a settlement's people and a Force of the same people eat alike. Each group eats that times its ration, and a group fed its ration in full has gone short of nothing.

The meal is drawn from the settlement's own bank and then its network, levelled across the set's Assets in rations, and recorded as the holder's usage for the round. Only what neither can cover is a shortfall: it makes people sick and then kills them, on the same footing as an underfed Force, with each group losing in proportion to its headcount. A group left with nobody is deleted.

**A settlement does not eat in the round it is completed**, whatever its tier. Its people were already fed that round as the Force that built it, and its first harvest is not until the next round. It draws nothing from its bank or network, and nobody starves or is born, including where the builders went short, since they have already taken those losses. Its bank still feeds other settlements on its network as usual, and it eats as normal from the next round.

### Growth

Straight after the meal, in the same process, every settlement **fed in full** grows on its own surplus. A settlement that went short by any amount does not grow that round, so it never starves and grows in the same step.

**The surplus is a flow, not the stock**: this round's food produced by the settlement, from the round records and priced in rations through the people's Food set, less the meal it has just eaten or less a full meal where that is more, so a short ration never buys children and a generous one still costs them. What was lost for want of storage counts, and so does a harvest recorded for the owner it had before a conquest this round; anything outside the Food set does not. The surplus is a signal only: growth withdraws nothing from the bank, and the new people's own meals from the next round are the cost. A zero or negative surplus grows nobody, and shrinking happens only through starvation.

**New people** = `MIN(⌊surplus ÷ FOOD_PER_NEW_PERSON⌋, MAX(1, ⌊eligibleHealthy × MAX_GROWTH_RATE⌋))`, with 10 rations a person and a growth rate of 3%. The cap's floor of 1 lets a small settlement grow; the food still binds, so less than a whole person's surplus grows nobody. Every status but prisoners of war can grow, and only the healthy count towards the cap.

**The new people are shared across the groups that can grow by healthy headcount**, rounded down per group, the remainder to the largest group. Each group's share is then cut by its ration's fertility, rounded down; children cut away are simply not born. They are born healthy and take their parents' status and nationality. Civilians join their own row. A subjugated group's children join the row of the same status and nationality under control from this round, so they serve the full term before any conversion; a group captured this round shares that row.

In the worked example above, the village's surplus of 175 rations would buy 17 people, but the cap allows 3, so the village grows to 103. The arithmetic is `SettlementGrowthCalculator`.

#### Golden age

A player's **first completed village** starts a golden age of **10 rounds**. It happens once per player per game and never restarts, even if that village is lost and another founded. Camps do not count. The first of the ten is the round after the village completes, because a settlement has no meal on the round it completes.

- **More births.** The growth cap is 6% rather than 3% in every settlement the player holds. Births still need the surplus food, and the cap runs its course even if the first village is lost.
- **People joining.** 5 healthy people join the first village at the end of each round, provided it was fed in full, the same test growth and healing use. A round that falls short is lost, not carried over. They join the player's own civilians, as a new group if the village has none. They come after the births and the healing, so they add to neither that round, and first eat and work in the next.
- **Only while the player holds the village.** Nobody joins a village that is razed or in another player's hands. If its player retakes it, the joining resumes for whatever is left of the ten rounds; the last round does not move.

`SettlementCompletionService` records the first village as a `PlayerMilestone` row holding the round it completed and which village it is, and `GoldenAge` works out from that round whether a given round is covered, so nothing counts down. Of two villages completing together, the one founded first (the lowest id) is the first. A player who already founded and completed a village, standing or lost, before milestones were recorded has no row and gets no golden age.

#### What the player sees of it

In the golden age's first round the Notifications panel tells the player, among the domestic news, that it has begun: it names the first village, says newcomers are on their way while the village is well fed, and that more children will be born in all their settlements. `SettlementCompletionService` writes that notification (`GoldenAgeBegun`) with the milestone, so it appears once. Nothing announces the end.

The Settlement Manager's **Population page** lists the settlement's latest 10 recorded rounds, newest first, with births and arrivals in separate columns so it is clear where new people came from. It does not say that a golden age is running or how long is left. `FeedSettlements` writes one `SettlementPopulationChange` row per settlement per round for every settlement that had a meal, zeros included, and `GET /settlements/{settlementId}/population` reads them for the player who holds the settlement.

### Healing

After growth, in the same process, every settlement **fed in full** heals 5% of the sick in each of its groups, rounded up per group, so a group with any sick always recovers at least one. It is the rate a Force heals at in its own settlement — see [Healing without medical supplies](units/unit-support-and-supply.md#healing-without-medical-supplies). Those who recover count as healthy towards growth from the next round. A settlement that went short by any amount heals nobody, and neither does one completed this round, since it has no meal.

### Rations

A player sets, on the Domestic Advisor's Edicts page, the share of its food requirement each group is fed: their Forces, their Civilians, and each subjugated status and nationality they hold. A ration belongs to the holder — the bank's player — and covers every round's row of that status and nationality. No setting means a full ration. Rations are stored in `PlayerPopulationRation` and, for Forces, `PlayerEdicts`.

A ration scales what the group eats, how much it works and how many children it has. The tables are `RationEffects`, starting values to tune:

| Ration | Productivity | Fertility |
| --- | --- | --- |
| ×0.25 | 0.4 | 0 |
| ×0.5 | 0.7 | 0.25 |
| ×0.75 | 0.9 | 0.6 |
| ×1 | 1.0 | 1.0 |
| ×1.25 | 1.05 | 1.0 |

A Force's ration scales only what it eats. Sickness and discontent from a short ration are RS-75.

### Not part of this model

- **Every settlement strips its patches.** The setting that switches a settlement, or a Player by default, to the sustainable take is not built.
- **Occupation is not written yet.** Nothing sets `OccupiedByPlayerId` in play, so a hostile Force on a territory tile does not yet stop the harvest; a Force on another Player's managed tile feeds as on wild land meanwhile.
- **Waste is not shown per settlement.** What each settlement lost for want of storage is recorded each round — see [Records per round](asset-banks.md#records-per-round) — but its Stockpile page leaves it out.

## Asset banks

> **Partly built.** `AssetBank` and `AssetBankBalance` are mapped, in the `assets` schema and keyed on the player. Finishing a settlement of any tier creates its bank, holding only what its builder was carrying; the harvest credits it and an expense can be drawn from it. The only connection built is a camp sharing its parent's network, so the transport links below are still the design.

The full rules are [asset-banks.md](asset-banks.md). What matters here is the shape:

- An **Asset Bank** is one settlement's store of assets, owned by a player. `AssetBank.SettlementId` is
  unique, so a settlement has **exactly one** bank — a schema rule rather than one a service has to
  remember to check — and it keeps that bank for its whole life.
- Banks carrying the same `NetworkKey` form a **network**, and a settlement can draw on every bank in
  its own. Two of a player's settlements joined by a transport link share a key, as do coastal
  settlements within a per-player sea range. Connections count only between a player's **own**
  settlements, so a road running through a neighbour's village connects nothing.
- A settlement connected to nothing is its own network of one, banking normally.
- Connecting and disconnecting — a road built, a road pillaged, a river dammed — are **re-keys**. No
  balance moves and no bank is created or deleted, so a settlement cut off keeps everything it was
  holding and only loses its reach.
- An expense incurred **at a settlement** — a build order, an upkeep charge — drains that settlement's
  own bank first and takes the remainder from the rest of its network, levelled across those banks. It is
  refused only where the network between them does not hold enough, and nothing is moved or topped up, so
  the settlement that paid stays depleted until production re-levels it.
- An **Empire-wide** expense — a technology cost, an export — belongs to no settlement. It is met across
  every bank the player owns, spread by levelling so the fullest banks pay and a small one keeps the stock
  its own construction needs, and it carries no transport cost. See
  [asset-banks.md](asset-banks.md#drawing-down-an-asset).

> There is deliberately no network table standing for a set of banks that share. Sharing *is* the key,
> so a row standing for a relationship that lasts only as long as the connection does would outlive what
> it describes. Keeping a settlement's stock with the settlement is also what per-settlement capacity
> needs: a cap has a row to bind to, and a deposit has rows to spread across.

Not everything a player holds lives in a bank. `Asset.StorageScope` says where a figure comes from:
most assets are `SettlementBank`, the two experience points are held per player for the whole game, the people a player holds are `PopulationBank` — population segments in its banks rather than balance rows — and the remaining population figures are `Derived`: our own people held by others from those players' segments, and the armed services from the force rosters.

## Recruiting

A finished village or larger recruits Units from the Settlement Manager's Forces page, through `POST /settlements/{id}/commands`. They are always recruited as a **Command**, even when there is only one. The Command appears on the settlement's own tile, its Units take the settlement as their home (`UnitInstance.HomeSettlementId`), and it cannot move until the player's next turn.

- **What can be recruited**: any Unit Template the player has unlocked or designed.
- **At what size**: an unled Unit in multiples of its organisation's base size, up to its maximum; a commissioned one at any whole number of its smallest formation. One whose smallest formation is larger than its officer may lead (the rank's `MaxSoldiers`) cannot be recruited.
- **How many troops**: no more than [the Command's troop limit](units/military-organisation.md#a-commands-troop-limit), which the player's highest officer rank sets. It covers the whole Command together. Settlers don't count towards it, so they can join a full Command.
- **How many Unit Types**: only one that needs officers, until the player has a second officer rank in use, because [an officer of the lowest rank leads one Unit Type](units/military-organisation.md#officer). Each other type is recruited as a Command of its own. Settlers and scouts can join either way.
- **Ships** can only be recruited where they could sail away: with water beside the settlement, or on a Large river.
- **A camp** cannot recruit.
- **A Battle under way** on the settlement's tile stops recruiting, because a Unit cannot yet join one.
- **A spotted enemy** on the settlement's tile stops recruiting too. An enemy the player has not spotted does not, since refusing would give it away.

The request lists the Units the Command is to hold. If any is refused, none is recruited. Unled Units may join, but every Unit must share a movement domain: land, sea, air or orbit. Water and BelowWater both count as sea here, so a fleet may include submarines. The response gives the name the new Force is shown by.

The dialog has one **Recruit** button. It recruits the selected Unit, or the Units added to the Command once there are any, leaving out one that is only selected. The size is typed in a textbox or picked with the slider beside it. The textbox takes any size that fits in what is left of the troop limit, so its maximum shrinks as Units are added, and it rounds a typed number down to a legal size, warning as the player types when the size will differ. When the limit is open-ended, its maximum is the limit of the highest rank that has one. The slider covers the same sizes but stops at 2,000 troops, so that small Forces stay easy to pick. The dialog shows the Command's troops against its limit and how many don't count, and says why when a Unit no longer fits or cannot join.

Its Hierarchy section draws the Command as a tree. Each officer has a box above the troops they lead, with the commander at the top. A Unit shared between officers appears under each of them, with that officer's part of it. Unled Units are directly under the commander, and troops with no officer at all stand side by side with no box above them.

> Recruiting is free: it takes neither people nor stockpile from the settlement, needs no officers, and has no limit per turn. No game rule limits how many Units a Command has, though one request may recruit at most 100.

## Buildings

Buildings are constructed within a settlement and provide outputs or capabilities. The full design —
the catalogue, how one is unlocked and where it may be built, what it costs, how it goes up, and what
its effects are — is [buildings.md](buildings.md). What follows is the distinction the rest of this
document depends on, and the catalogue content authored so far.

**Building, structure, infrastructure are three different things, and the words are not
interchangeable.** A **building** is inside a settlement, and is what grants it capabilities — an
output each turn, a storage class it can keep, a unit design or component unlocked, a specialist
employable, technology or culture points. A **structure** is on a campaign map tile: the object with
artwork, a tile slot, a sight range and build points, which is also what stands on a settlement's own
tile to draw it. **Infrastructure** is the structures built on the tiles surrounding a settlement, and
is linked back to the settlement that raised it.

| Building | Acquisition Cost | Upkeep | Requires | Provides | Description |
| --- | --- | --- | --- | --- | --- |
| Meeting Place | | | Built in: Camp | 10 units of craft materials per turn | Where the tribe gathers, and consequently where they output craft. |
| Storage Pit | | | Built in: Camp | 2,000 general storage | Where a camp keeps its food and materials. Given to every camp when it completes. Its storage is not read yet: capacity comes from the tier. |
| Village Centre | | | Built in: Village | 50,000 general storage | Where the village gathers and stores its goods. Given to every village when it completes. Its storage is not read yet: capacity comes from the tier. |

> Infrastructure built on tiles *outside* a settlement is linked to the settlement in which it was
> created. See [campaign-map/infrastructure.md](campaign-map/infrastructure.md).
