# Depletion of resources

Part of the [Campaign Map](README.md) design. How a depleted tile regrows is in
[replenishment.md](replenishment.md).

---

# 1. Conceptual overview

A unit moving onto or through a tile depletes some of its resources (typically via scavenging),
scaled by unit size. Enough scavenging — too large a unit, too many units passing through, or units
lingering — drives the available amount to **0**.

The purpose of these mechanics:

- Force **nomadic behaviour** early-game (until food technology improves, or a food-rich location
  is found).
- Make **supply chains** more important (especially after the early game).
- Make **raiding** of settlements more likely than conquering in the early game.
- Add pressure on both the besieged and the besieging.
- Make "Stacks of Death" less likely, or harder to supply.
- Enable **scorched earth, salting, and cavalry rushes** (à la the Mongols).

## Tracking

A tile's depletion state is held in `game.CampaignMapDepletion`, one row per tile that has been fed
on, keyed by the game tile's `CampaignMapId`. The row is created the first time a Force feeds on the
tile and persists between turns; a tile with no row has had nothing taken. A Player's view joins to
it on `PlayerCampaignMap.CampaignMapId`.

## Managed and wild land

Only **wild** land depletes. A tile is **managed** when `OwnedByPlayerId` is set and `OccupiedByPlayerId` is null, by any route of ownership (Settlement territory, a structure, enclosure); every other tile is wild. Nothing new is stored: `ManagedLand` derives it from the two columns.

| | Managed | Wild |
| --- | --- | --- |
| Depletion | None. `Taken` is not written by the Settlement harvest, and whatever the owner's own Forces take off a non-territory tile is cleared at round end | `Taken` accrues and `FedOnRound` is set, as below |
| End of round | Every `*Taken` is set to `0` | The two regrowth rules in [replenishment.md](replenishment.md), at the biome's values |
| Settlement harvest | Yes, if Settlement territory and no Battle is being fought on it | No |

An occupied tile starts its occupation full, is stripped by the occupier like any wild land, regrows at the biome's rate, and is cleared the first round-end after the occupation lifts.

**Every Force feeds the same way: the banks within its reach, then the tile unless a Settlement harvests it, then its own load.** Only then is it short. Two things vary by tile:

| Where the Force stands | Banks in reach | Eats the tile |
|---|---|---|
| Its own Settlement territory | That Settlement's bank, then the rest of its network | No — the Settlement already harvests it into that bank |
| Its own land held by a structure or enclosure | None | Yes; managed, so what is taken is cleared at round end |
| Wild land | None | Yes; depletes and regrows |

Bank reach is what makes connecting Settlements by road, river or coast worth it, so only Settlement territory gives it. Banks are drawn as `ICarriedFoodConsumptionService.ConsumeFromSettlementsAsync`, Assets levelled in rations as a load is. A Force on **another** Player's managed land feeds as on wild land, and what it takes is cleared at round end — a known gap until occupation is written.

## What a tile stores: the amount taken

A tile's depletion state is **Player-neutral**. For each sustenance resource (Forage, Hunt, Fish,
Fodder) the tile stores only **how much has been taken** from it, `Taken` (never below `0`), plus
`FedOnRound`, the last round anyone **fed on it** (see [Replenishment](replenishment.md)). A tile was
fed on this round when `FedOnRound` is the current round number, so the marker never needs resetting. It does not store an
amount remaining, because the amount remaining is different for every Player.

Each Player sees, and can extract, only what is left of **their own** effective value:

```
Available to a Player = MAX(0, [Player's Effective Value] − Taken)
```

- **Feeding** adds what was extracted to `Taken`. A Player can never extract more than is
  available to them.
- **Modifier changes** need no reconciliation. Effective values are read live, so a Player who
  gains or loses a modifier simply sees a different amount against the same `Taken`.
- **No Player is recorded** on the tile, and there is no hand-over calculation when a different
  Player arrives: every Player reads the same `Taken`.
