# Campaign Maps and Battle Maps

This document describes how campaign maps and battle maps are structured, generated, stored, and related to each other — including the design intent behind the two-tier map system.

---

## Overview

The game uses two map layers that work in concert:

- **Campaign Map** — the zoomed-out strategic view. A grid of tiles each representing a large area of terrain. Players move armies and manage territory at this level.
- **Battle Map** — the zoomed-in tactical view. When a battle is triggered on a campaign tile, that tile is "expanded" into a higher-resolution grid for the battle itself.

The two layers are designed for *continuous harmony*: the terrain you see in a battle map is a faithful zoom-in of the campaign terrain beneath it, not a random or disconnected layout.

---

## Campaign Maps

### Map Gallery vs. Game Instance

Campaign maps have two representations:

| Layer | Schema | Tables | Purpose |
|---|---|---|---|
| Gallery (template) | `mapgallery` | `CampaignMapGalleryIndex`, `CampaignMapGallery` | A reusable blueprint created in the Map Editor. Multiple games can be started from the same gallery entry. |
| Game instance | `game` | `CampaignMap` | A per-game copy of the campaign map, extended with runtime state (assets, fog of war, control). |

When a game is created, `game.CampaignMap` is populated by copying biome and geography data from `mapgallery.CampaignMapGallery` for the chosen map.

### `mapgallery.CampaignMapGalleryIndex`

One row per map in the gallery. Key fields:

| Field | Description |
|---|---|
| `Id` | Primary key |
| `MapName`, `Description` | Display metadata |
| `Width`, `Height` | Map dimensions in tiles |
| `CreationStatus` | `MapCreationStatus` enum — whether generation is complete |
| `CreationEngine` | `0 = BlankMap`, `1 = PerlinNoiseV1` |
| `PropertiesJson` | JSON bag of generation parameters. For Perlin maps this includes `seed`, `waterRatio`, `hillAndMountainRatio`, `poles`, `equator`, `HorizontalWrap`, `VerticalWrap`. |
| `CampaignMapOffsetId` | First tile PK for contiguous storage (see below) |
| `HorizontalWrap`, `VerticalWrap` | Recommended wrapping behaviour (overridable per game) |
| `PreviewVersion` | Goes up with every tile or river edit, which marks the stored preview out of date |

### `mapgallery.CampaignMapPreview`

The geography and biome preview PNGs of a gallery map, one row per map. It is a cache: viewing or exporting a map renders its preview when there is none, or when the stored one was drawn from an older `PreviewVersion` or an older `MapPreviewRenderer.RENDERER_VERSION`. Increment that constant whenever the rendering code draws something differently. Editing a map never renders anything itself.

### `mapgallery.CampaignMapGallery`

One row per tile in the gallery. Tiles are stored contiguously:

```
tile(x, y).PK = CampaignMapOffsetId + (y * Width + x)
```

Key fields: `CampaignMapGalleryId` (manual PK), `CampaignMapGalleryIndexId` (FK), `XCoord`, `YCoord`, `BiomeTypeId`, `CampaignMapGeographyTypeId`.

### `game.CampaignMap`

The live copy of the map for a specific game. Rows are inserted from the gallery tiles at game creation via a single bulk SQL `INSERT...SELECT`.

Additional fields beyond the gallery copy: `FirstSeenOnTurnId`, `FirstSeenByPlayerId`, `LastVisitedOnTurnId`, `LastVisitedByPlayerId`, and the ownership layers — `OwnedByPlayerId`, `OwnedBySettlementId`, `OccupiedByPlayerId`, `OccupiedSinceTurnId`, `LastOwnedByPlayerId`, `AbandonedOnTurnId`, `RebellionPercentRemaining`.

Who holds a tile is in [tile-ownership.md](design/campaign-map/tile-ownership.md). The exclusive layers sit on the tile as nullable Player references; claims are non-exclusive, so they are rows in `game.CampaignMapClaim`, one per Player per tile.

What has been taken from a tile (Forage, Hunt, Fish, Fodder) is not stored on the tile: it lives in `game.CampaignMapDepletion`, one row per tile that has been fed on.

Primary key: `CampaignMapId` (identity — not contiguous offset). Foreign key: `GameId → game.GameIndex`.

### Player Campaign Map

