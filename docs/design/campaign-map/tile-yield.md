# Tile yield

Part of the [Campaign Map](README.md) design.

---

# 1. Conceptual overview

A tile's **yield** is what it gives a Player: one figure per resource, the same figure whether a Force or a Settlement takes it, and the figure the tile toolbar shows. This document covers what a tile yields, who takes it, and how wild land depletes and regrows.

Three questions decide what a Player gets from a tile:

1. **How much does it yield** — the biome's base, the Player's yield modifiers and the tile's rivers ([The yield](#the-yield)).
2. **Who takes it** — a Settlement harvesting its territory, or a Force feeding where it stands ([Who takes from a tile](#who-takes-from-a-tile)).
3. **How much is left** — nothing is used up on managed land; on wild land the yield less what anyone has taken, regrowing each round ([What a tile stores: the amount taken](#what-a-tile-stores-the-amount-taken), [Regrowth on wild land](#regrowth-on-wild-land)).

The purpose of depletion on wild land:

- Force **nomadic behaviour** early-game (until food technology improves, or a food-rich location is found).
- Make **supply chains** more important (especially after the early game).
- Make **raiding** of settlements more likely than conquering in the early game.
- Add pressure on both the besieged and the besieging.
- Make "Stacks of Death" less likely, or harder to supply.
- Enable **scorched earth, salting, and cavalry rushes** (à la the Mongols).

## The seven resources

A tile yields seven resources: four foods (`SustenanceResource`) and three materials (`MaterialResource`). Each biome sets a base for each — see the Biome section of [tiles.md](tiles.md#biome).

`TileResource` holds those seven and `RiverFish`, which is not a resource of its own: it is how much Fish a river adds to a tile of the biome, and is never harvested, eaten or banked under that name — see [Rivers](#rivers). It sits there so that a biome can set it and a yield modifier can raise it.

### The foods are Assets

Each of the four foods is an **Asset**, so what a Force eats off the land is the same kind of thing as what it would carry, trade or bank:

| Resource | Asset |
| --- | --- |
| Forage | `Foodstuffs.PlantFoods.Forage` |
| Hunt | `Foodstuffs.Meat.Hunt` |
| Fish | `Foodstuffs.Meat.Fish` |
| Fodder | `RawMaterials.RawMaterials.Fodder` |

The mapping is the same on every tile in every game — a biome's Hunt is hunted meat wherever it is hunted — so it is held in code rather than on the biome. What differs by tile is how much there is, which is what the biome's values and the depletion row already say.

Forage is its own Asset because it cannot borrow one. Every other plant food is, or will be, a MapResource placed on particular tiles: a tile does not grow berries unless a patch of them stands on it, while Forage is the generic "what can be gathered here" that every biome offers. For that reason **Forage must never become a MapResourceType** — a patch of it would be counted twice over.

Fodder is harvested and banked by a Settlement, but nothing eats it: `mount-fodder` is a `Fuel` supply set spent per movement point, not a food.

Naming the foods as Assets is what lets a Force eat a berry patch standing on the tile in the same breath as the tile's own Forage. What decides whether any of it is edible is membership of the food **supply set** the Force's body requires — see [units/unit-support-and-supply.md](../units/unit-support-and-supply.md).

### Rations, not amounts

A supply set prices each of its Assets: how much of it one individual costs for a Turn. Although technically an Asset can be consumed at a variable rate per Asset, in practice we are keeping it simple at 1 unit = 1 ration. The two figures therefore coincide for food, but they are still worth telling apart, since a fuel or repair set does price its members apart:

- **What is there**, an amount of an Asset — what the tile loses when it is eaten.
- **What it feeds**, in **rations** (individuals fed for one Turn) — amount ÷ price.

A need is always split across a tile's sources by what each one *feeds*, never by how much of it there is, or a thin ration would be drawn on as heavily as a rich one.

### Material yields

Bone, Wood and Stone are the biome's `BaseBoneValue`, `BaseWoodValue` and `BaseStoneValue`. They share the food's modifier mechanism and differ from it in everything else:

- **Never taken from wild land.** Only a Settlement's harvest collects them, so nothing is recorded against the tile and nothing regrows; the same amount is there every round, indefinitely.
- **Modified like food.** A Player's material yield is the base with their yield modifiers for it applied, through the same reader and formula. No river or tile bonus applies.
- **The base is a tenth of what the land holds.** It is what a people gets out before any technology; technologies' yield modifier grants lift it from there. A base of `0` can still be raised by a flat modifier.
- **Bone is a biome value, not a by-product of hunting.** Hunting more yields no more bone.

## The yield

```
Yield(Player, tile, resource) = Base + Base × ΣPercent + ΣFlat   (+ the river bonus, for a food on land)
```

- **`Base`** is the biome's value for the resource. A null base means the biome does not have the resource at all, and no modifier can give it one; a base of `0` can be raised. River Fish is the one exception to null staying null.
- **`ΣPercent` and `ΣFlat`** are the Player's own yield modifiers for that resource, in that biome or in every biome. Percentages sum rather than compound and apply to the base alone, so they never scale the flat part; the summed percentage is floored at −100%, and the result at `0`.
- **The river bonus** is added to a food on a land tile after the modifiers — see [Rivers](#rivers). Materials get none.

The modifiers are the only thing that makes two Players' yields differ on the same tile, and Technology is the one source that grants them today — see [What differs per Player](#what-differs-per-player). Nothing is stored: a Player's yield is derived from the modifiers they hold whenever it is read, so losing a modifier simply changes the next read.

### Rivers

A river runs along the edge between two tiles, and enriches the **land** tile on either side of it — see the Rivers section of [tiles.md](tiles.md) for how an edge is stored and which tiles it touches. Running water feeds the foraging, the grazing and the game on its banks, and puts fish on a tile that is otherwise dry.

Per river edge of a land tile:

| Effect | Amount |
| --- | --- |
| Forage | +20%, whatever the river's width |
| Hunt | +20%, whatever the river's width |
| Fodder | +20%, whatever the river's width |
| Fish | The biome's River Fish, flat, for a Medium river; double it for a Large one |

River Fish is set per biome (`BaseRiverFishValue`), so the same river is worth more in one biome than another:

| Biome | Medium edge | Large edge |
| --- | --- | --- |
| Ice | 8 | 16 |
| Tundra | 11 | 22 |
| Desert, Arid, Grassland, Forest, Woodland | 15 | 30 |
| Jungle | 23 | 46 |

A tile counts **all four** of its edges, not only the two its row owns, so both tiles either side of an edge are paid for it. The bonuses stack per edge and the percentages sum rather than compound, so a Grassland tile with one Medium and one Large river on its edges gains +40% Forage, Hunt and Fodder and +45 Fish.

Fish is the one case that gives a tile a resource its biome does not have: a dry land biome has no Fish base at all, and the river's flat amount creates one. The percentages do not work that way — a biome with no Hunt is not given Hunt by a river.

A Player's Fish modifiers do not raise river Fish. They apply to the biome's base, which a land biome does not have, and the river's flat amount is added afterwards. What raises it is a modifier on `RiverFish`, applied to the biome's River Fish by the same formula as any other yield. Rafts grants +20% in every biome, so a Medium river in Jungle gives its holder 27.6 Fish rather than 23. A river gives its Fish to every Player, with or without a technology.

A **water** tile gains nothing. It already fishes its own biome, and a river mouth does not make the sea richer.

River fish is ordinary yield once it is there: a Settlement harvests it, Forces eat it, on wild land it is counted in the tile's shared `Taken`, and it regrows against the river-raised base — so a riverbank gives back what was taken from it like anywhere else. That base uses the biome's own River Fish, whatever modifiers the Players on it hold.

### Fishing the sea

A Coastal tile has a Fish base of 10 and an Ocean tile a base of `0`. Technologies raise both with flat modifiers, since a percentage of so small a base would be worth little or nothing:

| Technology | Coastal | Ocean |
| --- | --- | --- |
| Fishing | +30 | - |
| Rafts | +5 | - |
| Canoe | +5 | - |
| Outrigger Canoe | +10 | +80 |
| Coastal Familiarity | +10 | - |
| Ocean Familiarity | - | +16 |

Outrigger Canoe is what opens the Ocean. It needs Fishing, and Ocean Familiarity needs it, so nobody fishes the Ocean without both. Rafts and Canoe do not need Fishing, so a Player can hold their Coastal bonuses first.

A Force at sea eats the same Fish, so without Outrigger Canoe it finds none on an Ocean tile and relies on what it carries. On wild water, regrowth uses the biome's base: a fished Coastal tile regrows 2.5 a round, while a fished Ocean tile regrows nothing and refills once it is left alone for a round.

### Farming bonuses

Terrain improvements and equipment will add yield:

- Terrain improvement **Irrigation**: +50% yield.
- Terrain improvement **Farm (with crop)**: +300% yield.

Equipment bonuses chain by category, choosing the best available option in each category (e.g. machinery is picked over a plough animal). One illustrative chain:

```
Machinery (100%)        / plough animal (50%)
  + hoe (20%)           / adze (10%)
  + chemical fertilizer (30%) / animal fertilizer (15%)
  + pesticides (20%)
```

So a farm with machinery, plough animal, hoe, animal fertilizer, and pesticides yields `100% + 20% + 15% + 20% = 155%` (the plough animal is excluded because machinery wins its category).

**Productivity rate** is how much food one individual can collect:

| Action | Productivity Rate | Notes |
| --- | --- | --- |
| FORAGE | 1.05 | One person collects enough food for 1.05 people. |

### Tile bonuses

Naturally occurring tile bonuses can also boost food:

| Bonus | Occurs on | Imparts |
| --- | --- | --- |
| Oasis | Desert | +100% food |
| Reef | Coastal | +100% food |

## Managed and wild land

Only **wild** land depletes. A tile is **managed** when `OwnedByPlayerId` is set and `OccupiedByPlayerId` is null, by any route of ownership (Settlement territory, a structure, enclosure); every other tile is wild. Nothing new is stored: `ManagedLand` derives it from the two columns.

| | Managed | Wild |
| --- | --- | --- |
| What it gives | Its full yield every round | Its yield less what anyone has taken |
| Depletion | None. The Settlement harvest writes nothing to the tile, and whatever a Force takes off a managed tile outside Settlement territory is cleared at round end | `Taken` accrues and `FedOnRound` is set |
| End of round | Every `*Taken` is set to `0` | The two regrowth rules, at the biome's values — see [Regrowth on wild land](#regrowth-on-wild-land) |
| Settlement harvest | Yes, if Settlement territory and no Battle is being fought on it | No |

### Occupation

An occupied owned tile is wild. It starts its occupation full, is stripped by the occupier like any wild land, regrows at the biome's rate, and is cleared the first round-end after the occupation lifts. Because it is no longer managed, the owner's Settlement does not harvest it — which is what makes a ring of occupied tiles a siege. Who holds a tile, and how occupation is decided, is in [tile-ownership.md](tile-ownership.md).

## Who takes from a tile

Two processes take a tile's biome yield, and both measure it against the Player's yield. MapResource patches are a separate source, covered in [What a deduction writes](#what-a-deduction-writes).

| | Force — `Gathering`, end of its Player's turn | Settlement — `HarvestSettlementTerritory`, start of the round |
| --- | --- | --- |
| Draws from | The banks within its reach, then the tile unless a Settlement harvests it, then its own load | Every managed tile of its territory not in a Battle |
| How much it takes | Its need (`individuals × ration`), split across the tile's sources by what each feeds, up to what is available | `yield × MIN(1, workers ÷ labour requirement)` per resource |
| Measured against | On wild land the standing stock, `MAX(0, yield − Taken)`; on managed land the yield | The yield |
| Fodder | Not taken: nothing eats it | Taken and banked |
| Materials | Not taken | Taken |
| Marks the tile fed on | Yes, on any tile it eats from | No |

### Settlement harvest

At the start of every round each Settlement draws from the managed tiles of its territory: per tile and for each of the seven resources, `yield to the owner × MIN(1, workers ÷ labour requirement)`, banked into its asset bank. Nothing is written to the tile — not `Taken`, not `FedOnRound` — so the tile is full again next round. A tile with a Battle on it is not harvested. Workers fill the tiles in expansion order (`SettlementWorkAllocation`). See "Harvest" and "Labour" in [../settlements.md](../settlements.md#harvest).

### Feeding a Force

**Every Force feeds the same way: the banks within its reach, then the tile unless a Settlement harvests it, then its own load.** Only then is it short. Two things vary by tile:

| Where the Force stands | Banks in reach | Eats the tile |
| --- | --- | --- |
| Its own Settlement territory | That Settlement's bank, then the rest of its network | No — the Settlement already harvests it into that bank |
| Its own land held by a structure or enclosure | None | Yes; managed, so what is taken is cleared at round end |
| Wild land | None | Yes; depletes and regrows |

Bank reach is what makes connecting Settlements by road, river or coast worth it, so only Settlement territory gives it. Banks are drawn as `ICarriedFoodConsumptionService.ConsumeFromSettlementsAsync`, Assets levelled in rations as a load is. A Force on **another** Player's managed land feeds as on wild land, and what it takes is cleared at round end — a known gap until occupation is written.

The tile's own food goes before a load is touched: a Force marches on the country it stands in and keeps its own stores for the country that has nothing. A Force eats its own cargo bank before a Unit sharing its `NetworkKey`, and what it still lacks is a shortfall that costs it casualties — see [Food](../units/unit-support-and-supply.md#food).

**Consumption per Unit (within a Force):** if `[Food Required] > 0`, `Σ([Number of individuals] × [Food requirements of Unit Base])`.

### What each modifier reaches

| Modifier | Force's meal | Settlement's food harvest | Settlement's material harvest | Tile toolbar |
| --- | --- | --- | --- | --- |
| Food yield modifier (`PlayerYieldModifier` on Forage, Hunt, Fish or Fodder, from `TechnologyYieldModifierGrant`) | Yes | Yes, up to the civilian cap | No | Yes |
| Material yield modifier (`PlayerYieldModifier` on Wood, Stone or Bone, from `TechnologyYieldModifierGrant`) | No | No | Yes, up to the civilian cap | Yes |
| River bonus | Yes | Yes | No | Yes |
| Regeneration Percent | Only on wild land, over later rounds | No | No | No |

## What a tile stores: the amount taken

A tile's depletion state is held in `game.CampaignMapDepletion`, one row per tile that has been fed on, keyed by the game tile's `CampaignMapId`. The row is created the first time a Force feeds on the tile and persists between turns; a tile with no row has had nothing taken. A Player's view joins to it on `PlayerCampaignMap.CampaignMapId`.

The state is **Player-neutral**. For each food the tile stores only **how much has been taken** from it, `Taken` (never below `0`), plus `FedOnRound`, the last round anyone **fed on it**. A tile was fed on this round when `FedOnRound` is the current round number, so the marker never needs resetting. It does not store an amount remaining, because the amount remaining is different for every Player.

Each Player sees, and can extract, only what is left of **their own** yield:

```
Available to a Player = MAX(0, [Player's yield] − Taken)
```

- **Feeding** adds what was extracted to `Taken`. A Player can never extract more than is available to them.
- **Modifier changes** need no reconciliation. Yields are read live, so a Player who gains or loses a modifier simply sees a different amount against the same `Taken`.
- **No Player is recorded** on the tile, and there is no hand-over calculation when a different Player arrives: every Player reads the same `Taken`.
- **Managed land is cleared** at round end, so there `Taken` only ever holds what Forces ate this round.

A Player with a higher yield can therefore reach food a weaker Player cannot. Once a weaker Player has stripped a tile, a stronger Player still finds their surplus on it.

> **Why an absolute amount rather than a percentage.** Storing a fraction remaining (`fraction × own value`) would make a stronger Player's advantage "more yield from the same animals", and a tile emptied by anyone would be empty for everyone. Storing the amount taken gives the stronger Player a reserve the weaker Player cannot touch, which is the advantage tech is meant to buy. Converting a Player's *view* into another Player's view (rather than storing a neutral amount) is order-dependent and leaks food on every hand-over, so it is avoided.

### Scenario — a unit moves onto a tile

Suppose Empire A has tech improvements raising their Grassland Hunt to 200, and moves a 100-man unit onto an untouched wild grassland tile. The tile's `Taken` is `0` for every resource, so Empire A sees:

| | Forage | Hunt | Fish | Fodder |
| --- | --- | --- | --- | --- |
| Available to Empire A | 400 | 200 | 0 | 1000 |

At end of turn, the unit needs 100 rations — 100 individuals, one ration each, as its design's body states. On land the tile's own sources are Forage and Hunt — and Fish too where a river runs along one of the tile's edges, see [Rivers](#rivers); on water it is Fish alone. Fodder is for animals and is not eaten by men. Both Assets cost 1.0 a ration in this unit's food set, so the tile feeds `400 + 200 = 600`, and the need is split in proportion to what each source feeds: `2/3 × 100 = 66.667` is taken from Forage and `1/3 × 100 = 33.333` from Hunt. The split is in thousandths, with any thousandth left over by rounding going to the source whose share lost the most, so the amounts taken always sum exactly to the need:

| | Forage | Hunt | Fish | Fodder |
| --- | --- | --- | --- | --- |
| Taken (stored on the tile) | 66.667 | 33.333 | 0 | 0 |
| Available to Empire A | 333.333 | 166.667 | 0 | 1000 |
| Available to a Player on base values (Hunt 100) | 333.333 | 66.667 | 0 | 1000 |

Had the tile fed fewer than 100, the unit would take everything and go short by the rest.

Had a berry patch been standing on the tile, it would have been a source alongside the biome's two, because its Berries is in the same food set. So a patch holding 200 would feed 200 and bear a quarter of the need, and the quarter it bore would come off its own quantity rather than off the tile's `Taken`.

### What a deduction writes

A tile holds its food in two quite different ways, and what is eaten is charged to whichever one it came out of:

| Source | What it is | What eating it writes |
| --- | --- | --- |
| The biome | A yield that regrows each round on wild land, and is full every round on managed land | Adds to the matching `*Taken` column on `CampaignMapDepletion` |
| A MapResource patch | A stock, grown back at round end by its own rules — see [map-resources.md](map-resources.md#growth) | Lowers `MapResourceInstance.Quantity`, floored at 0 |

`FoodConsumptionService` is the one place either write happens. It does not save: its caller saves once with everything the feed did, so a tile is never charged for a feed whose casualties failed to write.

An amount eaten off a patch is an amount of an **Asset**, while a patch's quantity is in its own units, so the amount is divided back by the type's yield rate before the quantity comes down.

## Depletion rules

- Resources are **gathered at the start of the round**, and units and settlement populations are **fed at the end of the round**. A settlement harvests its territory into its bank and its population eats out of that bank — see "Harvest" in [../settlements.md](../settlements.md#harvest).
- `Gathering` feeds a player's Forces at the **end of that player's turn**, by the rule in [Feeding a Force](#feeding-a-force). The harvest writes nothing to a tile, so a Force on wild land finds it as it was left. Feeding populations is the part that is not built.
- An occupied territory tile is wild, so the occupier depletes it and the Settlement harvests nothing from it.
- A unit **passing through** a tile (not ending its turn there) consumes **20%** of its food needs from that tile, leaving less to deduct on the tile it ends on.
- There is a maximum a unit can harvest per tile (`UNIT_HARVEST_CAP`), regardless of availability.
- **Pillaging** a tile (consuming the unit's turn) harvests more than `UNIT_HARVEST_CAP` allows, feeding the unit for multiple turns and depleting the tile.
- **Scorched earth** sets all resource quantities on the tile to `0`. The unit on the tile is fed for that turn, but the extra resources are *not* added to the unit's supply.
- **Force gathering bonuses** (e.g. a forager specialist attached to a Command) reduce the food the Force draws from the tile. They do **not** raise the tile's yield. For example, a 100-man Force with a forager worth 10 needs only 90 food from the tile.

> TODO: Decide how scorched earth sets `Taken`. To leave the tile bare for every Player it must be at least the highest yield any Player has for that tile.

### End-of-turn calculation

- Pull tiles that recently had a unit, or are within a settlement zone, from the index table.
- Add up all Action bonuses for the empire (e.g. FORAGE, HUNTING).
- For each unit, calculate food required (based on individuals and the food requirement of their base, plus attached specialists). A man = 1 food; a mounted man = 1 food + 2 fodder.
- Add each Force's extraction to the tile's `Taken`, and mark the tile as fed on this round.

Today this is the end-of-turn `Gathering` process. It feeds the Player's Forces that are not in a Battle (so only one side ever feeds from a tile). A Force's need is its individuals — healthy and injured alike — times the quantity its design's body states, compiled onto its template; a design that states none eats nothing. The Forces on a tile are fed by food set, and a shortfall is spread across them in proportion to what each needed. Each Force's need, food and shortfall is handed to `IUnderfedForceResolver`, the seam for the consequences of going hungry, which kills and wounds individuals in proportion to the shortfall.

## Regrowth on wild land

At the end of each round, after every Player's turn, every depleted tile is regrown once, for each food with a non-`null` base. A managed tile is cleared instead: every `*Taken` is set to `0`.

| Input | Wild tile |
| --- | --- |
| `Base` | The biome's base value, plus whatever the tile's rivers add |
| `Percent` | The biome's Regeneration Percent, the same for all four foods |
| `FedOn` | Whether anyone fed on the tile this round |

`Base` sets how much regrows, the 10% floor and the cap. Wild land always recovers at the biome's values, whoever was last on it. A land tile's rivers are part of `Base`, so a riverbank regrows the Fish a Force took from it, which its biome alone would never give back, and regrows more of everything else than the dry ground beside it.

A tile was **fed on** this round if any Force ended its turn on it, or passed through it (the 20% draw), **whether or not there was anything left to take**. It depends on presence, not on food extracted.

Two rules, in order:

```
1. Regrow, every round:            Taken = MAX(0, Taken − Percent × Base)
2. Floor, only if nobody fed on it: Taken = MIN(Taken, 0.9 × Base)
```

- **Rule 1** gives back a fixed share of `Base` every round, whether or not the tile is being fed on, capped at `Base` (so `Taken` never goes below `0`). A bare tile regrows too, so a Force camping on it gets `Percent × Base` a round. Anything a stronger Player took above `Base` is paid off first, like any other `Taken`.
- **Rule 2** makes a tile nobody fed on this round recover to **at least 10% of `Base`**. It is a floor, not a replacement: the tile keeps whichever of the two leaves more food, so a biome that regrows more than 10% a round keeps its full regrowth.

`FedOn` is `FedOnRound` equal to the round that is ending, so nothing needs clearing for the next round. Amounts are in thousandths, and rounding always goes against the tile: the regrowth is rounded down and `0.9 × Base` is rounded up.

> **Why Rule 2 exists.** `Taken` is shared, but each Player measures it against their own yield. A stronger Player can eat a tile down past `Base`, to their own higher yield, and Rule 1 pays that surplus off before anything reappears at base values. Without Rule 2 a Player with lower values would see nothing on the tile for several rounds after the stronger Player left (at 10% a round, a surplus of 25% of `Base` takes three rounds to pay off). Rule 2 forgives the surplus once nobody is feeding there, so a Player with lower values can eat on the tile the very next round.
>
> **Why Rule 2 only applies when nobody fed on the tile.** Applied while a Force is still there, it would hand a stronger Player camping on the tile their surplus back every round: they eat down to their own yield, the floor puts the tile back to 10% of `Base`, and their whole surplus reappears for them. The surplus grows with tech (at +100% it is a whole tile's worth every round), which would break denial — scorched earth, stripping a tile ahead of an enemy, starving besiegers — against stronger Players. This is why `FedOnRound` is kept.
>
> **Why `Base` rather than the highest yield of any Player.** Regrowth and the floor are measured against `Base`. Measuring them against the highest yield any Player has would make every Player's land recover faster because of the best Player's tech.

### Worked examples

Illustrative values: a wild tile, Hunt `Base` 80, Regeneration Percent 10% (8 a round). Player **Default** has Hunt 80 (no modifiers); Player **Advanced** has Hunt 100 (+25%).

**Default, then Advanced.**

| Step | `Taken` | Default sees | Advanced sees |
| --- | --- | --- | --- |
| Untouched | 0 | 80 | 100 |
| Default takes 30 | 30 | 50 | 70 |
| Round end, fed on: regrow `30 − 8` | 22 | 58 | 78 |
| Default leaves; Advanced arrives and takes 30 | 52 | 28 | 48 |

The order of arrival makes no difference: had Advanced taken the first 30, every number would be the same.

**Default strips the tile; Advanced camps on it, then leaves.**

| Step | `Taken` | Default sees | Advanced sees |
| --- | --- | --- | --- |
| Default takes 80 | 80 | 0 | 20 |
| Round end, fed on: regrow `80 − 8` | 72 | 8 | 28 |
| Advanced arrives and takes 28 | 100 | 0 | 0 |
| Round end, fed on: regrow `100 − 8`, paying off Advanced's surplus | 92 | 0 | 8 |
| Advanced leaves; round end, nobody fed on it: `MIN(92 − 8, 0.9 × 80)` | 72 | 8 | 28 |
| Round end, nobody fed on it: regrow `72 − 8` | 64 | 16 | 36 |

Without Rule 2, the round after Advanced left would end at `Taken` 84 and Default would still see nothing.

**Owned tile.** The same tile owned by Advanced and unoccupied is managed: whatever was taken, its `Taken` is `0` at round end, so Advanced sees 100 and Default 80 every round.

### Accepted behaviour

- **A small Force can live on a wild tile indefinitely** by eating no more than the tile regrows: `Percent × Base` a round, per resource. For example, Hunt 30 sustains 3 a round at 10%, or 15 at 50%.
- **Staying on a tile does not deny it.** A bare tile still regrows `Percent × Base` every round, and whoever is on it gets that much. Denial comes from eating the regrowth as it arrives.
- **A stronger Player's surplus is paid off before a weaker Player sees food** for as long as someone keeps feeding there. A round left alone forgives it (Rule 2).
- **Recovery time depends on the percentage, not the size of the tile.** A bare tile left alone is back to full in about `1 ÷ Percent` rounds (10 rounds at 10%, 4 at 25%), and is never below 10% after its first round alone.
- **A base of `0`.** If a Player's modifiers give them a yield in a biome whose base is `0` (and not `null`), a wild tile regrows nothing: anything taken stays while the tile is fed on, and resets to `Taken = 0` after a round left alone.

## Worked example: Grassland

An untouched Grassland tile (Forage 40, Hunt 10, Fodder 100, Wood, Stone and Bone 4 each) with no river, a Player with no modifiers, and a Settlement of 100, so the civilian cap does not bind:

| | Tile toolbar shows | Available to a Force | A Settlement harvests per round |
| --- | --- | --- | --- |
| Forage | 40 | 40 | 40 |
| Hunt | 10 | 10 | 10 |
| Fodder | 100 | — | 100 |
| Wood, Stone, Bone | 4 each | — | 4 each |

A Settlement of 30 has three quarters of the 40 workers the tile needs, so it takes three quarters of each instead: Forage 30 and Hunt 7.5. The tile is managed, so it shows the same figures next round. The Player's own Forces standing on it eat from the Settlement's bank rather than the tile.

## What the Player is shown

- **The tile toolbar shows the Player's yield of all seven resources** on the selected tile, but only while one of their Observers can see it. `Taken` grows whenever anyone feeds, so disclosing it on an unwatched tile would reveal where other Players' Forces have been. On managed land every figure is the full yield, worded **per round** — on territory, what the Settlement harvests, population permitting. On wild land each food is `MAX(0, yield − Taken)`, worded **remaining**, and the materials, which nothing takes from wild land, are worded **if managed**. A resource the biome does not have is left out.
- **How long a tile can feed a set of Forces** is shown by the [support indicator](support-indicator.md).
- **A Settlement's harvest** appears nowhere in the game. What a Settlement harvested is recorded each Round but not shown yet — see [Records per round](../asset-banks.md#records-per-round).
- If a unit is on a tile that won't feed it, the player must be **alerted** (to move it, or at least warned if it cannot move).
- If a unit attempts to move into a tile that won't have enough food, the player should be warned.

## Formula for units which consume (and expand population)

```
Food Harvested = ROUNDUP( IF( People × Productivity Rate < Starting Food,
                              People × Productivity Rate,
                              Starting Food ), 0 )

Food Remaining on Tile (end of turn) = ROUNDUP( IF( People − Food Harvested > 0,
                                                    People − Food Harvested,
                                                    People × 0.25 ), 0 )

Remaining Energy (of population after collecting food) = People after growth × (1 − Energy to extract food)
```

---

# 2. Technical detail

Of the mechanics above, the parts with code today are the biome's base values and Regeneration Percent, the per-Player yield modifiers, the river bonus, the foods as Assets, managed and wild land, the Settlement harvest, the end-of-turn feed, the shared `Taken` amount, the end-of-round regrowth, and the tile toolbar. Terrain improvements, equipment chains, productivity rates, tile bonuses and the population formula have no schema, code or seed data yet — see [Not yet implemented](#not-yet-implemented).

## Database tables

Every amount — base values, flat modifiers, `Taken` — is stored as a `bigint` scaled by `ScaledAmount.Scale` (1,000), so a value of `400` is held as `400000` and a thousandth is the finest step. Modifier percentages use `ScaledPercent.Scale` (1,000 = 100%). Regeneration Percent is the exception: a plain `decimal(18,3)` fraction, so `0.25` is 25%.

| Schema | Table | Purpose |
| --- | --- | --- |
| `map` | `CampaignBiomes` | The biome catalogue: the base yield of each resource in the biome, and the share that regrows each round. Global, authored data — the same in every game. |
| `game` | `PlayerYieldModifier` | One modifier to one Player's yield for one resource in one biome or in all of them. Per game and per Player. |
| `game` | `CampaignMapDepletion` | What has been taken from a tile, by anyone, and the last round it was fed on. |
| `game` | `CampaignMap` | The tile. Names the biome whose values apply, the geography that decides whether it is water, the two river edges it owns (`SouthRiver`, `EastRiver`), and the ownership and occupation columns that make it managed or wild. |
| `game` | `PlayerCampaignMap` | The Player's view of the tile. What a Player is told about a tile joins through here. |
| `units` | `UnitInstances` | The Forces. Read for who is on which tile and how many individuals need feeding; written when starvation costs them. |
| `unitdesigns` | `CompiledUnitTemplate` | Read for each Force's food supply set and the quantity of it one individual needs — see [unit-support-and-supply.md](../units/unit-support-and-supply.md). |
| `assets` | `SupplySetAsset` | Read for what one ration costs in each Asset of a food set, which is what decides whether a thing on a tile is edible and how far it goes. |
| `assets` | `AssetBank`, `AssetBankBalance` | The Settlement banks a Force on its own territory eats from, and its own load — see [../asset-banks.md](../asset-banks.md). |
| `game` | `MapResourceInstance` | The patches standing on a tile. Read for what they hold; written when Forces eat one. |

### `map.CampaignBiomes` — the columns this feature uses

| Column | Type | Purpose |
| --- | --- | --- |
| `BiomeTypeId` | `int`, PK (`BiomeType` enum) | The biome. |
| `Name` | `nvarchar(50)` | Display name. |
| `IsWater` | `bit` | Decides which foods a tile offers: Fish on water, Forage and Hunt on land — and Fish too, on a land tile with a river. |
| `BaseForageValue` | `bigint`, nullable | Base Forage yield. Null means the biome does not have the resource at all, which no modifier can change. |
| `BaseHuntValue` | `bigint`, nullable | Base Hunt yield. Null as above. |
| `BaseFishValue` | `bigint`, nullable | Base Fish yield. Null as above. |
| `BaseRiverFishValue` | `bigint`, nullable | The Fish one Medium river edge adds to a tile of the biome; a Large edge adds double. Null means rivers add no Fish. A water biome must leave it null. |
| `BaseFodderValue` | `bigint`, nullable | Base Fodder yield — for animals, and nothing eats it yet. Null as above. |
| `BaseBoneValue`, `BaseWoodValue`, `BaseStoneValue` | `bigint`, nullable | The material yields — see [Material yields](#material-yields). Null as above. |
| `RegenerationPercent` | `decimal(18,3)`, nullable | The share of each food base that regrows on wild land at the end of every round, as a fraction. The same share for all four foods. |

`RegenerationPercent` is required, more than `0` and at most `1`, whenever the biome has any food base value; and must be null when it has none, since there is nothing to regrow. Both rules are enforced by `CampaignMapBiomeValidator`. A biome that is not paintable on the campaign map must have no Regeneration Percent at all.

### `game.PlayerYieldModifier`

| Column | Type | Purpose |
| --- | --- | --- |
| `Id` | `int`, PK | Surrogate key: the natural key includes the nullable `BiomeTypeId`, so it cannot be the primary key. |
| `GameId` | `int` | The Game. Implied by the Player, but carried so the game delete can purge these rows directly. |
| `PlayerId` | `int` | The Player whose yield is modified. |
| `SourceType` | `int` (`ModifierSourceType`: Technology, Specialist, Department) | What kind of thing granted the modifier, so every row it granted can be removed together when it is lost. |
| `SourceId` | `int` | The particular Technology, Specialist or Department. Not a foreign key: it points at a different table per source type. Technology grants modifiers; Specialists and Departments are not modelled. |
| `Resource` | `int` (`TileResource`) | Which of Forage, Hunt, Fish, River Fish, Fodder, Wood, Stone, Bone is modified. |
| `BiomeTypeId` | `int`, nullable (`BiomeType`) | The biome affected, or null for every biome. |
| `FlatValue` | `bigint` | A flat amount added to the yield. Negative for a penalty; `0` when the modifier has no flat part. |
| `PercentValue` | `bigint` | A percentage of the base added to the yield. Negative for a penalty; `0` when the modifier has no percentage part. |

- Check constraint `CK_PlayerYieldModifier_HasValue` — a row must carry a flat part, a percentage part, or both.
- Unique index `UX_PlayerYieldModifier_Player_Source_Resource_Biome` — one row per Player, source, resource and biome.
- Index `IX_PlayerYieldModifier_GameId` — the game delete's filter.

### `game.CampaignMapDepletion`

One row per tile that has ever been fed on, created on the first feed and kept thereafter — a row regrown or cleared back to `0` is reused the next time a Force feeds there. No navigation properties: the rows are read and written by tile id, never walked as an entity graph.

| Column | Type | Purpose |
| --- | --- | --- |
| `CampaignMapId` | `int`, PK, not generated | The tile. A tile has at most one depletion row, so the tile id is the key. |
| `GameId` | `int` | The Game. Implied by the tile, but carried so the game delete can purge these rows directly. |
| `ForageTaken` | `bigint`, default `0` | Forage taken from the tile, by anyone. Never negative. |
| `HuntTaken` | `bigint`, default `0` | Hunt taken from the tile, by anyone. Never negative. |
| `FishTaken` | `bigint`, default `0` | Fish taken from the tile, by anyone. Never negative. |
| `FodderTaken` | `bigint`, default `0` | Fodder taken from the tile. Always `0` today: nothing eats fodder until mounted units have food requirements. |
| `FedOnRound` | `int`, nullable | The last round a Force fed on the tile, or null when none ever has. Records presence, not food taken. |

- Check constraint `CK_CampaignMapDepletion_TakenNonNegative` — all four `*Taken` columns `>= 0`. Extraction can never take more than is available, and regrowth floors at `0`, so a negative amount could only be a defect.
- Index `IX_CampaignMapDepletion_GameId` — the game delete's filter.
- Foreign keys `FK_CampaignMapDepletion_CampaignMap_CampaignMapId` and `FK_CampaignMapDepletion_GameIndex_GameId`, both `NoAction`: `GameDeleteExecutor` removes these rows in its own hand-ordered step.
- Created by migration `20260916091723_CM-37_AddCampaignMapDepletion`.

### Columns read from the other tables

| Table | Columns used | Read for |
| --- | --- | --- |
| `game.CampaignMap` | `CampaignMapId`, `GameId`, `XCoord`, `YCoord`, `BiomeTypeId`, `CampaignMapGeographyTypeId`, `OwnedByPlayerId`, `OccupiedByPlayerId`, `OwnedBySettlementId` | The tile's biome (which base values apply), whether it is water (which foods it offers), the coordinates its river edges are keyed by, whether it is managed, and whose Settlement territory it is. |
| `game.CampaignMap` (neighbours) | `SouthRiver`, `EastRiver` | The tile's four edges, read through `ICampaignRiverReader` in one query however many tiles are asked about. |
| `units.UnitInstances` | `Id`, `GameId`, `PlayerId`, `CampaignMapTileId`, `BattleId`, `UnitTemplateId`, `HealthyCount`, `InjuredCount` | Which Forces feed, where, on what design, and how many individuals need feeding. The counts are written back by starvation. |

## Key code files

### The yield formula

| File | Role |
| --- | --- |
| [YieldValueCalculator.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Services/YieldValueCalculator.cs) | The one place the formula lives: `Yield = Base + Base × ΣPercent + ΣFlat`, with the summed percentage floored at −100% and the result floored at 0. Also `Available = MAX(0, Yield − Taken)`. Pure. |
| [PlayerYieldValueReader.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Services/PlayerYieldValueReader.cs) | Reads every biome's bases, River Fish included, and a Player's modifiers, and produces the Player's yield for each biome and resource. |
| [PlayerYieldValues.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Classes/PlayerYieldValues.cs) | The result: a yield per (biome, resource), or null where the biome does not have the resource. |
| [RiverSustenanceBonus.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Services/RiverSustenanceBonus.cs) | What a land tile's river edges add on top: +20% Forage, Hunt and Fodder per edge, and the River Fish it is given, doubled for a Large edge. The one place a null Fish becomes a number. Pure. |
| [RiverBonusValues.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Classes/RiverBonusValues.cs) | The percentage per river edge. `Default` holds the figure the game plays with; the food simulator can pass its own. |
| [ICampaignRiverReader.cs](../../../AscendantEmpire.Application/Features/Maps/CampaignMaps/Services/ICampaignRiverReader.cs) | Reads a tile's four river edges off the world map, in one query however many tiles are asked about. Shared with the map read. |
| [ManagedLand.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Classes/ManagedLand.cs) | Whether a tile is managed, from its ownership and occupation columns, and whose Settlement territory it is to a Player. |
| [CampaignTileTerrain.cs](../../../AscendantEmpire.Application/Features/Maps/CampaignMaps/Services/CampaignTileTerrain.cs) | Whether a tile is water, from its biome and its geography. |
| [ScaledAmount.cs](../../../AscendantEmpire.Application/Helpers/ScaledNumerics/ScaledAmount.cs) · [ScaledPercent.cs](../../../AscendantEmpire.Application/Helpers/ScaledNumerics/ScaledPercent.cs) · [ScaledResourceValue.cs](../../../AscendantEmpire.Application/Helpers/ScaledNumerics/ScaledResourceValue.cs) | Integer arithmetic in thousandths, and the conversion between a whole number as a user types it and the scaled value stored. `ScaledAmount.Divide` rounds down, which is what makes `0.9 × Base` round up. |

### Domain

| File | Role |
| --- | --- |
| [CampaignBiome.cs](../../../AscendantEmpire.Domain/Entities/Maps/CampaignMaps/CampaignBiome.cs) | The biome row, including the base yields and `RegenerationPercent`. |
| [PlayerYieldModifier.cs](../../../AscendantEmpire.Domain/Entities/Games/PlayerYieldModifier.cs) | One modifier row, with the reasoning for deriving the yield rather than storing it. |
| [CampaignMapDepletion.cs](../../../AscendantEmpire.Domain/Entities/Games/CampaignMapDepletion.cs) | The depletion row. |
| [TileResource.cs](../../../AscendantEmpire.Domain/Enums/Maps/TileResource.cs) | The seven tile yields, and `RiverFish`. `SustenanceResource` (the foods) and `MaterialResource` (the materials) are its subsets, numbered to match so either casts to it. |
| [SustenanceResource.cs](../../../AscendantEmpire.Domain/Enums/Maps/SustenanceResource.cs) | Forage, Hunt, Fish, Fodder — the foods a tile offers to eat, and the subset depletion tracks. |
| [ModifierSourceType.cs](../../../AscendantEmpire.Domain/Enums/Modifiers/ModifierSourceType.cs) | Technology / Specialist / Department. |
| [TechnologyYieldModifierGrant.cs](../../../AscendantEmpire.Domain/Entities/Technologies/TechnologyYieldModifierGrant.cs) | The yield modifiers discovering a technology grants. |
| [TileSupportLevel.cs](../../../AscendantEmpire.Domain/Enums/Maps/TileSupportLevel.cs) | Plenty / OneTurn / Insufficient / Exhausted. |

### Application — feeding and depletion

Pure and database-free apart from the readers, so the rules are tested on their own.

| File | Role |
| --- | --- |
| [SustenanceResourceAssets.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/SustenanceResourceAssets.cs) | The four Asset codes the foods are, and why Forage must never become a MapResourceType. |
| [SustenanceAssetReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/SustenanceAssetReader.cs) | Resolves those codes to Asset ids. |
| [SupplySetMembershipReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/SupplySetMembershipReader.cs) | What one unit of a supply set's need costs in each of its Assets — the prices a tile's food is valued at. |
| [FoodSource.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Classes/FoodSource.cs) · [FoodSourceKey.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Classes/FoodSourceKey.cs) | One thing on a tile that can be eaten: what it is, how much of its Asset is there, and what that Asset costs a ration. |
| [DepletionTaken.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/DepletionTaken.cs) | `GetTaken` / `SetTaken` — the one place a `SustenanceResource` is mapped to its `*Taken` column, so writers and readers cannot disagree. |
| [TileFoodSources.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileFoodSources.cs) | Builds the tile's sources: Forage and Hunt on land (Fish as well on a riverbank) and Fish on water, each at `MAX(0, yield − Taken)` with the tile's river bonus added to the yield, plus every MapResource patch on it whose Asset the required food set holds. |
| [FoodExtractionCalculator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/FoodExtractionCalculator.cs) | Splits a food need across the sources by what each one feeds, or strips them bare and reports the shortfall. |
| [ShortfallAllocator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/ShortfallAllocator.cs) | Spreads a tile's shortfall across its Forces in proportion to what each needed. |
| [ProportionalSplitter.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/ProportionalSplitter.cs) | Largest-remainder split in thousandths, used for both splits above, so the parts sum exactly to the total. |
| [FoodConsumptionService.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/FoodConsumptionService.cs) | Spends what was eaten: `*Taken` for the biome, an instance's quantity for a patch. Never saves. |
| [CarriedFoodConsumptionService.cs](../../../AscendantEmpire.Application/Features/Assets/Services/CarriedFoodConsumptionService.cs) | Feeds a Force from the Settlement banks in its reach (`ConsumeFromSettlementsAsync`) before the tile, and from its own load (`ConsumeAsync`) after it, own cargo bank before a Unit sharing its network. Never saves. |
| [RationLeveller.cs](../../../AscendantEmpire.Application/Features/Assets/Services/RationLeveller.cs) | How much of each banked or carried Asset is eaten: they are levelled against each other in rations, not in quantities. |
| [WaterLineAllocator.cs](../../../AscendantEmpire.Application/Features/Assets/Services/WaterLineAllocator.cs) | The water-line arithmetic both axes of levelling use — Assets against each other, and one Asset across the banks holding it. |
| [PatchFoodQuantity.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/PatchFoodQuantity.cs) | Converts between a patch's own units and the Assets eaten from it. Pure. |
| [TileFoodStockReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileFoodStockReader.cs) | What the patches on a set of tiles hold for a Player, their yield switches resolved. |
| [TileRegenerationCalculator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileRegenerationCalculator.cs) | The two regrowth rules, and nothing else. Pure. `_REFILL_DIVISOR = 10` is the 10% floor, expressed as the divisor taken off `Base`. |
| [IBiomeRegenerationValueReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/IBiomeRegenerationValueReader.cs) · [BiomeRegenerationValueReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/BiomeRegenerationValueReader.cs) | Reads every biome's four food bases and Regeneration Percent in one projection. Shared by the end-of-round regrowth and the support forecast, so the forecast regrows a tile by exactly what the round end will. |
| [BiomeRegenerationValues.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Classes/BiomeRegenerationValues.cs) | One biome's `Percent` and four bases, with `GetBaseValue(resource)` mapping a resource to its column. |

### Application — the Settlement harvest

| File | Role |
| --- | --- |
| [HarvestSettlementTerritory.cs](../../../AscendantEmpire.Application/Features/Turns/Services/TurnPipeline/Campaign/StartRound/HarvestSettlementTerritory.cs) | Start of round: harvests every Settlement's managed territory into its bank. |
| [SettlementTileHarvestCalculator.cs](../../../AscendantEmpire.Application/Features/Settlements/Classes/SettlementTileHarvestCalculator.cs) | What a Settlement's tiles would yield fully worked, who works them, and what that brings in. Pure, and shared with the [food simulator](../food-simulator.md). |
| [SettlementHarvestCalculator.cs](../../../AscendantEmpire.Application/Features/Settlements/Classes/SettlementHarvestCalculator.cs) | `yield × MIN(1, workers ÷ requirement)` per tile and resource. Pure. |
| [SettlementWorkAllocation.cs](../../../AscendantEmpire.Application/Features/Settlements/Classes/SettlementWorkAllocation.cs) | Places a Settlement's workers on its own tile and the player's in order, then on the best other tiles by food per worker. Pure. |
| [PlayerLabourRequirementReader.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Services/PlayerLabourRequirementReader.cs) | A Player's labour requirement per biome: `LabourRequirement` with their `PlayerLabourModifier` rows applied. |

### Application — the turn pipeline

| File | Role |
| --- | --- |
| [Gathering.cs](../../../AscendantEmpire.Application/Features/Turns/Services/TurnPipeline/Campaign/EndTurn/Gathering.cs) | End of turn: feeds the Player's Forces from the banks in their reach, then the tile, then their own loads. Runs at `EndCampaignTurnProcessOrder.Gathering` (10000), first of the end-of-turn processes. |
| [RegenerateTileSustenance.cs](../../../AscendantEmpire.Application/Features/Turns/Services/TurnPipeline/Campaign/EndRound/RegenerateTileSustenance.cs) | End of round: clears every managed depleted tile and regrows every wild one. Runs at `EndCampaignRoundProcessOrder.RegenerateTileSustenance` (15000). |
| [EndCampaignRoundProcessOrder.cs](../../../AscendantEmpire.Application/Features/Turns/Services/TurnPipeline/Campaign/EndRound/EndCampaignRoundProcessOrder.cs) | Where the position in the end-of-round sequence is declared. |
| [StarvationUnderfedForceResolver.cs](../../../AscendantEmpire.Application/Features/Units/Services/StarvationUnderfedForceResolver.cs) | The `IUnderfedForceResolver` in use: kills and wounds individuals that went short, and destroys an emptied Force. Stages writes, never saves. |
| [StarvationCasualtyCalculator.cs](../../../AscendantEmpire.Application/Features/Units/Services/StarvationCasualtyCalculator.cs) | What a Force loses to a turn without enough food, and which of its individuals the loss comes out of. |
| [GameDeleteExecutor.cs](../../../AscendantEmpire.Application/Features/Game/Executors/GameDeleteExecutor.cs) | Purges the Game's depletion and modifier rows in its hand-ordered delete. |

### Application — reads

| File | Role |
| --- | --- |
| [GetTileSustenanceHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Handlers/GetTileSustenanceHandler.cs) | The Player's yield on one tile, for the tile toolbar. Refuses any tile outside live sight. |
| [TileFoodDisclosureReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileFoodDisclosureReader.cs) | The tile's sources priced for the toolbar instead of the feed: discovered patches only, at the Player's estimate — see [support-indicator.md](support-indicator.md#what-the-toolbars-figure-means). |
| [GetTileSupportLevelsHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Handlers/GetTileSupportLevelsHandler.cs) | Every observed tile's support level for a selection of Forces, for the hover marker. |
| [TileSupportEvaluator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileSupportEvaluator.cs) | Works out tiles' support levels in a fixed number of queries, however many tiles are asked about. |
| [TileSupportForecaster.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileSupportForecaster.cs) | Plays feed → regrow forward against a detached copy of the depletion row, or on the Player's own managed land divides the food in reach by the need — see [support-indicator.md](support-indicator.md). |

### Authoring and seeding the biome catalogue

| File | Role |
| --- | --- |
| [CampaignMapBiomeValidator.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Validators/CampaignMapBiomeValidator.cs) | The rules tying `RegenerationPercent` to having food, and to being paintable. |
| [AddCampaignMapBiomesHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Handlers/AddCampaignMapBiomesHandler.cs) · [UpsertCampaignMapBiomesHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Handlers/UpsertCampaignMapBiomesHandler.cs) · [GetCampaignMapBiomesHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Handlers/GetCampaignMapBiomesHandler.cs) | Write and read the catalogue. The writers scale the whole numbers a user enters by 1,000 through `ScaledResourceValue.ToRaw`. |
| [BiomeSeedData.cs](../../../AscendantEmpire.Application/Features/DatabaseSeeding/SeedData/BiomeSeedData.cs) | The initial `map.CampaignBiomes` values applied by the database seed, held as plain whole numbers and scaled by the upsert handler. |
| [MapExportExecutor.cs](../../../AscendantEmpire.Application/Features/Maps/MapGallery/Executors/MapExportExecutor.cs) · [MapImportExecutor.cs](../../../AscendantEmpire.Application/Features/Maps/MapGallery/Executors/MapImportExecutor.cs) | Carry the biome yield values in and out with an exported map. |

## API

| Endpoint | Action | Contracts |
| --- | --- | --- |
| `GET biomes/campaign-map` | `GetCampaignMapBiomesAsync` | Read the biome catalogue, yields included. Open, so the Map Editor can show it as a read-only reference table. |
| `PUT biomes/campaign-map` | `UpsertCampaignMapBiomesAsync` | Upsert biomes — how yields are edited. Requires the `EntitySetupTool` permission. |
| `GET campaign-map/player/tiles/{x}/{y}/sustenance` | `GetTileSustenanceAsync` | `TileSustenance` (backend), `ITileSustenance` / `DTTileSustenance` (frontend) |
| `GET campaign-map/player/tiles/support?forceIds=1&forceIds=2` | `GetTileSupportLevelsAsync` | `TileSupportLevels` (backend), `ITileSupportLevels` / `DTTileSupportLevels` (frontend) |

The first two are on [BiomesController.cs](../../../AscendantEmpire.Api/Controllers/BiomesController.cs), the last two on [CampaignMapController.cs](../../../AscendantEmpire.Api/Controllers/CampaignMapController.cs). The campaign-map reads take the game and the Player from the game token: a Player's yields, Forces and sight are their own, and only the Force selection is the caller's to say. A Player's yields are never returned as such; they reach the client only as the figures on a tile.

## Frontend

| File | Role |
| --- | --- |
| [Biome.ts](../../../AscendantEmpire.AscendantEmpireUI/src/types/map/Biome.ts) | The biome contract, including `regenerationPercent` and each `base*Value`. |
| [biomesApi.ts](../../../AscendantEmpire.AscendantEmpireUI/src/api/biomesApi.ts) · [useCampaignMapBiomes.ts](../../../AscendantEmpire.AscendantEmpireUI/src/hooks/useCampaignMapBiomes.ts) | The catalogue reads and writes, shared by the game, the Map Editor and the Entity Setup Tool. |
| [BiomeManagerDialog.tsx](../../../AscendantEmpire.AscendantEmpireUI/src/features/entitysetuptool/components/BiomeManagerDialog.tsx) | Where a designer edits each biome's yields and Regeneration Percent, in the Entity Setup Tool. |
| [BiomeListDialog.tsx](../../../AscendantEmpire.AscendantEmpireUI/src/features/mapgallery/components/BiomeListDialog.tsx) | The Map Editor's read-only table of the catalogue, for looking up what a biome yields while drawing a map. |
| [regenerationPercent.ts](../../../AscendantEmpire.AscendantEmpireUI/src/util/regenerationPercent.ts) | Converts between the percentage a designer types and the fraction stored. |
| [tileSustenanceApi.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/api/tileSustenanceApi.ts) | The tile yield read, and the `TileSupportLevel` string union. |
| [tileSupportApi.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/api/tileSupportApi.ts) | The per-selection support-level read. |
| [useTileSustenance.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/hooks/useTileSustenance.ts) | Caches one tile's figures; refetched on window focus, invalidated on turn end and on a force step. |
| [useTileSupportLevels.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/hooks/useTileSupportLevels.ts) | Asks once per selection, so hovering the map is a lookup rather than a request per tile. |
| [TileToolbar.tsx](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/TileToolbar.tsx) | Shows the selected tile's food total, Fodder, Wood, Stone and Bone, worded per round on managed land and as remaining (food) or if managed (materials) on wild land, and its support level. |
| [TileSupportMarker.tsx](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/TileSupportMarker.tsx) | The hover marker on the map. |
| [number.ts](../../../AscendantEmpire.AscendantEmpireUI/src/util/number.ts) · [formatSupportTurns.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/formatSupportTurns.ts) · [tileSupportLevelClass.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/tileSupportLevelClass.ts) | Formatting, and the colour a support level is shown in. |

## Tests

- `AscendantEmpire.Tests/Features/Maps/Biomes/` covers the formula (`YieldValueCalculatorTests`), the river bonus (`RiverSustenanceBonusTests`), the reader (`PlayerYieldValueReaderTests`), the biome rules (`CampaignMapBiomeValidatorTests`), the modifier constraints (`PlayerYieldModifierConstraintTests`) and the toolbar read (`GetTileSustenanceHandlerTests`).
- `AscendantEmpire.Tests/Features/Maps/Depletion/` covers the managed/wild derivation (`ManagedLandTests`), the arithmetic (`DepletionTakenTests`, `TileFoodSourcesTests`, `FoodExtractionCalculatorTests`, `ShortfallAllocatorTests`, `TileRegenerationCalculatorTests`, `TileSupportEvaluatorTests`, `TileSupportForecasterTests`, `GetTileSupportLevelsHandlerTests`), the spending (`FoodConsumptionServiceTests`) and the check constraint (`CampaignMapDepletionConstraintTests`).
- `AscendantEmpire.Tests/Features/Assets/` covers banked and carried food (`WaterLineAllocatorTests`, `RationLevellerTests`, `CarriedFoodConsumptionServiceTests`).
- `AscendantEmpire.Tests/Features/Settlements/SettlementHarvestCalculatorTests` covers the harvest take.
- `AscendantEmpire.Tests/Features/Turns/Services/TurnPipeline/` covers the processes: `GatheringTests`, `HarvestSettlementTerritoryTests` and `RegenerateTileSustenanceTests` (which rows are read, that a managed tile is cleared and an occupied one regrows as wild, that a `null` base is skipped, the warnings for missing tiles and biomes, and what is saved).

## Process flow

### Authoring a biome's yield

1. A designer edits the biome in the Entity Setup Tool's `BiomeManagerDialog`, entering base values as plain whole numbers and Regeneration Percent as a percentage.
2. `PUT biomes/campaign-map` reaches `UpsertCampaignMapBiomesHandler`, which runs `CampaignMapBiomeValidator` — including the rules tying `RegenerationPercent` to having food.
3. The handler scales each base value by 1,000 (`ScaledResourceValue.ToRaw`) and writes the row. `RegenerationPercent` is stored as the fraction it is.
4. `BiomeSeedData` applies the same values through the same idempotent upsert when the database is seeded, so seeded and hand-edited biomes cannot diverge in scale.

### Reading a Player's yield

1. A caller that needs a Player's yields — the end-of-turn feed, the tile toolbar, the support indicator, the Settlement harvest — asks `IPlayerYieldValueReader` once, on the same `DbContext`.
2. It reads every biome's bases, River Fish included, and every modifier belonging to that Player. A Player holds few enough modifiers that they are summed in memory, which also keeps the "all biomes" rows (a null `BiomeTypeId`) simple: one row counts towards every biome.
3. Per (biome, resource) it sums the applicable `FlatValue` and `PercentValue` and calls `YieldValueCalculator.CalculateEffectiveValue`: a null base stays null; the summed percentage is floored at −100% and applies to the base alone; the result is floored at 0.
4. For a food, the caller then adds the tile's own rivers through `RiverSustenanceBonus.Apply`, passing the Player's `RiverFish` value for the biome and reading the rivers with `ICampaignRiverReader`. That is per tile rather than per (biome, resource), so it happens at the call site and not in the reader, whose values are read once for the whole map. The percentage therefore applies to the Player's yield and compounds with their own modifiers, rather than summing into their total the way two modifiers do.
5. Nothing is stored. Losing a source is just deleting its rows by (`SourceType`, `SourceId`), and the next read produces the new yield — there is no running total to unwind.

### Harvesting, at the start of the round (`HarvestSettlementTerritory`)

Each Settlement takes `yield to the owner × MIN(1, workers ÷ labour requirement)` per managed territory tile not in a Battle, for each of the seven resources, and banks it. Nothing is written to the tile. The step by step is "Harvest" in [../settlements.md](../settlements.md#harvest).

### Feeding, at the end of a Player's turn (`Gathering`)

1. The turn pipeline runs `Gathering` first among the end-of-turn processes. A context with no Player id is refused: feeding every Player's Forces in the Game would be far worse than doing nothing.
2. Read the Player's Forces in the Game that still have individuals (healthy + injured > 0) and are not on a Battle Map, with the food set and quantity compiled onto each one's template. Forces in a Battle are fighting rather than foraging, which is also what delivers "only one side feeds from a tile"; a design that states no food need is dropped here, since it eats nothing.
3. Each remaining Force's need is `individuals × quantity`, in rations.
4. Read the distinct tiles those Forces stand on — biome, geography, coordinates, ownership and occupation — their rivers, and the tracked `CampaignMapDepletion` rows for them.
5. Read, once for the whole feed: the Player's yields (`IPlayerYieldValueReader`), the Asset each biome food is (`ISustenanceAssetReader`), what each named food set prices its Assets at (`ISupplySetMembershipReader`), and what the patches on those tiles hold (`ITileFoodStockReader`).
6. Work out each tile's Settlement territory to this Player through `ManagedLand.SettlementTerritoryOf`. Every Force on its own Settlement territory eats from that Settlement's bank and then its network first, through `ICarriedFoodConsumptionService.ConsumeFromSettlementsAsync`.
7. Per tile, in tile-id order:
   1. A tile that is Settlement territory, or whose Forces the banks fed in full, is left alone: what the banks could not cover is carried to the load.
   2. Otherwise a tile never fed on is given a depletion row, and per food set, in set-id order — the Forces share a tile rather than a ration, so a later group sees what an earlier one took:
      1. `TileFoodSources` builds the sources — Forage and Hunt on land, Fish on water, and Fish on land too where the tile has a river, each at `MAX(0, yield − Taken)` with the tile's river bonus added first, plus every patch whose Asset this set holds. A resource the tile does not have is left out entirely, which is not the same as one present but stripped, which is offered at 0. An Asset the set does not hold is not food.
      2. `FoodExtractionCalculator` splits what is left of the need across the sources in proportion to how many individuals each can feed; or, when they cannot cover it, takes everything and reports the rest as the shortfall.
      3. `ShortfallAllocator` splits that shortfall across the group's Forces by what each needed, so every Force in it goes equally short.
   3. `FedOnRound` is set to the current round whether or not anything was taken: the marker records presence.
8. `IFoodConsumptionService` spends each tile's whole take — `*Taken` for the biome, instance quantities for the patches.
9. Every Force still short now eats its own load, through `ICarriedFoodConsumptionService.ConsumeAsync`. A Force eats its own cargo bank before a Unit sharing its `NetworkKey` is asked for anything, and within each of those its edible Assets are levelled against each other **in rations** rather than in quantities, so it runs out of everything at once instead of running out of its staple while a delicacy rides along. What a load covers comes off that Force's shortfall, so a Force whose cargo filled the gap takes no casualties at all.
10. The per-Force need, food and shortfall go to `IUnderfedForceResolver` **before** the save, so the casualties commit in the same batch as the depletion that caused them — a turn can never take the food without the losses, or the losses without the food.
11. `SaveChangesAsync`, then one log line with the totals fed, eaten out of Settlement banks, eaten out of loads, and short.

### Regrowth, at the end of the round (`RegenerateTileSustenance`)

Runs once per Game after every Player's turn — after `HealTroops` (the wounded recover first) and before `EvaluateVictoryConditions` (which judges the state everything else leaves behind). It writes to exactly one table, and to only the four `*Taken` columns of it. It reads no Player's values — managed land is cleared and wild land regrows at the biome's values — which is why it is a per-Game process rather than a per-Player one.

1. Read the Game's tracked `CampaignMapDepletion` rows with any `*Taken` above `0`. A row already at `0` has nothing to regrow whether or not it was fed on, and is left in place to be reused. Nothing taken anywhere in the Game means there is nothing to do, and the process returns.
2. Read the coordinates, biome, water facts, ownership and occupation of each of those tiles, as scalars, then their four river edges in one call through `ICampaignRiverReader`. A Game whose geometry cannot be read is logged and the tiles regrow against their biomes alone, rather than the round failing to end.
3. Read every biome's bases and Regeneration Percent through `IBiomeRegenerationValueReader`.
4. Per row, in `CampaignMapId` order:
   1. A tile or biome that cannot be found is a data defect. It is logged as a warning and skipped — failing here would stop the round from ending at all.
   2. A managed tile has every `*Taken` set to `0`, and nothing else below applies to it.
   3. A wild tile whose biome has no Regeneration Percent is skipped with a warning. Something was taken, so the biome has a food base, and the validator requires a Percent wherever there is one: this is data saved before that rule existed, and re-seeding fixes it.
   4. `fedOn` is `depletion.FedOnRound == context.CurrentRoundNumber`.
   5. For each of the four foods, `Base` is the biome's value with the tile's rivers added (`RiverSustenanceBonus.Apply`). A `null` `Base` means the tile does not have the resource, so nothing regrows and its `Taken` is **set to 0** — anything standing against it was taken while the tile still had it, from a river since removed from the map, and clearing it stops the stale amount being subtracted if the river is ever drawn back. Where the rivers could not be read at all, nothing is cleared: an unread geometry must not be mistaken for a river that went away. Otherwise `TileRegenerationCalculator.Regenerate(taken, base, percent, fedOn)` returns the new amount and `DepletionTaken.SetTaken` writes it back:
      - **Rule 1** subtracts `floor(Base × Percent)` from `Taken`, floored at `0`.
      - **Rule 2**, only when `fedOn` is false, also caps `Taken` at `Base − floor(Base ÷ 10)`, and the tile keeps whichever of the two leaves less taken.
5. `SaveChangesAsync`, then one log line with the number of tiles regrown.

Feeding always happens before the round's regrowth, whatever the turn order, so `feed → regrow → feed` holds for every Player — which is why the support forecast can play the same two steps forward and get the same answer.

### Showing it to the Player

1. Selecting a tile calls `GET campaign-map/player/tiles/{x}/{y}/sustenance`.
2. `GetTileSustenanceHandler` checks the tile is in the Player's **live sight** through `IFieldOfViewService` — the same rules the live map read uses. An unwatched tile answers `isObserved: false` with no values, as a success rather than an error.
3. For a watched tile it reads the Player's yields and whether the tile is managed. On managed land every figure is the yield; on wild land it reads the tile's `Taken` and returns `MAX(0, yield − Taken)` for each food. Materials are the yield on either. A resource the biome does not have is null. `isManaged` says which, so the toolbar can word the figures.
4. The same response carries the tile's `SupportLevel` from `ITileSupportEvaluator` with no requested Forces, so the level reflects only the Player's own Forces already standing there.
5. Selecting Forces calls `GET campaign-map/player/tiles/support` once for the whole selection, so hovering the map is a client-side lookup. A requested Force the Player does not own is refused rather than quietly ignored.

## What differs per Player

Technology is the one source that grants a modifier, so two Players differ on the same tile exactly as far as their discovered technologies do. Everything else below is still the same for everyone.

### Where a Player's yield can differ

| Stage | Differs per Player | State |
| --- | --- | --- |
| Biome base | No — global catalogue data | Built |
| `PlayerYieldModifier` (flat and percentage) | Yes — per resource, per biome or every biome | Built; Technology writes rows |
| River bonus | The Fish, yes — through `RiverFish` modifiers. The percentage, no — fixed in `RiverBonusValues.Default` | Built |
| `Taken` | No — shared by every Player on the tile | Built |
| Regrowth | No — biome base (plus river), on wild land only | Built |
| What a Force draws | Designed: gathering bonuses reduce the draw | Not built |
| What a Settlement harvests | Yes — the owner's yield | Built |

### The levers

| Lever | Scope | State |
| --- | --- | --- |
| Technology modifier | Empire-wide | Built. Authored in `technology.TechnologyYieldModifierGrant`, and reconciled onto rows with `SourceType = Technology` and `SourceId` the technology's id by `IPlayerTechnologyYieldModifierService`. A grant names one resource, in one biome or in all of them. |
| Specialist and Department modifiers | Empire-wide | Neither is modelled. |
| Settlement-scoped modifiers | One Settlement's territory | Needs a `SettlementId` scope on `PlayerYieldModifier`. |
| Force gathering bonuses | One Force's draw | Designed in [Depletion rules](#depletion-rules); not the same thing as a modifier, since it lowers the draw rather than raising the tile. |
| Terrain improvements (Irrigation, Farm) | The tile an owner improves | No schema; see [infrastructure.md](infrastructure.md). |
| Equipment chains and productivity rate | — | No schema. |
| Labour modifier | The workers a tile needs, per biome or every biome | `PlayerLabourModifier` is read by the harvest; nothing grants rows yet. |

Never per Player: biome bases, Regeneration Percent, the percentage a river edge adds, and Oasis and Reef.

### Interactions to know

- **Null and `0` are different bases.** No modifier gives a biome a resource whose base is null; a base of `0` can be raised. A Technology that opens Hunt in a biome needs that biome's Hunt to be `0`. River Fish is the one exception to null staying null.
- **The river compounds; modifiers add.** Two modifiers' percentages sum, while the river's percentage is applied to the Player's yield after them.
- **`Taken` is shared, on wild land.** A Player with stronger modifiers can strip a wild tile past a weaker Player's yield, who then sees nothing until regrowth brings `Taken` back below it.
- **Fodder is modified and harvested but not eaten.** A Settlement banks it; nothing consumes it, since `mount-fodder` is a `Fuel` supply set.

## Not yet implemented

Nothing in the codebase yet corresponds to:

- **Supply caravans and depots** extending a Force's bank reach beyond Settlement territory. Until they exist, a Force on its own structure- or enclosure-held land reaches no bank.
- **Occupation**: nothing writes `OccupiedByPlayerId` yet, so a Force on another Player's managed land feeds as on wild land, and what it takes is cleared at round end. Who holds a tile, and what an occupier may take from it, is in [tile-ownership.md](tile-ownership.md).
- **Support Agreements**: an ally's territory puts no bank in reach.
- **Passing through** a tile drawing 20% of a Force's need, and marking the tile fed on. The tiles passed through are in the unit's movement history; the draw needs its own ordering rules against the end-of-turn feed.
- **`UNIT_HARVEST_CAP`**, and pillaging to exceed it.
- **Scorched earth**, including what it sets `Taken` to.
- **Force gathering bonuses** reducing what a Force draws from a tile.
- **Fodder** for mounted units: a body's fuel set is compiled onto its template alongside its food, but nothing spends fuel yet.
- **Patch growth in the forecast**: the support forecast does not model a MapResource's regrowth, so it counts a patch as a stock that only ever falls.
- **Settlements harvesting patches**: a Settlement's harvest takes only the biome yield.
- **Hidden Forces**: a hidden Force feeding raises the shared `Taken`, which signals that it is there.
- **Telling the Player**: individual counts simply drop when a Force starves; nothing is raised in the notifications panel yet.
- **Terrain improvements** — Irrigation (+50%) and Farm with crop (+300%). There is no terrain improvement entity, table or enum; see [infrastructure.md](infrastructure.md).
- **Equipment bonus chains** — best-in-category selection across machinery, plough animals, hoes, fertilizers and pesticides.
- **Productivity rate** — the food one individual can collect per Action (FORAGE at 1.05).
- **Tile bonuses** — Oasis on desert and Reef on coastal, each +100% food.
- **The population formula** — food harvested, food remaining and remaining energy for units that consume and expand population.
- **Settlement-scoped modifiers.** `PlayerYieldModifier` has no `SettlementId` scope yet.
- **Specialist and Department modifiers** — `ModifierSourceType` names them, but neither is modelled, so Technology is the only source that writes rows.