- **Shown only on tiles in live sight.** The tile toolbar shows a Player their yield of all seven resources on the selected tile (`GET campaign-map/player/tiles/{x}/{y}/sustenance`), but only while one of their Observers can see it. `Taken` grows whenever anyone feeds, so disclosing it on an unwatched tile would reveal where other Players' Forces have been. On wild land each food resource shows as `MAX(0, effective − Taken)`, worded as **remaining**; on managed land every figure is the full yield, worded **per round**, since whatever is taken there is cleared at round end. The response's `isManaged` says which. Wood, Stone and Bone are never taken — only a Settlement's harvest collects them — so theirs is the yield on either, worded **if managed** on wild land. A resource the biome does not have is left out.

A Player with a higher value can therefore reach food a weaker Player cannot. Once a weaker Player
has stripped a tile, a stronger Player still finds their surplus on it.

> **Why an absolute amount rather than a percentage.** Storing a fraction remaining
> (`fraction × own value`) would make a stronger Player's advantage "more yield from the same
> animals", and a tile emptied by anyone would be empty for everyone. Storing the amount taken gives
> the stronger Player a reserve the weaker Player cannot touch, which is the advantage tech is meant
> to buy. Converting a Player's *view* into another Player's view (rather than storing a neutral
> amount) is order-dependent and leaks food on every hand-over, so it is avoided.

## Scenario — a unit moves onto a tile

Suppose Empire A has tech improvements raising their Grassland Hunt to 200, and moves a 100-man unit
onto an untouched grassland tile. The tile's `Taken` is `0` for every resource, so Empire A sees:

| | Forage | Hunt | Fish | Fodder |
| --- | --- | --- | --- | --- |
| Available to Empire A | 400 | 200 | 0 | 1000 |

At end of turn, the unit needs 100 rations — 100 individuals, one ration each, as its design's body
states. On land the tile's own sources are Forage and Hunt — and Fish too where a river runs along one
of the tile's edges, see [food-yield.md](food-yield.md#rivers); on water it is Fish alone. Fodder is
for animals and is not eaten by men. Both Assets cost 1.0 a ration in this unit's food set, so the
tile feeds `400 + 200 = 600`, and the need is split in proportion to what each source feeds: `2/3 × 100
= 66.667` is taken from Forage and `1/3 × 100 = 33.333` from Hunt. The split is in thousandths, with
any thousandth left over by rounding going to the source whose share lost the most, so the amounts
taken always sum exactly to the need:

| | Forage | Hunt | Fish | Fodder |
| --- | --- | --- | --- | --- |
| Taken (stored on the tile) | 66.667 | 33.333 | 0 | 0 |
| Available to Empire A | 333.333 | 166.667 | 0 | 1000 |
| Available to a Player on base values (Hunt 100) | 333.333 | 66.667 | 0 | 1000 |

Had the tile fed fewer than 100, the unit would take everything and go short by the rest.

Had a berry patch been standing on the tile, it would have been a source alongside the biome's two,
because its Berries is in the same food set. Although technically an Asset can be consumed at a variable rate per Asset, in practice we are keeping it simple at 1 unit = 1 ration. So a patch holding 200 would feed 200 and bear a quarter of the need, and the quarter it bore would come off its own quantity rather than off the tile's `Taken`.

## Depletion rules

