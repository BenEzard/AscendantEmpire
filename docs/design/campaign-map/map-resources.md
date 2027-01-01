# MapResources

Part of the [Campaign Map](README.md) design.

A **MapResource** is something on a map tile that can be extracted: a berry patch, a herd of deer, a
coal seam, a forest's mix of woods. When extracted, it gives up **one or more Assets** (e.g. a
Berry gives `forage`; a Deer gives `medium_game` and `pelt`). Extracted Assets are held in an Asset
Bank (see [production-and-assets.md](../production-and-assets.md) and
[assets-data-model.md](../assets-data-model.md)).

> **Naming.** Always write **MapResource** (and `MapResourceType`) for the thing on the tile, never
> "Asset". An Asset is what extracting one *yields*: the two sit either side of extraction, and a
> MapResourceType can yield several Assets at once.

MapResources appear on a `CampaignMapTile`.

How animals in particular are modelled (which animal goes on the map, the meats they share, and how a Player comes to keep them) is in [animals.md](animals.md).

> **Later: battle maps.** MapResources may also appear on battle maps (e.g. a berry patch or a stand
> of ebony on specific battle tiles). If we do this, battle map tiles will need a lot more work: they
> would have to carry their own MapResources, stay consistent with the campaign tile's MapResources,
> and interact with the battle map TERRAIN actions (clear forest, despoil forest) in
> [battle-map/battle-maps.md](../battle-map/battle-maps.md).

## MapResourceTypes

A `MapResourceType` (e.g. Berry, Deer, Horse, Coal Seam, Timber) defines how its instances
behave. Its kinds are set by flags:

| Flag | Meaning |
| --- | --- |
| `Renewable` (bool) | Grows every round, and may spread. See [Renewable](#renewable). |
| `Stratified` (bool) | Not renewable. Held in layers, reached in order. See [Stratified](#stratified). |
| `Distribution` (bool) | Renewable, holds several Assets in set amounts, never spreads. See [Distribution](#distribution). |

- `Renewable` and `Stratified` are **mutually exclusive**, enforced by the MapResourceType validator.
- A `Distribution` must also be `Renewable`, and must not spread (no `SpreadLikelihood`).
- **Water or land.** A separate flag, `IsWaterResource`, says where the type lives. It is not a kind: it
  says nothing about how instances grow or are held, only which habitats may be authored. A water type's
  habitats may name only water Biomes and water Geographies, and a land type's only land ones. A habitat
  that names **no Geography** is allowed either way, since Any is a legitimate habitat. The Type Manager's
  Habitats page narrows both of its lists by the flag, and `PutMapResourceCatalogueHandler` enforces the
  same rule on both the Biomes and the Geographies a habitat names — which of them are water is catalogue
  state the validator cannot see.
- The rule constrains what a habitat may **name**, not where an instance may **land**. A tile is water when
  *either* of its axes is water, so a water Geography painted inside a land Biome is a water tile that a land
  type's Any-Geography habitat still covers. See [Outstanding decisions](#outstanding-decisions).
- **Icon.** Most MapResourceTypes show an icon on the tile. Some, such as a Distribution of wood in a
  forest, have none: the biome already says "forest".
- **Yield.** Every MapResourceType gives up **one or more Assets**. It lists the Assets, and
  how much of each, that one unit extracted gives: a Berry gives one (`forage`); a Deer gives two
  (`medium_game` and `pelt`). A Distribution is different: it holds a separate amount of each of its
  Assets, and extracting it gives some of each (see [Distribution](#distribution)).
- **Only naturally occurring Assets can be yielded.** An Asset carries `IsNaturallyOccurring`, set
  on what the world produces by itself — timber, raw rock, bone, hides, the gathered and quarried
  raw materials. The Type Manager's yield, scenario and layer pickers offer only those, so nothing
  can author a tile that gives up an Oak Plank or a sword. See
  [assets-data-model.md](../assets-data-model.md).
- **Extraction method.** Each MapResourceType has one: e.g. Gather, Hunt, Fell, Mine, Fish, or **Capture** (horses), which succeeds with a `CaptureLikelihood`. Extracting always reduces the quantity on the tile.
- **Research first (some MapResourceTypes).** A MapResourceType may require research before it can be extracted (`RequiresResearchToExtract`). It is researched when the Player discovers a technology that grants the type (see [technology.md](../technology.md#catalogue)), which can be before they have ever seen one. Until then a discovered patch is visible but gives that Player nothing: no Settlement harvests it, and no Force takes it or feeds from it. Its tooltip names the technology it needs. Other types can be extracted as soon as they are discovered.
- **Each yielded Asset can be switched on and off.** Each Asset in a MapResourceType's yield
  can be switched on and off per Player by game mechanics (e.g. a tech). Extracting gives only the
  Assets that are switched on for that Player; the quantity on the tile still goes down by the
  full amount extracted. For example, once Deer is researched a Deer gives `medium_game` straight
  away, but gives `pelt` only after the Player unlocks the hide-working tech. Until then, the hides
  of deer taken are lost. This does not apply to a Distribution: all of its Assets are always
  given.

> In a Player's territory a renewable patch worked by Gather, Hunt, Fell or Fish is extracted by the Settlement working the tile, with no improvement — see [Harvested by a Settlement](#harvested-by-a-settlement). Extraction by improvements, and of stratified seams, is out of scope here.

## What consumes a MapResource

Three things do. A Force **feeds** from a food patch it is standing on at the end of its turn, which happens to it; a Player can order a Force to **take** a patch into its cargo, which they choose; and a Settlement **harvests** the patches on the territory tiles it works at the start of every round. All three lower the instance's own amount, floored at 0, and none touches the tile's `Taken`.

## Harvested by a Settlement

A Settlement working a territory tile takes from the renewable patches on it as part of its harvest, through the same gates as taking a patch into cargo (discovery, locks, research and yield switches), and Distributions included. A patch gives its **regrowth** — what it would grow this round at its current quantity — plus, while the Settlement is **stripping**, a share of what it held when a Settlement first worked it (`FirstWorkedQuantity`, cleared when the patch is exhausted) set by the owner's strip rate for the type's extraction method, all at the tile's staffed fraction and capped at what the patch holds. A stripped patch runs down over several rounds and then goes dormant under [Exhaustion and survival](#exhaustion-and-survival); a **sustainable** take is the regrowth alone and holds the patch steady. Every Settlement strips until the setting that switches it exists. The rules, the rates and the `PlayerExtractionModifier` that tools raise them through are in [settlements.md](../settlements.md#mapresources-on-the-territory).

## Feeding from a patch

In unowned or enemy land a Force feeds from a food MapResource standing on the tile it ends its turn
on — it is the `[Additional Assets]` term in the total-asset formula in [tiles.md](tiles.md).

A patch is food when its Asset is a member of the food **supply set** the Force's body requires, and it is drawn on alongside the tile's own Forage, Hunt and Fish. What it is worth is its Asset amount (its quantity times the yield's amount per unit) divided by what that set prices the Asset at. See [tile-yield.md](tile-yield.md) for the feed and the pricing.

An instance holding its amount in child rows — a Distribution or a stratified type — is skipped
rather than read as a patch stripped bare, and a yield the Player has not switched on contributes
nothing. Eating a patch lowers its own `Quantity`, floored at 0; it never touches the tile's `Taken`,
which measures the biome's rate rather than a stock.

A patch whose type requires research feeds only the Forces of a Player who has done it. A patch is **not** gated on discovery: a Force camped on one it can use eats whether or not the Player has surveyed it. What the Player is *told* a tile feeds is gated on discovery as well, and on their estimate rather than the true quantity, so the toolbar can read lower than the tile really feeds — see [support-indicator.md](support-indicator.md#what-the-toolbars-figure-means).

The end of each round grows an eaten patch back, as [End of round order](#end-of-round-order) describes. The [support indicator](support-indicator.md)'s forecast does not model that regrowth, so it forecasts a patch as a stock that only ever falls.

## Taking a patch into cargo

A Player can order the Forces standing on a tile to load what its MapResources yield into their cargo, as a context action on the toolbar — see [the Manage Cargo strategy](../units/force-context-action-toolbar.md#the-manage-cargo-strategy-f-34) for the arithmetic and the gates. The plan is written in **Assets** rather than in patches, and each Asset is charged against the instance that yields it, so a quantity comes off every instance the plan drew on and the Assets go into each Force's own Asset Bank, where they are excluded from every Empire-wide total until deposited ([asset-banks.md](../asset-banks.md#force-cargo)).

Taking differs from feeding in the ways the Player's involvement implies:

- it is **gated on discovery**, because a Player cannot order a Force to work a patch they do not know is there. Feeding is not. Both need the research a type requires;
- a yield switched off is **dropped**, and an instance whose every yield is off is not takeable at all,
  since loading it would strip the tile and hand the Force nothing;
- a yield the Player leaves out of the plan is dropped the same way, since the units are charged for the Asset that was asked for and whatever else they held is not extracted;
- it covers **any** MapResource, not only food — anything whose Asset a bank can hold.

The way back is dropping: an Asset a Force puts down that its Player's settlement network does not take goes back into the first MapResource on the tile, in slot order, whose type's only catalogue yield is that Asset, at that yield's rate. A multi-yield patch never takes a drop back, even when the dropping Player's switches leave only one of its yields on, and neither does one with no `Quantity` of its own; what is not returned lies on the tile as a pile (see [the Manage Cargo strategy](../units/force-context-action-toolbar.md#the-manage-cargo-strategy-f-34)).

Like feeding, it reads an instance's own `Quantity`, so a Distribution or a stratified type is not
takeable: both keep their amounts in child rows, and the paths that work them are their own
([Extraction](#extraction) for a Distribution).

## Placement on tiles

A tile holds **at most 2** MapResources.

Where a MapResourceType can exist, and its values there, are held **per MapResourceType, Biome and
Geography** (Geography nullable, meaning any Geography in that Biome; a row with a Geography wins
over one without):

| Value | Meaning |
| --- | --- |
| `InitialQuantity` range | The min and max quantity an instance is rolled with at game creation. |
| `MaximumQuantity` | The ceiling a renewable instance grows to. |
| `GrowthPercentage` | The share of its current quantity a renewable instance grows each round. |
| `SpreadLikelihood` | The chance each round that an instance at its ceiling spreads. |
| `SpreadLimit` range | The min and max `SpreadLimit` an instance is created with. |

**No row means non-compatible**: the MapResourceType cannot exist on that tile, and cannot spread
onto it. Berries have no Desert row and no water Geography rows, so they never grow there.

### Placing MapResources in the map editor

MapResources are placed on a gallery map's tiles in the map editor, which lists MapResourceTypes grouped by **MapResourceCategory** (Food, Metals, Wood...). In play, a category is read only for modifiers to [discovery likelihood](#the-roll).

To place one, choose it from the MapResources palette's dropdown and click a tile. It takes the
tile's first free slot, and a dialog opens to set its starting quantity or pin a Distribution
scenario (either left empty is decided per game), or to delete it. A tile is refused when the type
has no habitat for its Biome and Geography, when it already holds that type, or when both slots are
taken. Clicking a tile that already holds the chosen type opens its dialog instead.

The categories and types themselves are edited in the editor's **MapResource Type Manager** (the MapResources palette button). A type's and a category's code is its fixed key once saved. Deleting a type is refused while any map places it, any game uses it or any technology's grant names it. Deleting a category is refused while it has types, or while a technology's grant or a Player's modifier names it. The database seed creates the categories only: a type's Assets must exist first.

**Timber is pre-assigned.** Generating a map gives every Forest, Jungle and Woodland tile a Timber
placement, in the tile's first free slot, with no quantity and no pinned scenario. The editor's Biome
brush keeps that in step: painting a tile one of those Biomes adds the placement, and painting it out of
Timber's habitat removes it again — unless the author pinned a scenario or set a quantity on it, in which
case the tile's Biome is left unchanged and the editor is told which tiles held out. A tile whose two
slots are already taken by other MapResources gains no Timber. Which Biomes count is read from Timber's
habitats rather than named in code, so a habitat added in the MapResource Type Manager takes effect with
no code change.

**Placements travel with an exported map**, naming their type by code and their pinned scenario by number, so they survive a catalogue with different ids. An import skips a placement the importing catalogue cannot hold (a type or scenario it lacks, or no habitat for the tile) and lists it as a warning when the import completes. Push Out leaves placements alone: a game owns its instances once created, so changing the map's placements never reaches ongoing games.

Each game created from the map starts with an instance of every placement. Its starting quantity is
the one the editor set, if any; otherwise it is rolled from the `InitialQuantity` range when the game
is created. A Distribution instead starts at its scenario's amounts (the editor may pin a scenario,
otherwise one is picked as below), and a stratified MapResource's layers are always rolled.

A placement the catalogue can no longer honour is skipped rather than failing the game's creation,
and logged as a warning naming the type: a tile repainted to a Biome the type has no habitat for, a
Distribution whose tile's Biome carries no scenario weight, a pinned scenario belonging to another
type, a stratified type with no layers, or a single-quantity type whose habitat names no
`InitialQuantity` range on a placement the editor set no quantity on. The first two are a map to
repair; the rest are a catalogue the type's own validator should have refused.

### Player modifiers

On an **owned** tile (within a Player's territory), the **owner's** modifiers raise these values, representing good management (e.g. from tech advances, different for each MapResourceType). Unowned tiles use the table's values, whoever is on them. Biome yields differ: there each Player's own modifiers apply on any tile — see [tile-yield.md](tile-yield.md#the-yield).

Modifiers are held in their own table, in the same shape as `game.PlayerYieldModifier`: one row per Player, source, MapResourceType or MapResourceCategory (exactly one of the two), value changed (`MaximumQuantity`, `GrowthPercentage`, `SpreadLikelihood`, the `EstimationFuzzyFactor` and discovery likelihood of [Discovery](#discovery), and `MaximumYieldBonus`), Biome (nullable, meaning every Biome) and **Geography (nullable, meaning every Geography)**, each with a `FlatValue` and a `PercentValue`. As with sustenance, a Player's values are always derived from the modifiers they currently hold. For a value that is itself a percentage, `FlatValue` is in percentage points. Only discovery likelihood reads a modifier to a category.

`MaximumYieldBonus` is the most a Settlement's harvest can give above the normal yield. It has no base in the catalogue, so it is always 0 without a modifier, and its modifiers carry a `FlatValue` only. Technologies grant it, and the harvest is the only thing that reads it — see "The yield bonus" in [settlements.md](../settlements.md#mapresources-on-the-territory).

> Note: `game.PlayerYieldModifier` has no Geography today. Adding a nullable Geography to it would let yield modifiers target e.g. Hilly Forest; that would be a change to [tiles.md](tiles.md).

## Instances

A MapResource on a tile is an **instance** of its MapResourceType. It stores an absolute
`Quantity`, which is **Player-neutral**: every Player extracts from the same amount. (Unlike
sustenance, which stores `Taken` because each Player's value for it differs.)

Amounts are in thousandths, as elsewhere on the campaign map.

## Renewable

### Growth

At the end of every round, each renewable instance with a `Quantity` above `0` and below its `MaximumQuantity` grows:

```
Quantity = MIN(MaximumQuantity, Quantity + MAX(MINIMUM_GROWTH, Quantity × GrowthPercentage))
```

- Growth is a share of the **current** quantity, so a small patch grows slowly and a large one
  quickly.
- `MINIMUM_GROWTH` is a static amount, the same for every MapResourceType, so a small quantity does
  not stall on rounding.
- An instance at `0` does not grow. See [Exhaustion and survival](#exhaustion-and-survival).

### Spread

An instance at or above its `MaximumQuantity` with a `SpreadLimit` above `0` rolls its `SpreadLikelihood` each round (e.g. Berry 10%). If it spreads, one of the **8 adjacent tiles** is picked at random. Depending on that tile:

| Target tile | Result | Uses up a spread |
| --- | --- | --- |
| Non-compatible (no row for its Biome/Geography, void, or off an unwrapped map edge) | No spread | No |
| Has the same MapResource, at or above its ceiling | No spread | No |
| Has the same MapResource, below its ceiling | Grows by its own `GrowthPercentage` again (it may grow more than once a round: once for itself, and again for each neighbour that spreads into it) | Yes |
| Has the same MapResource, exhausted (dormant) | Revived, as for a new instance | Yes |
| Has no MapResource of the same type, and a free slot | A new instance is created in the first free slot | Yes |
| Has no MapResource of the same type, and both slots taken | No spread | No |

A MapResource of another type blocks a spread only by taking a slot: a tile holding one other MapResource still has a slot free to be spread into.

A **new or revived** instance starts at `GrowthPercentage × Quantity` of the spreading instance
(capped at the target tile's `MaximumQuantity`).

Picking from all 8 directions, including blocked ones, means a patch with fewer compatible neighbours
(e.g. on a coast) spreads less often. This is intended.

### SpreadLimit

Each instance has a `SpreadLimit` (int), to stop spread going on forever.

- An instance created at game creation gets a random `SpreadLimit` from its habitat's range.
- Each spread that **uses up a spread** (see the table above) decrements the spreading instance's
  `SpreadLimit`.
- A new or revived instance gets the spreading instance's `SpreadLimit` **after** the decrement, so
  each generation can spread less than the one before.

### Exhaustion and survival

An exhausted renewable instance (`Quantity` of `0`) is not removed straight away. It becomes
**dormant**, and each round it has a chance to come back, until it is gone for good:

| Value (per MapResourceType) | Meaning |
| --- | --- |
| `SurvivalRounds` (int) | How many rounds a dormant instance survives, e.g. 5. `0` is deleted on exhaustion, never dormant. |
| `ReseedLikelihood` (decimal) | The chance each dormant round that it comes back. |

- The round an instance is found at `0` only marks it dormant (`DormantSinceRound`). It first rolls the following round.
- If a roll succeeds, the instance comes back at `GrowthPercentage × MaximumQuantity` and grows as
  normal.
- If it fails for `SurvivalRounds` rounds, the instance is **deleted permanently**, with every Player's discovery of it. A Player who last saw it standing keeps it on their map until they see the tile again (see [What a discovered MapResource shows](#what-a-discovered-mapresource-shows)).
- A Distribution never reseeds: every one of its Assets is at `0`, so there is nothing for a reseed to be shared between. It is dormant until it is deleted.
- At `SurvivalRounds` of `0` the instance is deleted the moment it is exhausted. It has no dormant
  round, so it is never rolled and `ReseedLikelihood` never applies — though a renewable
  MapResourceType still carries one, since the two are set together whatever the round count.
- A dormant instance still takes one of the tile's 2 places, so it counts against the free slot another MapResource needs to spread in. A neighbour of the same type spreading into it revives it (see [Spread](#spread)).

### End of round order

Every renewable instance is classified once, from the state as read, into exactly one step. A Distribution is classified by the total of its Assets, since it holds no `Quantity` of its own.

| Step | Precondition, as read |
| --- | --- |
| Spread | `Quantity` at or above its `MaximumQuantity` |
| Growth | `Quantity` above `0` and below its `MaximumQuantity` |
| Regrowth | `Quantity` of `0` |

The steps then run in this order:

1. **Spread** for every instance classed Spread. Which instances spread, and in which direction, is decided from the state as read. The spreads are then applied one by one in a fixed order, so two spreads into the same empty tile become one new instance and one top-up. The result does not depend on the order tiles happen to be read in.
2. **Growth** for every instance classed Growth, including any that spread topped up this round.
3. **Regrowth** for every instance classed Regrowth that is still at `0`: it goes dormant, rolls to reseed, or is deleted, as [Exhaustion and survival](#exhaustion-and-survival) describes.

An instance classed Spread that cannot spread (a Distribution, a `SpreadLimit` of `0`, or no `SpreadLikelihood`) does nothing that round, and does not grow either. One above its ceiling, such as a Distribution created above it or an owned tile whose owner's modifier has gone, is classed Spread too: it stops growing, but nothing cuts it back.

Instances that spread creates or revives are not part of the classification, so they neither grow nor roll to reseed until the following round. A dormant instance that a neighbour spreads into is revived in step 1 while still classed Regrowth; step 3 checks it is still at `0`, so it is neither rolled nor deleted for having outlived its `SurvivalRounds`.

Spreading first means a patch that reaches its ceiling by growing spreads from the following round, not the round it got there.

## Distribution

A Distribution holds **several Assets in set amounts**, from one of a set of **scenarios** for its
MapResourceType. For example, Timber (Assets: oak, generic, cedar, ash, ebony, bamboo):

| Scenario | Contents |
| --- | --- |
| 1 | oak 200, generic 10,000, cedar 30 |
| 2 | generic 5,000, ebony 300 |

- A Forest, Jungle or Woodland tile is given its Timber placement at **map generation**, and in the map
  editor when a tile is painted one of those Biomes. The placement says only that there is wood there.
- Which scenario that wood turns out to be is picked at **game creation**, from
  `GameIndex.GenerationSeed`, weighted by Biome — so two games from the same map get different mixes on
  the same tile.
- The scenario is a **template** of starting amounts. The instance keeps its **own copy** of each
  amount, so felling oak on tile (4,5) does not change any other tile that uses the same scenario.
- A Distribution never spreads.

### Growth

`MaximumQuantity` comes from the MapResourceType, Biome and Geography table like any other, and caps
the **total** of all the Distribution's Assets. It is not the scenario's total: scenario 1 above
totals 10,230, but its `MaximumQuantity` might be 20,000.

Each round a total above `0` and below `MaximumQuantity` grows by `MAX(MINIMUM_GROWTH, Total × GrowthPercentage)`, capped at `MaximumQuantity`, and the growth is shared between the Assets **in proportion to their current amounts**. So each Asset expands in ratio until the total hits the ceiling. Scenario 1 at 20,000 would hold roughly oak 391, generic 19,550, cedar 59.

The shares are split by the largest remainder method, as gathering splits a food need: each Asset's share is floored, and what the floors drop goes one unit each to the shares that lost the most (the lowest `AssetId` on a tie). The total therefore grows by exactly the growth, and lands on `MaximumQuantity` rather than creeping towards it.

An Asset at `0` gets no share, so once a wood type is gone from a tile it does not come back.

### Extraction

Extraction takes from every Asset **in proportion to their current amounts**, and each amount taken is **floored to a whole number** (no fractions; what the floor drops is left on the tile). The exception is a take that covers everything the instance holds, which takes every Asset in full, fractions included: a fraction left behind would regrow each round, and the instance would never be exhausted. A Settlement felling the Timber on its territory is the only extractor of a Distribution — see [Harvested by a Settlement](#harvested-by-a-settlement).

Taking 200 from scenario 1 (oak 200, generic 10,000, cedar 30, total 10,230):

| | Oak | Generic | Cedar | Total |
| --- | --- | --- | --- | --- |
| Share of 200 | 3.910 | 195.503 | 0.587 | 200 |
| Taken (floored) | 3 | 195 | 0 | 198 |

- Felling gives the specific Assets (oak, generic, cedar) in the amounts taken.
- When an Asset reaches `0`, no more of it is taken from that tile.
- A rare Asset is only taken when its share reaches 1: cedar above needs 341 taken in one go.
  Small extractions from a tile get only its common woods.

> When all of a tile's wood has been extracted, its biome changes. That is a separate task.

The generic wood in a biome's material values ([tiles.md](tiles.md)) is separate from Distributions
and is unchanged.

## Stratified

A stratified MapResource (e.g. a coal seam) is **not renewable**. It is held in **layers**, each of
which may be empty:

| Layer | Contents |
| --- | --- |
| 1 | none, or x of low-quality coal |
| 2 | none, or y of low-quality coal |
| 3 | none, or z of high-quality coal |

- A layer may hold a **different Asset** from the layer above it (e.g. low-grade coal above
  anthracite).
- Layers are extracted **in order**: a layer must be exhausted before the next can be reached.
- Each layer below the first has three gates:
  - its own **lock**, until a technology unlocks it;
  - its own **discovery likelihood**; and
  - a **mine level** requirement to reach it, which has no bearing on knowing about it.
- A survey can reveal that a layer is empty.

## Discovery

A MapResource is invisible to a Player until they **discover** it. Discovery belongs to one Player: allies share Sight, but not what each of them has found.

### Who searches a tile

A Player searches every tile that:

- is in the Sight of one of their own Units, or of one of their own Structures that has any; or
- one of their finished Settlements is working, whether or not it is in Sight. That is a territory tile marked harvested or partially harvested.

The search runs for every such tile at the start of each round, and again after each step for the tiles the moved Units now see. Both run on the fields of view the [spotting](vision.md#spotting) pass has just worked out.

A type **locked** for the Player is never found, and nor is an instance with nothing left in it. A type **found on sight** is found at once. Anything else is rolled for.

### The roll

`chance = 1 − (1 − discovery likelihood) ^ rolls`

`rolls` need not be a whole number. It is the sum of:

| Source | Rolls |
| --- | --- |
| The Player's Units | `Detection × √(Σ (healthy troops × distance factor²) ÷ 100)`, pooled over every Unit with the tile in Sight |
| Each Structure with the tile in Sight | The distance factor |
| Each Settlement working the tile | 1 |

- **Detection** is the highest among those Units that have healthy troops. An ordinary body has 1.
- The **distance factor** is 1 on the tile itself and `1 ÷ (2 × distance)` further out, so a half at one tile and a quarter at two.
- **Units on a Settlement tile add no rolls**, on any tile, because the Settlement already searches through the tiles it works. They still find what is found on sight.
- Pooling means splitting a Force gains nothing.
- There is **one draw per Player, instance, layer and round**. A better search later in the round tests the same draw against a better chance, so stepping back and forth gains nothing.
- A failure tells the Player nothing.

A Player's [modifiers](#player-modifiers) change the discovery likelihood of every layer before the roll. Those for the type and those for its category add together, as `Base + Base × ΣPercentValue + ΣFlatValue`, and the result is held between 0% and 100%. Technologies grant them.

The rules are `MapResourceDiscoveryRules`, and the pass is `IPlayerMapResourceDiscoveryService`.

### Finding a stratified deposit

A deposit is found through its **shallowest layer that is not empty**, using that layer's own likelihood. Finding it reveals that every layer above is empty. Where that layer is locked, the deposit is not found at all. Found on sight applies to layer 1 only: a buried layer always rolls.

Once a deposit is known, Observers find nothing more in it while any surveyed layer still holds something. When every surveyed layer is worked out, they can find the next one that is not empty.

A deliberate search goes down one layer at a time instead, and can report a layer as empty. That is the mine's job, and mines are not built.

### What a find records

- A `game.PlayerKnownMapResource` row, with the layer the deposit was found through.
- The round the type was first seen, in `game.PlayerMapResourceTypeKnowledge`, if this is the Player's first.
- A `game.PlayerSeenMapResource` row, so that it stays on the Player's map once the tile is out of Sight.

An instance created by **spread** starts undiscovered for everybody, and is found like any other.

### Telling the Player

Finds appear in the Notifications panel, among the domestic news. All the finds of one type share a line, such as "Timber found near Uruk and at (1, 1), (2, 2)".

- **A rolled type is announced every time. A type found on sight is announced once per Player**, for every tile in the pass that first finds it.
- A find is **near** the Player's own nearest named Settlement within 5 tiles, and otherwise shown by its coordinates.
- Settlements are named first, each once, then open tiles. After three open tiles the line ends "and N more".
- Clicking the line goes to the first place it names.
- A find at the start of a round shows on the Player's Turn that round. A find made while moving shows on the map at once, and in the panel on their next Turn.

Each find is one `game.PlayerNotification` row (`MapResourceFound`), naming the type and the tile. The panel reads the round that just closed, so a find at the start of a round is stamped with the round before it. One type on one tile is announced at most once per digest.

### What a discovered MapResource shows

What a Player's map shows on a tile depends on whether one of their Observers can see it at the moment of the read:

- **A tile in live sight shows what is there now**: every MapResource the Player has discovered on it, each with its estimated quantity. An exhausted one (`Quantity` of `0`, or a Distribution with every Asset at `0`) is not shown at all: no image, no name in the hover title or tile toolbar, and no part of the food breakdown.
- **A tile out of sight shows what the Player last saw there**, with no quantity. Nothing that happens to a MapResource out of sight changes their map, since that would disclose what other Players have been doing.

| What happens | Tile in sight | Tile out of sight |
| --- | --- | --- |
| Emptied, whether or not it has gone dormant yet | Disappears at the next read | Stays until the tile is next seen |
| Comes back, by reseeding or by a neighbour spreading into it | Reappears | Stays hidden until the tile is next seen |
| Deleted permanently | Already gone | Stays until the tile is next seen |
| Created by spread | Appears once discovered | Stays hidden until it is discovered |

A Player who finds a berry patch and moves on therefore keeps the patch on their map with no number against it, until something of theirs can see the tile again.

The memory is `game.PlayerSeenMapResource`, one row per Player, tile and slot. `GET /campaign-map/player/map-resources` refreshes it for every tile in sight each time it is read. It names the tile and type rather than the instance, so it outlives an instance deleted out of sight.

Every quantity shown for a MapResource is an estimate, so it is drawn with a **tilde** — `~1.2k`
under its icon, `Berries (~1.2k)` in a tooltip or the tile's hover title. The tilde is for the eye;
a screen reader is told "about" in words. The tile toolbar's food total carries one too as soon as a
patch is part of it — see [support-indicator.md](support-indicator.md#what-the-toolbars-figure-means).

Observation is derived live from the Player's Observers and never stored; discovery is stored, in
`game.PlayerKnownMapResource`.

#### A Distribution shows its Assets

A Distribution has no single quantity to estimate — its amounts are per Asset — so the tile toolbar draws **one icon and estimate per Asset it holds**, from `assets.Asset.IconPath`, in place of an item for the MapResource itself. A Timber tile holding oak, generic and cedar draws three. Which woods are in a forest is the useful fact about it, and a total would add unlike things.

Every one of a Distribution's Assets is scaled by the **same** multiplier, because `EstimationFuzzyFactor` is per instance and `Error` is per seed, Player and instance. So the figures are fuzzed but the **shares are true**: a Player who sees a trace of ebony beside a mass of generic is seeing the real proportion.

An Asset whose estimate is too small to read as a figure is **not drawn at all**, rather than shown as `~0`. A sub-unit Asset is not actionable in either direction: extraction takes from each Asset in proportion and floors each take to a whole number, so a trace yields nothing until one extraction is large enough for its share to reach 1 or clears the tile, and growth is shared in proportion to current amounts, so its share never improves. The accepted cost is that a forest holding a trace of a rare wood cannot be told from one holding none.

Off live sight a Distribution carries no amounts, so it falls back to a single item for itself — its own icon, or its name for a type the Biome already says, such as Timber. The same fallback covers a patch whose every Asset is a trace or [obsolete](#switches) for the Player. The number of items on the toolbar's MapResource line is therefore not the number of MapResources on the tile.

A stratified instance still shows no figure: its quantity is in layers the Player has to survey, which is separate work.

### Estimated quantity

Players do not see the true `Quantity`. They are shown a **single number**:

```
Shown = Quantity × (1 + EstimationFuzzyFactor × Error)
```

- **`EstimationFuzzyFactor` is per instance.** Each instance gets its own, rolled from its
  MapResourceType's range when it is created (at game creation, or by spread), so one instance can
  be harder to judge than another of the same type.
- **Tech reduces it per Player.** A Player's modifiers for the MapResourceType lower the instance's
  factor for that Player only, so better-equipped Players see closer to the truth.
- **`Error` is between `−1` and `1`, fixed per game seed, Player and instance.** It is **not** rolled
  again on each view, or a Player could average repeated views to find the true amount. As tech
  lowers the factor, the same error shrinks towards the truth.
- **Stratified: per layer.** Each layer of a stratified instance has its own
  `EstimationFuzzyFactor` and `Error` (fixed per game seed, Player, instance and layer), so a deeper
  layer can be harder to judge than the one above it, and layers can be wrong in different
  directions. Each layer's range can be set separately on the MapResourceType.

## Switches

Everything above that is "switched on and off per Player by game mechanics" (a
MapResourceType as a whole, receiving one Asset from its yield, surveying one of its layers) is held as
switch rows: one per Player, source, and thing switched, each turning it on or off. They resolve in
this order:

1. Any **off** row wins. A mechanic that forbids something (a taboo, a treaty) overrides the tech
   that allowed it, for as long as the Player holds it.
2. Otherwise any **on** row turns it on.
3. Otherwise the default applies: off for a MapResourceType or a layer that is **Locked until technology** and on for any other, or the yielded Asset's own default. Layer 1 has no lock of its own, since it is locked through its type.

A technology can unlock a type, or one layer of it, for the Player who discovers it. That reveals nothing by itself: the deposit must then be [found](#discovery) in the normal way, even on explored ground. See [technology.md](../technology.md#catalogue) for the grants.

A type that is off for a Player is **closed** to them. It cannot be discovered, harvested, taken or fed
from, and it leaves their map even where they had already discovered it, so it gives no sign that it is
there. What they had discovered comes back if it is switched on again. `MapResourceAvailability` is the
one place this is worked out.

A type is also closed to a Player once **every Asset it can give is obsolete for them** (`PlayerUnlockedAsset.ObsoleteOnRound` has been reached), whatever its switches say. A type's Assets are its yields, its Distribution scenarios' amounts or its layers' Assets; a type with none is never obsolete. While only some are obsolete the type stays open, and just those Assets are left out of what it shows and gives. In a Distribution they stay on the tile, neither shown nor harvested.

As with modifiers, losing a source just deletes its rows.

The yield switches are read by both paths that consume a patch. A Player whose switches leave a patch's
Asset off gets nothing from it, so it is not food for their Forces
([feeding](#feeding-from-a-patch)) and there is nothing in it for them to carry
([taking](#taking-a-patch-into-cargo)).

## Randomness

Every roll — spread, spread direction, survival, capture, discovery, initial quantity, `SpreadLimit`,
which Distribution scenario an instance is created from, estimation error, and a stratified layer's
contents — is derived from the game's seed, `GameIndex.GenerationSeed`, so the results can be
reproduced and tested. A roll taken again each round stores nothing; a roll taken once, when an instance is created,
is stored on the instance, because the values it settles are then worked on by extraction and growth.

A roll's key is the seed plus whatever tells that roll apart from every other roll drawn from the
same seed. What that takes depends on whether the roll is taken once or taken again:

| Roll | Key | Notes |
| --- | --- | --- |
| Survival (reseed) | seed + instance `Id` + **round** + roll name | Taken once in each dormant round. The round is what makes those rolls differ: keyed on the seed and the instance alone, a dormant instance would draw the same number every round, and so would either reseed on its first dormant round or never reseed at all. |
| Spread, and spread direction | seed + instance `Id` + **round** + roll name | Taken once a round while the instance has spreads left. The direction must vary from round to round as well, so it carries the round too. |
| Discovery | seed + instance `Id` + Player `Id` + **round** + layer + roll name | One draw per Player per round, however often the tile is searched in it, so a round that fails does not fix the outcome for every later round. The layer is 0 for an instance without layers. |
| Capture | seed + instance `Id` + Player `Id` + **round** + roll name | Taken per extraction attempt, so a failed capture is not failed identically for good. |
| `SpreadLimit`, initial quantity, Distribution scenario, `EstimationFuzzyFactor`, a stratified layer's contents | seed + tile `XCoord` + tile `YCoord` + `Slot` + roll name | Rolled once, when the instance is created, and stored — so these carry no round. A layer's roll carries its `LayerNumber` too, so two layers of one instance never roll alike. |

The **roll name** separates two rolls that would otherwise share a key, such as a spread and its
direction in the same round.

### Why a creation roll keys on the tile, not the instance

The rolls taken when an instance is created cannot key on its `Id`: `MapResourceInstance.Id` is an
identity column, so at game setup it does not exist yet. Nor can they key on `CampaignMapId`, which
is derived from `GameIndex.CampaignMapOffsetId` and so depends on how many maps the database already
holds — one seed and one map would then produce different games in different databases, which is the
one thing the seed exists to prevent. The tile's coordinates and slot are known before the insert and
mean the same thing everywhere, so they are what a creation roll keys on. Rolls taken over an
instance's life key on the `Id`, which by then exists.

The same argument settles what the weighted scenario pick walks in order of. The candidates are
ordered by `MapResourceDistributionScenario.ScenarioNumber`, never by `Id` and never as the database
returned them, because the cumulative walk a weighted pick makes gives a different answer for a
different order — and scenario identity is as much a per-database accident as `CampaignMapId` is.

## Data model

The tables behind this design (CM-47). Amounts are `bigint` thousandths; likelihoods and percentages
are fractions (`0.25` = 25%).

**Catalogue (`map` schema)**, edited in the map editor and read live by every game:

| Table | Holds |
| --- | --- |
| `MapResourceCategory` | The editor's groups. |
| `MapResourceType` | A type's flags, extraction method, discovery values, fuzzy factor range, survival values, and `IconPath` (the image drawn on the tile; null for no icon). |
| `MapResourceTypeYield` | What one extracted unit gives, per Asset, and whether each Asset is on by default. |
| `MapResourceHabitat` | The per Type, Biome and Geography values in [Placement on tiles](#placement-on-tiles). |
| `MapResourceDistributionScenario`, `...Amount`, `...BiomeWeight` | A Distribution's scenarios, their amounts, and their weight in each Biome. |
| `MapResourceTypeLayer` | A stratified type's layers: Asset, chance of being empty, quantity range, lock, discovery likelihood, mine level, fuzzy factor range. |

**Map editor (`mapgallery` schema):** `CampaignMapGalleryResource`, a placement on a gallery tile,
with an optional starting quantity and optional pinned scenario.

**Per game (`game` schema):**

| Table | Holds |
| --- | --- |
| `MapResourceInstance` | An instance on a tile: its slot (1 or 2), `Quantity`, `FirstWorkedQuantity`, `SpreadLimit`, the Round it went dormant, and its `EstimationFuzzyFactor`. |
| `MapResourceInstanceAmount` | A Distribution instance's own amount of each Asset. |
| `MapResourceInstanceLayer` | A stratified instance's layers: Asset (null when empty), quantity, fuzzy factor. |
| `PlayerMapResourceTypeKnowledge` | The Round a Player first saw a MapResourceType, and the Round a technology researched it for them. Either can come first, so either can be null. |
| `PlayerKnownMapResource` | The instances a Player has discovered, and the deepest layer they have surveyed. |
| `PlayerSeenMapResource` | The MapResources a Player last saw, per tile and slot, which is what their map shows out of sight. |
| `PlayerMapResourceModifier` | [Player modifiers](#player-modifiers). |
| `PlayerMapResourceSwitch` | [Switches](#switches). |

The database enforces the limits a defect could otherwise break: at most 2 MapResources on a tile
(two slots, one row each) and one of each type, never renewable and stratified at once, and no
negative quantity. No `Error` is stored for estimation: it is derived from the seed each time it is
needed, so it cannot drift.

### Explanation of Distribution Data Model

A Distribution spans the most tables of any kind, so here is one worked through: a `Timber` type,
from its catalogue rows to two adjacent tiles that start different and then diverge. Amounts are the
raw stored values, with the logical figure in brackets where it helps.

The six Assets it draws on are `assets.Asset` rows the Asset catalogue already holds:

| Id | DisplayName |
| --- | --- |
| 41 | Oak Log |
| 42 | Generic Log |
| 43 | Cedar Log |
| 44 | Ash Log |
| 45 | Ebony Log |
| 46 | Bamboo |

**`map.MapResourceType`** — one row, in the `wood` category (id 3):

| Column | Value |
| --- | --- |
| Id | 7 |
| Code | `Timber` |
| DisplayName | Timber |
| MapResourceCategoryId | 3 |
| IconPath | `NULL` — the Biome already says "forest" |
| IsRenewable | 1 |
| IsDistribution | 1 |
| IsStratified | 0 |
| IsWaterResource | 0 — timber grows on land, so its habitats name land Biomes and Geographies |
| ExtractionMethod | Fell |
| CaptureLikelihood | `NULL` |
| RequiresResearchToExtract | 0 |
| IsLockedUntilTechnology | 0 |
| IsFoundOnSight | 1 — wood is seen on sight |
| DiscoveryLikelihood | 1.000 — unused, since it is found on sight |
| EstimationFuzzyFactorMin / Max | 0.050 / 0.150 |
| SurvivalRounds / ReseedLikelihood | 5 / 0.200 |

**`map.MapResourceTypeYield`** has **no rows**. A Distribution holds its Assets in its scenarios, and
the MapResourceType validator rejects yield rows on one.

**`map.MapResourceHabitat`** — where it can exist, and its ceiling there:

| Id | TypeId | BiomeTypeId | GeographyTypeId | InitialQuantityMin/Max | MaximumQuantity | GrowthPercentage | Spread columns |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 55 | 7 | Forest (8) | `NULL` | `NULL` | 20000000 [20,000] | 0.030 | `NULL` |
| 56 | 7 | Forest (8) | Hilly | `NULL` | 14000000 [14,000] | 0.025 | `NULL` |
| 57 | 7 | Jungle (9) | `NULL` | `NULL` | 26000000 [26,000] | 0.040 | `NULL` |
| 58 | 7 | Woodland (10) | `NULL` | `NULL` | 9000000 [9,000] | 0.020 | `NULL` |

Row 56 is a Geography-specific habitat beating the Biome-wide one, so a hilly forest holds less wood.
`InitialQuantityMin` and `InitialQuantityMax` are null because a Distribution starts at its
scenario's amounts, and all three spread columns are null because a Distribution never spreads; the
validator enforces both.

**`map.MapResourceDistributionScenario`** — three of the type's scenarios:

| Id | TypeId | ScenarioNumber | DisplayName |
| --- | --- | --- | --- |
| 301 | 7 | 1 | Mixed oak |
| 302 | 7 | 2 | Ebony stand |
| 303 | 7 | 17 | Bamboo thicket |

**`map.MapResourceDistributionScenarioAmount`** — the templates themselves, keyed on the scenario and
the Asset, so an Asset cannot appear twice in one scenario:

| ScenarioId | AssetId | Amount |
| --- | --- | --- |
| 301 | 41 (Oak) | 200000 [200] |
| 301 | 42 (Generic) | 10000000 [10,000] |
| 301 | 43 (Cedar) | 30000 [30] |
| 302 | 42 (Generic) | 5000000 [5,000] |
| 302 | 45 (Ebony) | 300000 [300] |
| 303 | 46 (Bamboo) | 12000000 [12,000] |
| 303 | 42 (Generic) | 1500000 [1,500] |
| 303 | 44 (Ash) | 40000 [40] |

**`map.MapResourceDistributionScenarioBiomeWeight`** — which Biomes each scenario can appear in, and
how often:

| ScenarioId | BiomeTypeId | Weight |
| --- | --- | --- |
| 301 | Forest (8) | 20 |
| 301 | Woodland (10) | 12 |
| 302 | Forest (8) | 1 |
| 302 | Woodland (10) | 1 |
| 303 | Jungle (9) | 25 |

The **missing** rows carry as much meaning as the present ones. Scenario 301 has no Jungle row and
303 has no Forest or Woodland row, which is what keeps bamboo out of forests and oak out of jungles.
The weights are what make a wood rare: on a Forest tile the roll is over `{301: 20, 302: 1}`, so an
ebony stand lands once in 21 tiles.

**`mapgallery.CampaignMapGalleryResource`** — the placements on the gallery map:

| Id | CampaignMapGalleryId | MapResourceTypeId | Slot | InitialQuantity | ScenarioId |
| --- | --- | --- | --- | --- | --- |
| 9001 | 48812 (Forest, 4/5) | 7 | 1 | `NULL` | `NULL` |
| 9002 | 48813 (Forest, 5/5) | 7 | 1 | `NULL` | `NULL` |
| 9003 | 48813 | 4 (Deer) | 2 | 6000000 | `NULL` |

The two wood placements are identical: the row says only "there is wood here", leaving which mix to
each game. A placement pins a scenario by setting `ScenarioId` instead. Row 9003 is a Deer holding
the same tile's second slot, so tile 48813 is full.

**`game.MapResourceInstance`** — what game creation creates from those placements:

| Id | GameId | CampaignMapId | TypeId | Slot | Quantity | FirstWorkedQuantity | SpreadLimit | DormantSinceRound | EstimationFuzzyFactor | ScenarioId | CreatedOnRound |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 70114 | 93 | 120488 (4/5) | 7 | 1 | `NULL` | `NULL` | `NULL` | `NULL` | 0.082 | 301 | 0 |
| 70115 | 93 | 120489 (5/5) | 7 | 1 | `NULL` | `NULL` | `NULL` | `NULL` | 0.114 | 302 | 0 |

Two adjacent Forest tiles from one placement each, rolled onto **different scenarios** — one mixed
oak, one an ebony stand. `Quantity` is null because the amounts are in child rows, `SpreadLimit` is
null because a Distribution never spreads, and each `EstimationFuzzyFactor` was rolled from the
type's own range keyed on the seed and the tile's coordinates and slot. Another game from the same
map rolls both again.

**`game.MapResourceInstanceAmount`** — each instance's own copy of its scenario:

| InstanceId | AssetId | GameId | Amount |
| --- | --- | --- | --- |
| 70114 | 41 (Oak) | 93 | 200000 [200] |
| 70114 | 42 (Generic) | 93 | 10000000 [10,000] |
| 70114 | 43 (Cedar) | 93 | 30000 [30] |
| 70115 | 42 (Generic) | 93 | 5000000 [5,000] |
| 70115 | 45 (Ebony) | 93 | 300000 [300] |

#### How two tiles diverge

Felling 200 from instance 70114 takes from each Asset in proportion to its current amount, floored to
a whole unit, against a total of 10,230:

| | Oak | Generic | Cedar |
| --- | --- | --- | --- |
| Share of 200 | 3.910 | 195.503 | 0.587 |
| Taken, floored | 3 | 195 | 0 |
| Amount after | 200000 → 197000 | 10000000 → 9805000 | 30000 (unchanged) |

Cedar is untouched because its share never reached 1: a small felling only yields a tile's common
woods. The end of the Round then grows the new total of 10,032 by the Forest habitat's 0.030, shared
in proportion again and capped at 20,000:

| | Oak | Generic | Cedar |
| --- | --- | --- | --- |
| Share of 300.96 | 5.909 | 294.146 | 0.900 |
| Amount after | 202909 | 10099146 | 30900 |

Storing thousandths is what makes this work: cedar's 0.900 of growth is 900 raw units, so a rare wood
still grows rather than rounding away to nothing each Round. Meanwhile instance 70115 grows its own
generic and ebony on its own track, and the two tiles' compositions drift apart for good — once an
Asset reaches 0 it gets no share of growth and never returns.

## Accepted limitations

Wood is one `Timber` type covering Forest, Jungle and Woodland, rather than a type per Biome or a
type per species. The 2-slot limit is what forces that: six separate wood types could never sit on
one tile, and a forest holding only oak would be wrong. One type also matches what is genuinely
shared across every wood — they are all felled, all seen on sight, and all improved by the same
forestry tech. Three consequences follow, and all three are accepted.

**A Distribution's Assets cannot be tech-gated.** The per-Asset switches that hold back a Deer's
`pelt` until hide-working cover `MapResourceTypeYield` rows only, and a Distribution has none, so
[Switches](#switches) never applies to one and all of its Assets are always given. A Stone Age Player
felling a Timber tile that holds ebony gets the ebony logs immediately. Splitting the exotic woods
into their own types would restore gating, but only by removing them from Timber's scenarios
entirely, which costs the sprinkling of a rare wood through an ordinary forest that the Distribution
kind exists to express. It would also give up the guarantee that `UX_MapResourceInstance_Tile_Type`
provides today, that one tile holds at most one wood MapResource.

**Timber takes one of a forest tile's two slots.** Every Forest, Jungle and Woodland tile that holds
Timber has a single slot left for everything else on it — deer, berries, copper — even though Timber
draws no icon of its own, the Biome having already said "forest".

**Timber is found on sight.** Its `DiscoveryLikelihood` is not used.

## Outstanding decisions

| Open question | Where it bites |
| --- | --- |
| Nothing validates a scenario's total against the habitat ceiling. A scenario whose amounts total more than the `MaximumQuantity` of a Biome it is weighted in creates an instance born above its ceiling. It classes as at its ceiling, so it never grows, but nothing brings it down to it. The seeded Timber scenarios cannot break it — their generator withholds a Biome weight wherever the total would not fit — but a scenario authored in the MapResource Type Manager can. | `MapResourceTypeValidator` |
| An owned tile's renewables regenerate against the habitat's values, not the owner's [Player modifiers](#player-modifiers). The end-of-round process reads no `PlayerMapResourceModifier` yet. | `RegenerateMapResources` |
| The support indicator's forecast treats a patch as a stock that only falls, though the end of the round grows it back. | `TileSupportForecaster` |
| Tech-gating a Distribution's Assets. `PlayerMapResourceSwitch` already carries an `AssetId`, so this needs a switch kind and an extraction rule rather than a schema change — but a per-Asset default has nowhere to live, since a Distribution type's Asset set exists only as the union of its scenarios' amounts. A type-level list of the Assets a Distribution can hold, each with its own default, would give the default a home and let the validator check that every scenario amount names a declared Asset. | [Switches](#switches) |
| The tile icon for a Distribution whose majority Asset, ignoring generic, is one particular wood. It can be derived per view from the instance's amounts and drawn from `assets.Asset.IconPath`, with no new column, and the per-Asset estimates this needs already reach the client: `EstimationFuzzyFactor` is per instance and `Error` is per seed, Player and instance, so every Asset is scaled by the same multiplier and the majority a Player sees is the true one. What share counts as a majority is the part still undecided. | [Distribution](#distribution) |
| Whether a Distribution implied by its Biome should take a tile slot at all, or whether the ceiling of 2 should rise. | [Placement on tiles](#placement-on-tiles) |
| Jittering the copied amounts at game creation, by a share keyed on the seed and the tile's coordinates and slot, so two tiles drawing the same scenario do not start identical. `MapResourceInstanceAmount` is already an independent copy and the scenario is never read back, so nothing downstream assumes they match. The lever to reach for if a fixed set of scenarios reads too uniform across hundreds of tiles. | [Distribution](#distribution) |
| `SurvivalRounds` and `ReseedLikelihood` are on the MapResourceType, so a stripped jungle and a stripped woodland must recover at the same rate. They are habitat-shaped values, and moving them onto `MapResourceHabitat` alongside `GrowthPercentage` would let dormancy vary by Biome for every renewable type. | [Exhaustion and survival](#exhaustion-and-survival) |
| Nothing checks that a scenario pinned on a gallery placement is weighted in that tile's Biome, so a bamboo scenario can be pinned onto a Forest tile. Habitat compatibility is checked per type, which cannot see it. | `UpdateGalleryMapResourceHandler` |
| A Distribution instance's total is not stored. `MapResourceInstance.Quantity` is null and the total is summed from `MapResourceInstanceAmount` wherever it is needed, including growth. | [Instances](#instances) |
| Importing an export that carries no placements creates its tiles without the ones their Biomes imply, so an imported Forest map starts with no Timber until a tile is repainted. Generation and the editor's Biome brush both pre-assign it; import only restores the placements the document lists. | `MapImportExecutor` |
| A habitat naming no Geography can still land on a tile of the wrong water-ness. A tile is water when either its Biome or its Geography is, so a land type whose habitat names a land Biome and Any Geography covers a water Geography painted inside that Biome. The catalogue rule cannot close it: the habitat names nothing wrong. It belongs where an instance is placed, which is also where the Biome-implied placement rules already read the tile. | `BiomeImpliedResourceRules` |
| Not every MapResourceType is seeded. The seed's **Map Resources** target writes the resources registered in `MapResourceTypeSeedData`; anything it does not cover is authored by hand in the MapResource Type Manager. Adding one is a seed-data file plus a line of that registry. | `MapResourceTypeSeedData` |