`game.PlayerCampaignMap` holds each player's personal fog-of-war view. One row per (player, tile). Initially all tiles are unknown; biome and geography are revealed as players explore.

`FirstSeenOnTurnId` is what makes a tile explored: `NULL` until the player first sees it. See [Fog of War](fog-of-war.md) for how that reaches the screen, and why it is a different question from whether the tile is being watched right now.

---

## Game Index (`game.GameIndex`)

One row per game. Relevant fields for maps:

| Field | Description |
|---|---|
| `CampaignMapIndexId` | FK to `mapgallery.CampaignMapGalleryIndex` — which gallery map this game is using |
| `HorizontalWrap`, `VerticalWrap` | The game creator's wrapping choice (overrides the gallery recommendation) |
| `GenerationSeed` | `long` — part of the [landscape seed](#seed) of every battle map generated for this game. Always populated; auto-generated randomly if not supplied at game creation. |
| `BattleMapSize` | `int` — width and height (in tiles) of every battle map in this game. Square. The allowed sizes are configuration, not a fixed rule: `GameSettings:BattleMapSettings` in `appsettings.json` gives the bounds and the increment every size must be a multiple of (shipped as 18–51 in steps of 3), and `SetupGameHandler` refuses anything outside them. |

---

## Perlin Noise Campaign Map Generation

The `PerlinNoiseV1` engine produces maps via `AddCampaignMapHandler` → `PerlinNoiseCampaignMapGenerator`.

### Key concepts

**Noise field**: A domain-warped FBM (Fractal Brownian Motion) Perlin noise field is used for altitude. Battle maps have a noise field of their own.

**Geography assignment**: Noise values are thresholded to assign `CampaignMapGeographyType`:
- DeepWater, ShallowWater, Flat, Hilly, Mountainous

**Biome assignment**: Biome is determined by geography type combined with optional climate modifiers (`poles`, `equator`) and altitude-relative position.

**Rivers**: `RiverGenerator` lays rivers along the edges between tiles, with its tuning in `RiverSettings`. It works on the tile corners: each takes the mean height of the four tiles round it, and a corner touching water is the sea. Flooding out from the sea, lowest corner first, gives every land corner one way down, filling hollows to their lip so nothing is cut off from the sea. A river runs that way from its source until it reaches the sea or joins an earlier river.

| | |
|---|---|
| How many | About one source for every 40 land tiles, highest ground first. Some are skipped: a source within 3 corners of a river, or one whose river would run fewer than 3 edges. |
| Where they rise | A corner beside a Hilly or Mountainous tile, and never beside Desert or Ice, though a river may flow through them. |
| Width | Medium, and Large once 12 or more river edges drain through it, so a river only widens towards the sea. |

Rivers keep to corners with four tiles round them, so none runs along the outside of the map or across the seam of a wrapping one. Every generated network passes the Map Editor's river rules. The rivers come from the map's seed like the rest of the map. What a river adds to the yield of the land beside it is in [tile-yield.md](design/campaign-map/tile-yield.md#rivers).

**PropertiesJson**: The master seed and all generation parameters are persisted in `CampaignMapGalleryIndex.PropertiesJson`. The battle map generator uses `seed` from this JSON as part of its [landscape seed](#seed).

---

## Battle Maps

### Design intent

Battle maps are not stored in a shared gallery — they are per-game. Two games built on the same campaign map are fought over different land, because each game's `GenerationSeed` is part of the landscape seed. Within a game, neighbouring battle maps always meet.

### `battle.BattleMapIndex`

One row per campaign tile that has had a battle generated for it (within a specific game). Created lazily when the first battle on that tile is triggered.

| Field | Description |
|---|---|
| `Id` | Identity PK |
| `CampaignMapId` | FK → `game.CampaignMap.CampaignMapId` (unique — one battle map per game tile) |
| `BattleMapOffsetId` | First `battle.BattleMap.Id` for this battle map's tiles (see contiguous storage below) |
| `GenerationStatus` | `MapCreationStatus` enum |
| `Status`, `ErrorMessage` | Human-readable generation state for debugging |

### `battle.BattleMap`

One row per tile within a battle map. Tiles are stored contiguously:

```
tile(x, y).Id = BattleMapOffsetId + (y * BattleMapSize + x)
```

`Id` is assigned manually at generation time (not auto-increment). This mirrors the pattern used by `CampaignMapGallery`.

| Field | Description |
|---|---|
| `Id` | Manual PK |
| `BattleMapIndexId` | FK → `battle.BattleMapIndex.Id` |
| `XCoord`, `YCoord` | Position within the battle map (0-based) |
| `AltitudeLevel` | `BattleMapAltitude` enum: `DeepWater=-2`, `ShallowWater=-1`, `Ground=0`, `Low=1`, `Medium=2`, `High=3`, `VeryHigh=4`, `Peak=5` |
| `BiomeTypeId` | FK → `map.CampaignBiomes`: the campaign biome the ground belongs to, which trees and timber are worked out from |
| `BattleMapBiomeTypeId` | FK → `map.BattleMapBiomes`: the detailed [ground cover](#ground-cover). Kept beside `BiomeTypeId` because several sub-biomes appear under more than one campaign biome |

Indexes:
- Unique composite on `(BattleMapIndexId, XCoord, YCoord)`
- Non-unique on `BattleMapIndexId` (for bulk tile retrieval)
- Non-unique on `BiomeTypeId` and on `BattleMapBiomeTypeId`

### Player Battle Map (`game.PlayerBattleMap`)

Each battle participant's fog-of-war view of a battle map: the battle map counterpart of [Player Campaign Map](#player-campaign-map). One row per (player, battle tile).

Rows exist only for Players who have fought on the map. When a Battle commences, `BattleEngagementService` asks `IPlayerBattleMapService` to give every side a row for each tile they don't already have one for. The rows are written in the same transaction as the Battle itself, so they land or roll back with it. A battle map is persistent, so a Player who fought on the same tile before keeps their rows, and whatever they explored then. Players with no part in the Battle get no rows.

| Field | Description |
|---|---|
| `PlayerId`, `BattleMapId` | Composite primary key. `BattleMapId` is the `battle.BattleMap` tile, which already addresses the tile, so no id range is reserved. |
| `GameId` | FK → `game.GameIndex`. Carried because `battle.BattleMapIndex` has no game id; it is what the game delete purges by. |
| `BattleMapIndexId` | FK → `battle.BattleMapIndex`, for reading or updating one Player's whole map at once. |
| `XCoord`, `YCoord` | Copied from the tile when the row is created. |
| `BiomeTypeId` | `Unknown` until the tile is first seen, then copied from the tile. |
| `BattleMapBiomeTypeId` | `Unknown` until the tile is first seen, then copied from the tile. |
| `AltitudeLevel` | `NULL` until the tile is first seen, then copied from the tile. Nullable because `BattleMapAltitude.Ground` is 0. |
| `FirstSeenOnTurnId` | FK → `turns.PlayerTurn`. `NULL` until the Player first sees the tile. **This is `IsExplored`**, as on the campaign map. |
| `LastSeenOnTurnId` | FK → `turns.PlayerTurn`. The Turn of the most recent sighting. |

Indexes:
- Non-unique on `(PlayerId, BattleMapIndexId)`

**Who can see the battle map.** Only a Player who has fought on it. If one of the sides owns the campaign tile when the Battle starts, `BattleEngagementService` marks the whole map explored for them, attacking or defending. Owning means `OwnedByPlayerId`: a claim or an occupation is not enough. Every other side starts with only what it explored in an earlier Battle there. After that, each time a Player reads the map it explores whatever their Units on it can see ([Vision](#vision)). What allies and ambushers will see is designed in [battle-map/battle-maps.md](design/battle-map/battle-maps.md#vision-later-plans).

### Battle Map Generation (`BattleMapGenerator`)

Located at `AscendantEmpire.Application/MapGeneration/BattleMapGenerator.cs`.

Triggered by `GenerateBattleMapRequest(GameId, CampaignMapId)` via `GenerateBattleMapHandler`.

**Steps:**

1. **Guard** — if `battle.BattleMapIndex` already exists for this `CampaignMapId` with status `Complete`, return the existing Id immediately.
2. **Load** `GameIndex` (for `BattleMapSize`, `GenerationSeed`, `CampaignMapIndexId`, and the map's dimensions and wrapping).
3. **Load** the `game.CampaignMap` tile.
4. **Load** `mapgallery.CampaignMapGalleryIndex` (for the campaign map's seed in `PropertiesJson`).
5. **Load the tiles up to three away** from `game.CampaignMap`, with their terrain and rivers.
6. **Generate** using `BattleMapGenerator.Generate(seed, battleSize, neighbourhood)`.
7. **Persist** — insert `BattleMapIndex` row (status `Creating`), bulk-insert all tiles via `SqlBulkCopy`, then update status to `Complete`.

A saved battle map is never regenerated. Pushing out changes to a campaign map leaves the battle maps a game already has as they are, so a new battle map beside an old one may not meet it.

### One continuous landscape

Every battle map is a window onto one landscape that covers the whole campaign map (`MapGeneration/Landscape`). The landscape is divided into cells, one per battle tile. A campaign tile is `inner = BattleMapSize - 4` cells across, and battle tile `(bx, by)` of campaign tile `(cx, cy)` shows this cell:

```
cellX = cx * inner + bx - 2
cellY = cy * inner + by - 2
```

The outer 2 tiles on each side of a battle map therefore belong to the neighbouring campaign tiles, and are part of `BattleMapSize`. Height and biome are worked out for each cell from its position alone, so two neighbouring battle maps are identical wherever they overlap.

The generator reads the campaign tile and every tile up to three away, diagonals included. The tiles next to it shape its ground, the ones beyond help decide where [ranges](#ranges) run, and the outermost ring lets the [streams](#streams) in its border be traced across the whole of the neighbouring tile. On an axis that wraps, the neighbours come from the far side of the map and the noise joins up across the wrap. On an axis that doesn't, terrain beyond the edge repeats the nearest tile, and has no rivers.

### Seed

The landscape seed is the campaign map's own seed (`seed` in `PropertiesJson`) XOR `GameIndex.GenerationSeed`. A campaign map with no seed, such as a hand-drawn one, counts as 0, so the game's seed decides alone.

### Height

Each campaign tile sets a base height and a roughness at its centre. Between centres both are blended smoothly, and noise scaled by the roughness is added. Heights are not stretched to fill a battle map.

| Geography | Base height | Roughness | Result |
|---|---|---|---|
| DeepWater | -2.4 | 0.2 | Deep water throughout |
| ShallowWater | -1.2 | 0.9 | Mostly shallow, with deeper patches |
| Flat, Unknown | 0.1 | 1.1 | Mostly level, with gentle rises |
| Hilly | 2.0 | 3.2 | Rounded hills of every height above water, with occasional bluffs that make cliffs. Lower and gentler beside a [range](#ranges) |
| Mountainous | 2.0 | 3.2 | As rounded hills, and never changed by a range |

A tile stored as Flat or Unknown with a water biome counts as water: `Ocean` as DeepWater and `Coastal` as ShallowWater. Untouched sea on a blank map is stored this way.

Water appears only near a water tile or along a river, and dry land only near a land tile. A difference of 3 or more between tiles that share an edge is a cliff.

### Ranges

Some Hilly tiles carry long ranges and the rest are rounded hills. `LandscapeRanges` decides which, from the seed and the tiles around them. A **high** tile is Hilly or Mountainous, and two high tiles that touch, diagonals included, can be joined by a ridge as long as one of them is Hilly.

| Where the Hilly tiles are | What they look like |
|---|---|
| In a line, straight or diagonal | About 9 joins in 10 carry the range on to the next tile. |
| In a block | About half the tiles carry a range. Each 3 × 3 area of the campaign map either has a direction its ranges run in, or is left mostly rounded, so a small block can have hardly any ranges. |
| Alone | Rounded hills. One in five also has a short ridge of its own. |

Ranges differ in height, width, bends and spurs. One side of each join has steep stretches that make cliffs. Every join has one or two passes, where the ridge dips and the cliffs stop, so Units always have a way through.

The ground beside a range is lower and gentler than rounded hills. Where a range ends, both change back gradually. A range fades out just before the edge of a Mountainous tile, so that tile's ground is the same with or without one. Rivers cut through a range as they do through any hill. Beyond the edge of a map that does not wrap, no tile is high, so no range runs off it.

Whether two tiles are joined depends only on them and the tiles that touch both. Each end can work that out from its own neighbours, so overlapping battle maps always agree.

### Biomes

Shallow water is always `Coastal` and deep water always `Ocean`. Land takes the biome of its campaign tile, with a ragged border where one biome meets another, so a neighbour's biome comes in only from its own side. Dry ground on a tile with a water biome takes the biome of the nearest land.

### Ground cover

Every battle tile also has a battle-map biome from the `map.BattleMapBiomes` catalogue. Most tiles have the plain row of their campaign biome, which shares its number. The rest have a sub-biome scattered over it, such as Tall Grass on Grassland or Thicket in a forest, a [river](#rivers), a ford, or a [stream](#streams) and the lake or swamp at its end. What each costs to enter is in [Biomes](design/battle-map/battle-maps.md#biomes). It has no effect on sight yet.

`LandscapeSubBiomes` places the sub-biomes. The landscape is cut into squares of 8 cells, and each square may hold one ragged, round patch. Each rule in `LandscapeSubBiomes.RULES` gives a sub-biome, the campaign biomes it may appear under, its share, its patch radius, its altitude range, and its setting:

| Setting | Where |
|---|---|
| Anywhere | Any ground the rule allows |
| Shoreline | Land within 2 tiles of sea, which is water that is not a river |
| RiverBank | Land beside a river |
| SeaWater | Water that is not a river |

A river tile never has a sub-biome. A rule's share is roughly how much of the ground it may appear on it covers. The shares under any one campaign biome add up to no more than a quarter, except under Jungle, where they may reach 0.37. Jungle's Thicket has a share of 0.20, against 0.08 in Forest and Woodland, which makes Jungle slower and denser to fight in. A square holds only one patch, so there is little room to raise it further. A cell joins a patch only where the rule's altitude and setting allow, so Mangrove stays at the waterline and a Crevasse Field stays high up. Beach, Rocky Shore, Salt Marsh, Salt Flat, Clearing, Water Body, Ford and Stream never hold a tree.

`LandscapeFords` places the fords. A campaign tile owns the rivers on its east and south edges. With a Medium river there, it has one ford 10% of the time and two 3% of the time. A Large river never has a ford. A ford is a short stretch of the Medium river's own cells, well away from the corners of its edge. It is always shallow, even where the river runs along a deep sea. It shows on the two battle maps either side of the river.

Like height and biome, all of this comes from the seed and each cell's own position, height and nearby water, so overlapping battle maps agree. The Map Editor preview shows the same ground cover.

### Rivers

A campaign river runs along the edge between two tiles, so on the battle map it runs along the line between the inner tiles and the border, wandering from one side of that line to the other.

| River | Width | Depth | [Ground cover](#ground-cover) |
|---|---|---|---|
| Medium | 2 tiles, narrowing to 1 briefly where it bends | Shallow | Medium River |
| Large | 3–4 tiles | Deep from bank to bank | Major River |

Every river tile has its river's ground cover unless it is a ford, including where the river runs out through the sea. That is what tells a river from the sea, as both share the campaign biomes `Coastal` and `Ocean`. The two covers have the same colours as `Coastal` and `Ocean`. Where a Medium river joins a Large one, it keeps its own tiles right up to the Large river.

A river is never broken, and its banks rise by at most one level per tile. Land beside a Large river is no higher than Ground, so its bank is never a cliff. A Medium river leaves the outermost row of the border dry, except where it meets another river or the sea.

A river that reaches the corner of a water tile always runs out to open water. Near a corner the shore may fall on either side, so the river carries on as a channel into the water tile, as far as its centre: along the edge between two water tiles, or diagonally across a water tile with land on both sides.

### Streams

Streams are too small for the campaign map, and appear only on battle maps. `LandscapeStreams` places them. A stream is [ground cover](#ground-cover), not water: it keeps the height of the land it crosses, so it can follow a hillside and fall down a cliff as a waterfall.

| | |
|---|---|
| How often | 30% of land tiles have streams. A fifth of those have two, the most a tile can have. Sea tiles have none. |
| Where it begins | On the tile's highest ground, at least 2 tiles inside its edge. |
| How it runs | Downhill or along level ground, never climbing again, meandering a little. It never leaves its own campaign tile. |
| How it ends | At a river, the sea or another stream, at least 4 tiles from where it began. A stream that can reach none of them runs to the lowest ground it can reach and ends in a lake (Water Body) or a swamp there, flooding level ground up to 2 tiles round its end. |

A swamp is Marsh under Grassland, Woodland, Forest and Jungle, and Bog under Tundra. Where the biome has one, a stream's end is a swamp half the time. Elsewhere it is always a lake. Lakes scattered as [ground cover](#ground-cover) exist as well, with no stream.

A stream takes the place of any sub-biome on its tiles. It does not count as a river bank for sub-biomes, and has no fords. Everything about it comes from the seed, its tile's position and the heights of its tile's cells, so every battle map showing the tile, as its own or in its border, draws the same streams.

### Trees

Forest, Jungle and Woodland battle tiles can hold a tree from timber, and open ground can hold a cluster (below). `BattleMapTreeReader` works out where trees stand from the saved battle map and the timber on the campaign map now. Nothing is stored, so the trees always match the timber left. A tile whose [ground cover](#ground-cover) holds no tree has none, whatever its timber.

Each battle tile takes its timber from the nearest campaign tile with the same biome, starting with the one it lies in. Woods that spill over a ragged biome border therefore thin with the forest they came from. Only campaign tiles within `BattleMapSize - 6` battle tiles count, just under one campaign tile away, so that overlapping battle maps always choose from the same ones. If none that close has the biome, as can happen once a map is repainted, the battle tile has no tree.

A campaign tile's coverage is its total Timber as a share of the `MaximumQuantity` of the habitat covering it, up to 1. A tile with no Timber has a coverage of 0.

Every tile of the landscape has a fixed place in the felling order, from 0 up to 1, taken from the landscape seed and its position. Its tree stands while its place is below the coverage. Felling thins a forest in that order, regrowth brings the same trees back, and battle maps that share ground agree about its trees.

The Map Editor preview shows no trees, because the amount of timber on each tile is only decided when a game is created.

#### Clusters on open ground

Grassland, Arid and Tundra battle tiles can hold small clusters of trees. They are battlefield scenery only: the campaign map knows nothing of them, they hold no timber, and they never thin or regrow. Desert, Ice and water have none, and wooded biomes keep to their timber, so a felled forest is still bare.

`LandscapeTreeClusters` cuts the landscape into squares 12 tiles across, and each square may hold one cluster, centred somewhere within it. A cluster's tiles are ranked outwards from its centre, within 2 tiles, with a little jitter so that they are not all the same shape. A tile's tree stands when its rank is within the cluster's size:

| Biome | Chance a square has a cluster | Trees |
|---|---|---|
| Grassland | 35% | 4 to 10 |
| Arid | 15% | 1 to 3 |
| Tundra | 15% | 1 to 3, or 4 to 6 for one in five |

All of this comes from the landscape seed, the tile's position and the tile's own biome, so nothing is stored and battle maps that share ground agree about its trees. A cluster that crosses into another biome takes that biome's size there, so it thins out or stops at the border. Clusters block the view like any other tree, and the ground keeps its own biome.

### Vision

What a Unit sees on a battle map is worked out on every read by `BattleFieldOfView`, and only the explored ground is stored. The rules are its own, not the campaign map's: they count height and trees, and a battle map never wraps.

**Range.** `Sight × BattlefieldSightMultiplier + height bonus`, rounded down, in battle tiles. A diagonal step counts as one tile. The bonus is the altitude the Unit stands on, or 0 below ground. The multiplier is `GameSettings:BattleMapSettings:BattlefieldSightMultiplier` (shipped as 5).

**Line of sight.** The eye and the target are both half a level above their tile. Water, shallow or deep, counts as level with the ground (height 0), so a flat shore never hides it. A tile between them blocks the view when its top is at or above the line joining them, and a tree adds 2 levels to the top of its tile. The two ends never block, so a tree is seen but hides what is behind it, and a Unit among trees can see out.

**Explored and Watched.** Everything in range and in line of sight is explored. It is also Watched, so that enemies on it are shown, unless it is above the viewer and either of these applies:

- **Cliff:** it is 3 or more levels above both the viewer's tile and the last tile before it on the line of sight. Where the line passes exactly between two tiles, the higher one counts. This holds at any distance, so stepping back from a cliff doesn't show what is on top.
- **Looking up:** its distance plus 2 for each level it is above the viewer comes to more than the viewer's range without its height bonus, which is for seeing out and down. With a range of 5 before the bonus, ground one level up is Watched to 3 tiles, two levels up to 1 tile, and three or more never.

Heights are measured as for line of sight, but a tree doesn't raise the tile it stands on. Exploring is mutual and watching is not: a Unit on a cliff can watch troops below that cannot see it.

**Who shares what.** Explored ground is shared by all of a Player's Forces. Watched ground, and the enemies on it, are shared only within a Command. A Command or Unit [divided for the battle](design/battle-map/combat.md#dividing-a-command-or-a-unit) still shares them between all of its groups.

| Endpoint | What it does |
|---|---|
| `GET /campaign-map/player/tiles/{x}/{y}/battle-map` | The battle map as the Player knows it. Explores what their Units see, then returns every tile, the Player's own Units on the map with their battle movement, what a step onto each explored tile around each of their groups would cost or why it would be refused ([What the client is told](design/units/unit-movement.md#what-the-client-is-told--built-1)), the actions each of those groups can take, those still waiting to be deployed with their deployment areas, Commands and groups, and an observer for each Command with its Watched tiles and the enemies on them. An unexplored tile is sent with nothing but its position. Answers `404` in the same words whether the tile has no battle map or the Player has not fought on it. |
| `GET /campaign-map/player/battle-maps` | The campaign tiles whose battle map the Player can open. |
| `POST /force-orders/deploy` | Puts one waiting Force onto a tile of its deployment area, for good, from where it sees. See [Deploying](design/battle-map/combat.md#deploying). |
| `POST /force-orders/battle-step` | Moves one deployed Force onto a neighbouring tile. Explores nothing itself: the next read of the battle map does. See [Stepping a Force on the battle map](design/units/unit-movement.md#stepping-a-force-on-the-battle-map--built). |
| `POST /force-orders/battle-split` | Splits one deployed Force, between its Units and their formations, onto the tiles around it. See [Dividing a Command or a unit](design/battle-map/combat.md#dividing-a-command-or-a-unit). |
| `GET /dev/battle-map-vision?x=&y=&battleX=&battleY=&sight=` | Development only. The whole battle map, marked with what a Unit of that Sight would watch from one tile. Saves nothing. |

How the client draws it is in [Fog of War](fog-of-war.md#the-battle-map).

### Previewing in the Map Editor

`GET /map-gallery/{id}/tiles/{x}/{y}/battle-map-preview?seed=&size=` generates the battle map a tile would have and saves nothing. It needs the Map Editor permission. `seed` stands for the game's `GenerationSeed`, so a game's own seed and size give the battle map that game would generate. `size` follows the same rules as `BattleMapSize`. The seed is returned as text, because a JavaScript number cannot hold every `long` exactly.

`GET /map-gallery/{id}/tiles/{x}/{y}/battle-map-preview/vision?seed=&size=&battleX=&battleY=&sight=` lists the tiles a Unit of that Sight would watch from one tile of the same map, by the rules in [Vision](#vision). Ground it would only explore is left out. It ignores [trees](#trees), as the preview has none, so a Unit in a game may see less. The preview's Line of sight button draws a yellow dot in each of these tiles, and a yellow line around them, for the tile last clicked.

---

## Contiguous ID Storage Pattern

Both `CampaignMapGallery` and `battle.BattleMap` use manually assigned PKs stored contiguously from an offset. The offset (stored on the index row) points to the first tile; any tile can be addressed by:

```
Id = OffsetId + (y * Width + x)
```

This avoids row-by-row inserts and enables bulk `SqlBulkCopy` writes. A table-level lock (`HOLDLOCK, TABLOCKX`) is acquired when computing the next available offset to prevent collisions under concurrent generation.

---

## Schema Summary

```
mapgallery.CampaignMapGalleryIndex  ──┐
                                      ├─ game.GameIndex.CampaignMapIndexId
mapgallery.CampaignMapGallery       ──┘
         │
         │ (copied at game creation)
         ▼
game.CampaignMap  (FK: GameId → game.GameIndex)
         │
         │ (FK: CampaignMapId, one per game tile)
         ▼
battle.BattleMapIndex
         │
         │ (FK: BattleMapIndexId)
         ▼
battle.BattleMap  (individual battle tiles)
         │
         │ (FK: BattleMapId, one per participating player per battle tile)
         ▼
game.PlayerBattleMap  (each participant's fog-of-war view)
```

`game.GameIndex` carries `GenerationSeed` and `BattleMapSize`, which govern all battle map generation for that game.