- Resources are **gathered at the start of the round**, and units and settlement populations are **fed at the end of the round**. A settlement harvests its territory into its bank and its population eats out of that bank — see "Harvest" in [../settlements.md](../settlements.md#harvest).
- `Gathering` feeds a player's Forces at the **end of that player's turn**, off the tile each one stands on, by the calculation in this document — except on the player's own managed land, where it feeds them from the Settlement banks first (see [Managed and wild land](#managed-and-wild-land)). The harvest writes nothing to a tile, so a Force on wild land finds it as it was left. Feeding populations is the part that is not built.
- An occupied territory tile is wild, so the occupier depletes it and the Settlement harvests nothing from it.
- A unit **passing through** a tile (not ending its turn there) consumes **20%** of its food needs
  from that tile, leaving less to deduct on the tile it ends on.
- There is a maximum a unit can harvest per tile (`UNIT_HARVEST_CAP`), regardless of availability.
- **Pillaging** a tile (consuming the unit's turn) harvests more than `UNIT_HARVEST_CAP` allows,
  feeding the unit for multiple turns and depleting the tile.
- **Scorched earth** sets all resource quantities on the tile to `0`. The unit on the tile is fed
  for that turn, but the extra resources are *not* added to the unit's supply.

> TODO: Decide how scorched earth sets `Taken`. To leave the tile bare for every Player it must be at
> least the highest effective value any Player has for that tile.

**Consumption per Unit (within a Force):** if `[Food Required] > 0`,
`Σ([Number of individuals] × [Food requirements of Unit Base])`.

**Force gathering bonuses** (e.g. a forager specialist attached to a Command) reduce the food the
Force draws from the tile. They do **not** raise the tile's maximum. For example, a 100-man Force
with a forager worth 10 needs only 90 food from the tile.

## End-of-turn calculation

- Pull tiles that recently had a unit, or are within a settlement zone, from the index table.
- Add up all Action bonuses for the empire (e.g. FORAGE, HUNTING).
- For each unit, calculate food required (based on individuals and the food requirement of their
  base, plus attached specialists). A man = 1 food; a mounted man = 1 food + 2 fodder.
- Add each Force's extraction to the tile's `Taken`, and mark the tile as fed on this round.

Today this is the end-of-turn `Gathering` process. It feeds the Player's Forces that are not in a
Battle (so only one side ever feeds from a tile) from the tile each ends its turn on. A Force's need
is its individuals — healthy and injured alike — times the quantity its design's body states, compiled
onto its template; a design that states none eats nothing. The Forces on a tile are fed by food set,
and a shortfall is spread across them in proportion to what each needed. Each Force's need, food and
shortfall is handed to `IUnderfedForceResolver`, the seam for the consequences of going hungry, which
kills and wounds individuals in proportion to the shortfall — see
[Food](../units/unit-support-and-supply.md#food).

## What a deduction writes

A tile holds its food in two quite different ways, and what is eaten is charged to whichever one it
came out of:

| Source | What it is | What eating it writes |
| --- | --- | --- |
| The biome | A rate that regrows each round | Adds to the matching `*Taken` column on `CampaignMapDepletion` |
| A MapResource patch | A stock that does not grow back | Lowers `MapResourceInstance.Quantity`, floored at 0 |

`FoodConsumptionService` is the one place either write happens. It does not save: the turn pipeline is
not transactional, so a save of its own would let a tile be charged for a feed whose casualties then
failed to write.

An amount eaten off a patch is an amount of an **Asset**, while a patch's quantity is in its own
units, so the amount is divided back by the type's yield rate before the quantity comes down.

At the end of the **round** (after every Player's turn), the `RegenerateTileSustenance` process
replenishes each depleted tile as described in [Replenishment](replenishment.md).

## UI implications

- If a unit is on a tile that won't feed it, the player must be **alerted** (to move it, or at
  least warned if it cannot move).
- If a unit attempts to move into a tile that won't have enough food, the player should be warned.

How long a tile can feed a set of Forces is shown by the [support indicator](support-indicator.md).

---

# 2. Technical detail

## Database tables

Every amount — base values, modifiers, `Taken` — is stored as a `bigint` scaled by
`ScaledAmount.Scale` (1,000), so a value of `400` is held as `400000` and a thousandth is the finest
step. Percentages use `ScaledPercent.Scale` (1,000 = 100%).

| Schema | Table | Purpose |
| --- | --- | --- |
| `game` | `CampaignMapDepletion` | The feature's own state: what has been taken from a tile, by anyone, and the last round it was fed on. |
| `game` | `CampaignMap` | The Player-neutral tile. Read for its biome and geography, which decide which resources it offers. |
| `game` | `PlayerCampaignMap` | The Player's view of the tile. What a Player is told about a tile joins through here. |
| `game` | `PlayerYieldModifier` | The modifiers that make one Player's effective value differ from another's on the same biome. |
| `map` | `CampaignBiomes` | The biome catalogue: each biome's base sustenance values and its Regeneration Percent. |
| `units` | `UnitInstances` | The Forces. Read for who is on which tile and how many individuals need feeding; written when starvation costs them. |
| `unitdesigns` | `CompiledUnitTemplate` | Read for each Force's food supply set and the quantity of it one individual needs — see [unit-support-and-supply.md](../units/unit-support-and-supply.md). |
| `assets` | `SupplySetAsset` | Read for what one ration costs in each Asset of a food set, which is what decides whether a thing on a tile is edible and how far it goes. |
| `game` | `MapResourceInstance` | The patches standing on a tile. Read for what they hold; written when Forces eat one. |

### `game.CampaignMapDepletion`

One row per tile that has ever been fed on, created on the first feed and kept thereafter — a row
regrown back to `0` is reused the next time a Force feeds there. No navigation properties: the rows
are read and written by tile id, never walked as an entity graph.

| Column | Type | Purpose |
| --- | --- | --- |
| `CampaignMapId` | `int`, PK, not generated | The tile. A tile has at most one depletion row, so the tile id is the key. |
| `GameId` | `int` | The Game. Implied by the tile, but carried so the game delete can purge these rows directly. |
| `ForageTaken` | `bigint`, default `0` | Forage taken from the tile, by anyone. Never negative. |
| `HuntTaken` | `bigint`, default `0` | Hunt taken from the tile, by anyone. Never negative. |
| `FishTaken` | `bigint`, default `0` | Fish taken from the tile, by anyone. Never negative. |
| `FodderTaken` | `bigint`, default `0` | Fodder taken from the tile. Always `0` today: nothing eats fodder until mounted units have food requirements. |
| `FedOnRound` | `int`, nullable | The last round a Force fed on the tile, or null when none ever has. Records presence, not food taken. |

- Check constraint `CK_CampaignMapDepletion_TakenNonNegative` — all four `*Taken` columns `>= 0`.
  Extraction can never take more than is available, so a negative amount could only be a defect.
- Index `IX_CampaignMapDepletion_GameId` — the game delete's filter.
- Foreign keys `FK_CampaignMapDepletion_CampaignMap_CampaignMapId` and
  `FK_CampaignMapDepletion_GameIndex_GameId`, both `NoAction`: `GameDeleteExecutor` removes these
  rows in its own hand-ordered step.
- Created by migration `20260916091723_CM-37_AddCampaignMapDepletion`.

### Columns read from the other tables

| Table | Columns used | Read for |
| --- | --- | --- |
| `game.CampaignMap` | `CampaignMapId`, `GameId`, `XCoord`, `YCoord`, `BiomeTypeId`, `CampaignMapGeographyTypeId` | The tile's biome (which base values apply) and whether it is water (which resources it offers). |
| `map.CampaignBiomes` | `BiomeTypeId`, `IsWater`, `BaseForageValue`, `BaseHuntValue`, `BaseFishValue`, `BaseFodderValue`, `RegenerationPercent` | The base values a Player's modifiers are applied to, and the share that regrows each round. A null base means the resource does not exist in the biome. |
| `game.PlayerYieldModifier` | `PlayerId`, `Resource`, `BiomeTypeId` (null = every biome), `FlatValue`, `PercentValue` | Summing a Player's modifiers into their effective value. |
| `units.UnitInstances` | `Id`, `GameId`, `PlayerId`, `CampaignMapTileId`, `BattleMapTileId`, `UnitTemplateId`, `HealthyCount`, `InjuredCount` | Which Forces feed, where, on what design, and how many individuals need feeding. The counts are written back by starvation. |

## Key code files

### Domain

| File | Role |
| --- | --- |
| [CampaignMapDepletion.cs](../../../AscendantEmpire.Domain/Entities/Games/CampaignMapDepletion.cs) | The depletion row. |
| [PlayerYieldModifier.cs](../../../AscendantEmpire.Domain/Entities/Games/PlayerYieldModifier.cs) | One modifier to one of a Player's tile yields. |
| [SustenanceResource.cs](../../../AscendantEmpire.Domain/Enums/Maps/SustenanceResource.cs) | Forage, Hunt, Fish, Fodder — the foods a tile offers to eat, and the subset of `TileResource` depletion tracks. |
| [TileSupportLevel.cs](../../../AscendantEmpire.Domain/Enums/Maps/TileSupportLevel.cs) | Plenty / OneTurn / Insufficient / Exhausted. |

### Application — the depletion arithmetic

Pure and database-free apart from the two readers, so the rules are tested on their own.

| File | Role |
| --- | --- |
| [DepletionTaken.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/DepletionTaken.cs) | The one place a `SustenanceResource` is mapped to its `*Taken` column, so writers and readers cannot disagree. |
| [TileFoodSources.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileFoodSources.cs) | Builds the tile's sources: Forage and Hunt on land (Fish as well on a riverbank) and Fish on water, each at `MAX(0, effective − Taken)` with the tile's river bonus added to the effective value, plus every MapResource patch on it whose Asset the required food set holds. |
| [FoodExtractionCalculator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/FoodExtractionCalculator.cs) | Splits a food need across the sources by what each one feeds, or strips them bare and reports the shortfall. |
| [ShortfallAllocator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/ShortfallAllocator.cs) | Spreads a tile's shortfall across its Forces in proportion to what each needed. |
| [FoodConsumptionService.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/FoodConsumptionService.cs) | Spends what was eaten: `*Taken` for the biome, an instance's quantity for a patch. Never saves. |
| [CarriedFoodConsumptionService.cs](../../../AscendantEmpire.Application/Features/Assets/Services/CarriedFoodConsumptionService.cs) | Feeds a Force still short out of its own load once the tile is stripped, own cargo bank before a Unit sharing its network. Never saves. |
| [RationLeveller.cs](../../../AscendantEmpire.Application/Features/Assets/Services/RationLeveller.cs) | How much of each carried Asset is eaten: they are levelled against each other in rations, not in quantities. |
| [WaterLineAllocator.cs](../../../AscendantEmpire.Application/Features/Assets/Services/WaterLineAllocator.cs) | The water-line arithmetic both axes of levelling use — carried Assets against each other, and one Asset across the banks holding it. |
| [TileFoodStockReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileFoodStockReader.cs) | What the patches on a set of tiles hold for a Player, their yield switches resolved. |
| [TileFoodDisclosureReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileFoodDisclosureReader.cs) | The same sources priced for the tile toolbar instead of the feed: discovered patches only, at the Player's estimate — see [support-indicator.md](support-indicator.md#what-the-toolbars-figure-means). |
| [ProportionalSplitter.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/ProportionalSplitter.cs) | Largest-remainder split in thousandths, used for both splits above, so the parts sum exactly to the total. |
| [TileRegenerationCalculator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileRegenerationCalculator.cs) | The two end-of-round regrowth rules — see [replenishment.md](replenishment.md). |
| [YieldValueCalculator.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Services/YieldValueCalculator.cs) | `Effective = Base + Base × ΣPercent + ΣFlat`, and `Available = MAX(0, Effective − Taken)`. |
| [PlayerYieldValueReader.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Services/PlayerYieldValueReader.cs) | Reads the biome bases and a Player's modifiers and produces their effective value per biome and resource. |
| [BiomeRegenerationValueReader.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/BiomeRegenerationValueReader.cs) | Reads each biome's bases and Regeneration Percent, shared by the end-of-round regrowth and the support forecast. |
| [CampaignTileWater.cs](../../../AscendantEmpire.Application/Features/Maps/CampaignMaps/Services/CampaignTileWater.cs) | Whether a tile is water, from its biome and its geography. |
| [ScaledAmount.cs](../../../AscendantEmpire.Application/Helpers/ScaledNumerics/ScaledAmount.cs) | Integer arithmetic in thousandths; every amount here is one of these. |

### Application — the turn pipeline

| File | Role |
| --- | --- |
| [Gathering.cs](../../../AscendantEmpire.Application/Features/Turns/Services/TurnPipeline/Campaign/EndTurn/Gathering.cs) | End of turn: feeds the Player's Forces from the tile each ends on, adds what they eat to `Taken`, and then feeds whoever is still short out of their own loads. Runs at `EndCampaignTurnProcessOrder.Gathering` (10000), first of the end-of-turn processes. |
| [RegenerateTileSustenance.cs](../../../AscendantEmpire.Application/Features/Turns/Services/TurnPipeline/Campaign/EndRound/RegenerateTileSustenance.cs) | End of round: regrows every depleted tile in the Game. Runs at `EndCampaignRoundProcessOrder.RegenerateTileSustenance` (15000). |
| [StarvationUnderfedForceResolver.cs](../../../AscendantEmpire.Application/Features/Units/Services/StarvationUnderfedForceResolver.cs) | The `IUnderfedForceResolver` in use: kills and wounds troops that went short, and destroys an emptied Force. Stages writes, never saves. |
| [StarvationCasualtyCalculator.cs](../../../AscendantEmpire.Application/Features/Units/Services/StarvationCasualtyCalculator.cs) | What a Force loses to a turn without enough food, and which of its troops the loss comes out of. |
| [GameDeleteExecutor.cs](../../../AscendantEmpire.Application/Features/Game/Executors/GameDeleteExecutor.cs) | Purges the Game's depletion rows in its hand-ordered delete. |

### Application — reads

| File | Role |
| --- | --- |
| [GetTileSustenanceHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Biomes/Handlers/GetTileSustenanceHandler.cs) | What is available to a Player on one tile, for the tile toolbar. Refuses any tile outside live sight. |
| [GetTileSupportLevelsHandler.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Handlers/GetTileSupportLevelsHandler.cs) | Every observed tile's support level for a selection of Forces, for the hover marker. |
| [TileSupportEvaluator.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileSupportEvaluator.cs) | Works out tiles' support levels in a fixed number of queries, however many tiles are asked about. |
| [TileSupportForecaster.cs](../../../AscendantEmpire.Application/Features/Maps/Depletion/Services/TileSupportForecaster.cs) | Plays feed → regrow forward against a detached copy of the depletion row — see [support-indicator.md](support-indicator.md). |

### API

Both endpoints are on
[CampaignMapController.cs](../../../AscendantEmpire.Api/Controllers/CampaignMapController.cs), and
both take the game and the Player from the game token: a Player's values, Forces and sight are their
own, and only the Force selection is the caller's to say.

| Endpoint | Action | Contracts |
| --- | --- | --- |
| `GET campaign-map/player/tiles/{x}/{y}/sustenance` | `GetTileSustenanceAsync` | `TileSustenance` (backend), `ITileSustenance` / `DTTileSustenance` (frontend) |
| `GET campaign-map/player/tiles/support?forceIds=1&forceIds=2` | `GetTileSupportLevelsAsync` | `TileSupportLevels` (backend), `ITileSupportLevels` / `DTTileSupportLevels` (frontend) |

The biome catalogue the base values come from is maintained through `BiomesController`
(`PUT`/`GET biomes/campaign-map`), from the Entity Setup Tool's Biome Manager. The write requires
the `EntitySetupTool` permission; the read is open, so the Map Editor can show the catalogue as a
read-only reference table.

### Frontend

| File | Role |
| --- | --- |
| [tileSustenanceApi.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/api/tileSustenanceApi.ts) | The sustenance read, and the `TileSupportLevel` string union. |
| [tileSupportApi.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/api/tileSupportApi.ts) | The per-selection support-level read. |
| [useTileSustenance.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/hooks/useTileSustenance.ts) | Caches one tile's amounts; refetched on window focus, invalidated on turn end and on a force step. |
| [useTileSupportLevels.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/map/hooks/useTileSupportLevels.ts) | Asks once per selection, so hovering the map is a lookup rather than a request per tile. |
| [TileToolbar.tsx](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/TileToolbar.tsx) | Shows the selected tile's food total, Fodder, Wood, Stone and Bone, worded per round on managed land and as remaining (food) or if managed (materials) on wild land, and its support level. |
| [TileSupportMarker.tsx](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/TileSupportMarker.tsx) | The hover marker on the map. |
| [formatSustenanceAmount.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/formatSustenanceAmount.ts) · [formatSupportTurns.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/formatSupportTurns.ts) · [tileSupportLevelClass.ts](../../../AscendantEmpire.AscendantEmpireUI/src/features/game/components/tileSupportLevelClass.ts) | Formatting, and the colour a support level is shown in. |

### Tests

`AscendantEmpire.Tests/Features/Maps/Depletion/` covers the arithmetic (`DepletionTakenTests`, `TileFoodSourcesTests`, `FoodExtractionCalculatorTests`, `ShortfallAllocatorTests`, `TileRegenerationCalculatorTests`, `TileSupportEvaluatorTests`, `TileSupportForecasterTests`, `GetTileSupportLevelsHandlerTests`), the spending (`FoodConsumptionServiceTests`) and the check constraint (`CampaignMapDepletionConstraintTests`). Carried food is covered in `Features/Assets/` (`WaterLineAllocatorTests`, `RationLevellerTests`, `CarriedFoodConsumptionServiceTests`). The pipeline processes are covered by `Features/Turns/Services/TurnPipeline/GatheringTests` and `RegenerateTileSustenanceTests`, and the toolbar read by `Features/Maps/Biomes/GetTileSustenanceHandlerTests`.

## Process flow

### Feeding, at the end of a Player's turn (`Gathering`)

1. The turn pipeline runs `Gathering` first among the end-of-turn processes. A context with no Player
   id is refused: feeding every Player's Forces in the Game would be far worse than doing nothing.
2. Read the Player's Forces in the Game that still have individuals (healthy + injured > 0) and are
   not on a Battle Map, with the food set and quantity compiled onto each one's template. Forces in a
   Battle are fighting rather than foraging, which is also what delivers "only one side feeds from a
   tile"; a design that states no food need is dropped here, since it eats nothing.
3. Each remaining Force's need is `individuals × quantity`, in rations.
4. Read the distinct tiles those Forces stand on, for biome and geography, and load the tracked
   `CampaignMapDepletion` rows for them. A tile never fed on has no row, and is given one.
5. Read, once for the whole feed: the Player's effective yields (`IPlayerYieldValueReader`), the Asset each biome resource is (`ISustenanceAssetReader`), what each named food set prices its Assets at (`ISupplySetMembershipReader`), and what the patches on those tiles hold (`ITileFoodStockReader`).
6. Per tile, in tile-id order, and within it per food set, in set-id order — the Forces share a tile
   rather than a ration, so a later group sees what an earlier one took:
   1. `TileFoodSources` builds the sources — Forage and Hunt on land, Fish on water, and Fish on land
      too where the tile has a river, each at `MAX(0, effective − Taken)` with the tile's river bonus
      added to the effective value first, plus every patch whose Asset this set holds. A resource the
      tile does not have is left out entirely, which is not the same as one present but stripped,
      which is offered at 0. An Asset the set does not hold is not food.
   2. `FoodExtractionCalculator` splits the need across the sources in proportion to how many
      individuals each can feed; or, when they cannot cover it, takes everything and reports the rest
      as the shortfall.
   3. `ShortfallAllocator` splits that shortfall across the group's Forces by what each needed, so
      every Force in it goes equally short.
   4. `FedOnRound` is set to the current round whether or not anything was taken: the marker records
      presence.
7. `IFoodConsumptionService` spends the tile's whole take — `*Taken` for the biome, instance quantities for the patches.
8. Every Force still short now eats its own load, through `ICarriedFoodConsumptionService` — the tile is always stripped first, so carried food is a Force's last meal before it starves. A Force eats its own cargo bank before a Unit sharing its `NetworkKey` is asked for anything, and within each of those its edible Assets are levelled against each other **in rations** rather than in quantities, so it runs out of everything at once instead of running out of its staple while a delicacy rides along. What a load covers comes off that Force's shortfall, so a Force whose cargo filled the gap takes no casualties at all.
9. The per-Force need, food and shortfall go to `IUnderfedForceResolver` **before** the save, so the casualties commit in the same batch as the depletion that caused them — a turn can never take the food without the losses, or the losses without the food.
10. `SaveChangesAsync`, then one log line with the totals fed, eaten out of loads, and short.

### Regrowth, at the end of the round (`RegenerateTileSustenance`)

Runs once per Game after every Player's turn, over the depletion rows with anything taken. The rules
are in [replenishment.md](replenishment.md) and live in `TileRegenerationCalculator`;
`FedOnRound == CurrentRoundNumber` is what "fed on this round" means, so nothing needs clearing for
the next round.

### Showing it to the Player

1. Selecting a tile calls `GET campaign-map/player/tiles/{x}/{y}/sustenance`.
2. `GetTileSustenanceHandler` checks the tile is in the Player's **live sight** through
   `IFieldOfViewService` — the same rules the live map read uses. An unwatched tile answers
   `isObserved: false` with no values, as a success rather than an error.
3. For a watched tile it reads the Player's effective values and the tile's `Taken` and returns
   `MAX(0, effective − Taken)` per resource, with null for a resource the biome does not have.
4. The same response carries the tile's `SupportLevel` from `ITileSupportEvaluator` with no requested
   Forces, so the level reflects only the Player's own Forces already standing there.
5. Selecting Forces calls `GET campaign-map/player/tiles/support` once for the whole selection, so
   hovering the map is a client-side lookup. A requested Force the Player does not own is refused
   rather than quietly ignored.

## Not yet implemented

The rules above that have no code yet, each carried as a TODO on the process that will own it:

- **Passing through** a tile drawing 20% of a Force's need, and marking the tile fed on. The tiles
  passed through are in the unit's movement history; the draw needs its own ordering rules against
  the end-of-turn feed.
- **`UNIT_HARVEST_CAP`**, and pillaging to exceed it.
- **Scorched earth**, including what it sets `Taken` to.
- **Fodder** for mounted units: a body's fuel set is compiled onto its template alongside its food,
  but nothing spends fuel yet.
- **Force gathering bonuses** reducing what a Force draws from a tile.
- **Patch growth**: a MapResource eaten does not grow back, so a renewable patch is a stock that only
  ever falls. The support forecast counts it the same way.
- **Occupation**: nothing writes `OccupiedByPlayerId` yet, so a Force on another Player's managed land feeds as on wild land. Who holds a tile, and what an occupier may take from it, is in [tile-ownership.md](tile-ownership.md).
- **Hidden Forces**: a hidden Force feeding raises the shared `Taken`, which signals that it is
  there.
- **Rerun safety**: the pipeline is not transactional, so ending a turn again after a later process
  fails would feed the Forces, or regrow the tiles, a second time.
- **Telling the Player**: troop counts simply drop when a Force starves; nothing is raised in the
  notifications panel yet.
