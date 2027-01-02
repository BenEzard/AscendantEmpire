# Battle Map

Battlefield maps are the tactical maps where battles play out. Most combat happens here — the
exceptions (artillery bombardments, plane sorties, ICBMs) occur on the [campaign map](../campaign-map/README.md).

This document covers the map itself: how it comes to exist, its ground, and what stands on it. How battles start, deploy and are fought is in [combat.md](combat.md), and what the Player sees and clicks is in [battle-map-interface.md](battle-map-interface.md). How the map is generated and stored is in [campaign-and-battle-maps.md](../../campaign-and-battle-maps.md).

> In this document, **Unit** means one fielded body of soldiers - the thing that is placed, moved and fought with on the battle map. Where several Units act under one commander, that is a **Command**; **Force** covers either. See [Terminology.md](../../Terminology.md).

## One map for each campaign tile

On the first battle on a tile, a **battlefield map is generated**; subsequent battles reuse it.

Each side gets its own fog-of-war view of the battlefield map when the battle starts. A player fighting on a tile they own starts with the whole map explored: its ground, but not the enemies on it. Everybody else starts with none of it, apart from what they explored in an earlier battle there. What counts as owning the tile is in [campaign-map/tile-ownership.md](../campaign-map/tile-ownership.md), and what an ambusher sees is in [Ambush and recon battles](combat.md#ambush-and-recon-battles). See [Player Battle Map](../../campaign-and-battle-maps.md#player-battle-map-gameplayerbattlemap).

What a Unit can see during the battle is in [Vision: fog of war](../units/unit-mechanics.md#vision-fog-of-war), and what later features add is in [Vision: later plans](#vision-later-plans).

> Open question: where a tile is ocean surrounded by ocean, one battle map could be reused to reduce redundancy. Units and explored ground are saved against a map's own tiles, so sharing one would need those kept apart per campaign tile first.

## Features of a battle map

A battle map inherits its appearance from the underlying campaign tile:

- geography type (e.g. plain, hilly),
- assets (e.g. forest),
- tile improvements (e.g. farms), and
- any fortifications that have been built.

### Tile boundaries (sourced from neighbouring tiles)

A 2-tile-wide boundary on each side of the battle map comes from the corresponding neighbouring
tiles. For the battle map of tile **E**:

- the top 2 rows are the bottom 2 rows of the tile to the north (tile B),
- the bottom 2 rows are the top 2 rows of the tile to the south (tile H), and so on.

This makes fortifications impactful as enemies approach — especially on the coast (e.g. cannon vs
ships). At the corners are 2×2 voids that cannot be entered (tiles A, C, G, I).

- Units placed within a boundary (from tiles B, D, F, H) **can attack into tile E**.
- The **assaulting** empire can kill units and destroy fortifications in the boundary area, but only from inside tile E: nobody can cross the red border.

If the attacker enters from the south, the opposite (north) side has a **safe-zone line**, and a unit
that reaches it is added to a **safe list**. Who may move where within the boundaries, and what being safe
means, is in [unit-movement.md](../units/unit-movement.md#boundaries-and-the-safe-zone).

The boundary is generated and is part of the battle map's size, and a step across the red border is refused. Nothing can be placed in the boundary yet, so its other rules are not built. A river on the campaign map runs along the line between the boundary and tile E. How it is drawn is in [Rivers](../../campaign-and-battle-maps.md#rivers).

### Geography type

If the geography is hilly, individual hills are rendered — opening up vantage points, blind spots
(valleys), and strategic locations (hilltops). Assets like forests are rendered and impose
movement and sight penalties.

### Rivers, streams and lakes

A campaign river runs along the edge between two campaign tiles, so on the battle map it follows the red border, wandering from one side of it to the other. Streams and lakes are too small for the campaign map, and appear only here.

| Water | Size | Who can cross | Cost to enter |
| --- | --- | --- | --- |
| **Medium River** | 2 tiles wide, 1 at some bends | Swimmers and `amphibious` Units | 2 swimming, 1 `amphibious` |
| **Major River** (a Large river) | 3 to 4 tiles wide | `amphibious` Units only | 1 |
| **Ford**, on a Medium river only | A short stretch of the river | Everyone | 1 |
| **Stream** | 1 tile wide | Everyone | 1 |
| **Water Body** (a lake) | A small patch | Swimmers and `amphibious` Units | 2 swimming, 1 `amphibious` |

- **Swimming** needs the `water-borne` tag, and for some bodies a technology. A Unit carrying too much is `drownable` and cannot swim. See [Rivers](../units/unit-movement.md#rivers--built).
- **Fords** are rare: where a Medium river runs along a campaign tile's east or south edge, there is one 10% of the time and two 3% of the time. They are natural places to defend.
- **Banks** rise by at most one level per tile. Beside a Major River the land is never above ground level. Climbing out of a river onto a bank one level up costs 1 more.
- **Streams** run downhill, and end at a river, the sea, another stream, a lake or a swamp. Where one falls down a cliff it is a **waterfall**, which nobody can climb or descend.
- **Sight:** water never blocks the view, and no tree stands in it. Rivers and the sea count as level with the ground, so they are open ground to see and shoot across. A stream or lake keeps the height of its land.

How they are placed is in [Rivers](../../campaign-and-battle-maps.md#rivers), [Streams](../../campaign-and-battle-maps.md#streams) and [Ground cover](../../campaign-and-battle-maps.md#ground-cover).

### Biomes

Every battle tile has a battle map biome, which describes what covers the ground. Most have the plain biome of their campaign tile. The rest have a sub-biome, scattered in small patches that together cover no more than about a quarter of the ground, or a little over a third in Jungle. Jungle has two and a half times as much Thicket as Forest or Woodland, so it is slower to cross and has more ground closed to Wheeled Units. Height is separate, as are [trees](#trees): a tile can be Thicket, on a hillside, with a tree.

#### Movement

**Built.** This is the cost of entering a tile, for each movement class. ✕ means the ground is closed.

| Biome | Found on | Foot | Mounted | Wheeled | Can hold a tree |
| --- | --- | --- | --- | --- | --- |
| Desert, Ice | | 1 | 1 | 1 | No |
| Arid, Tundra, Grassland | | 1 | 1 | 1 | Small clusters |
| Forest, Jungle, Woodland | | 1 | 1 | 1 | Yes |
| **Beach** | Shores, except Ice and Tundra | 1 | 1.5 | 2 | No |
| **Rocky Shore** | Shores, except Desert and Jungle | 1.5 | 2 | ✕ | No |
| **Salt Marsh** | Shores of Grassland and Tundra | 2 | ✕ | ✕ | No |
| **Mangrove** | Shores of Jungle | 3 | ✕ | ✕ | Yes |
| **Dune Sea** | Desert | 1.5 | 1.5 | 3 | No |
| **Salt Flat** | Desert | 1 | 1 | 1 | No |
| **Oasis** | Desert | 1 | 1 | 1 | No |
| **Wadi** | Desert, Arid | 1 | 1 | 1.5 | On Arid |
| **Scrub** | Arid | 1 | 1.5 | 1.5 | Yes |
| **Deep Snow** | Ice, Tundra | 2 | 2 | 3 | On Tundra |
| **Crevasse Field** | Ice, above ground level | 3 | ✕ | ✕ | No |
| **Bog** | Tundra | 2 | ✕ | ✕ | Yes |
| **Tall Grass** | Grassland | 1 | 1 | 1 | Yes |
| **Marsh** | Grassland, and river banks in woods | 2 | ✕ | ✕ | Yes |
| **Thicket** | Forest, Jungle, Woodland | 2 | 3 | ✕ | Yes |
| **Clearing** | Forest, Jungle, Woodland | 1 | 1 | 1 | No |
| Coastal, Ocean, **Shallows**, **Reef** | Sea | ✕ | ✕ | ✕ | No |

- **A tree** makes the tile cost at least 1.5 on Foot and 2 Mounted, and closes it to Wheeled Units. Where the ground is also slow, only the higher of the two counts.
- **Climbing** costs 1 more for each level up.
- **Rivers, fords, streams and lakes** are in [Rivers, streams and lakes](#rivers-streams-and-lakes).

The source of truth is [Tile cost](../units/unit-movement.md#tile-cost), so change these numbers there as well.

#### Sight

**Today the biome itself has no effect on sight.** Only height and trees do: a Unit sees across Tall Grass or Thicket as it does across a plain. A biome matters only through the trees it can hold.

**Design, not built.** BM-12 gave each biome one of three levels:

| Level | Effect | Biomes |
| --- | --- | --- |
| **Open** | None | Plain biomes, Beach, Rocky Shore, Salt Flat, Oasis, Deep Snow, Crevasse Field, Bog, Clearing, Shallows, Reef, Ford, Water Body |
| **Obscured** | Sight through it is shortened | Salt Marsh, Dune Sea, Scrub, Tall Grass, Marsh, Thicket |
| **Blocked** | Nothing behind it can be seen, and Units inside are hidden unless adjacent | Mangrove |

Two biomes would also hide Units from anyone outside them: **Tall Grass**, for Units on Foot, and **Wadi**, for any Unit.

### Trees

Trees stand on Forest, Jungle and Woodland battle tiles in proportion to the timber left on the campaign tile, so not every such tile has one. Felling thins them in a fixed order and regrowth brings the same ones back. They are worked out each time the map is loaded, and they block the view ([Vision: fog of war](../units/unit-mechanics.md#vision-fog-of-war)). How they are placed is in [Trees](../../campaign-and-battle-maps.md#trees).

### Altitude

Altitude is the average altitude of the tile, from -2 (deep water) through 0 (ground) to 5 (peak). The difference between adjacent battle tiles sets the incline steepness: 1 is moderate, 2 is steep, and 3 or more is a cliff. For movement, rivers and the sea count as height 0, while a lake on high ground keeps its own height. Each level climbed costs extra, and some slopes and cliffs are closed to some Units — see [unit-movement.md](../units/unit-movement.md#terrain).

Even a **plain** is generated with small tree outcrops, rocks, or other features to make battle more
interesting. Coastal waters may have reefs, sandbanks, tiny islands, or occasional shipwrecks.

### Altitude and sight

**Built**, in `BattleFieldOfView`. High ground lets a Unit see further, see over things, and watch troops below that cannot see it. Low ground hides it.

Each tile has one of eight levels:

| Level | -2 | -1 | 0 | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| | Deep water | Shallow water | Ground | Low | Medium | High | Very high | Peak |

For sight, water counts as 0, and a tree adds 2 levels to the top of its tile. A tile is then checked in three steps.

#### 1. Is it in range?

```
range = Sight × 5 + the level the Unit stands on
```

Ground and water add nothing. A diagonal counts as one tile. The 5 is the `BattlefieldSightMultiplier` setting.

| Standing on level | 0 | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- | --- |
| Range with a Sight of 1 | 5 | 6 | 7 | 8 | 9 | 10 |
| Range with a Sight of 2 | 10 | 11 | 12 | 13 | 14 | 15 |

#### 2. Is anything in the way?

A straight line is drawn from the Unit's eye to the target, each half a level above its tile. A tile in between blocks the view when its top reaches that line. Where the line passes exactly between two tiles, both have to block it.

The Unit's own tile and the target's never block. A Unit among trees can see out, and a tree can be seen although what is behind it cannot.

Examples, with a Sight of 1 and open ground at level 0 beyond:

| The Unit stands | What it sees |
| --- | --- |
| On flat ground, with a rise of one level 2 tiles away | The rise, and nothing level with the Unit behind it |
| On flat ground, with a tree 2 tiles away | The tree, and nothing behind it |
| On level 2, with a tree on the ground beside it | The tree, then nothing until the 5th tile. It sees over the tree from there to the 7th |
| At the edge of a level 3 cliff | Everything out to the 8th tile |
| One tile back from that edge | The edge, then only the 7th and 8th tiles. The cliff hides the ground below it |

So the **edge** of high ground is the place to watch from, and a Unit close under a cliff is hidden from anyone standing back from the edge.

#### 3. Are enemies on it seen?

Ground that passes the first two steps is **explored**: the Player sees the terrain. To see enemies there, it must also be **watched**. Ground level with the Unit or below it always is. Ground above it is watched only when both of these hold:

- **It is not too far up.** `distance + 2 × levels above the Unit` is no more than the Unit's range without its height bonus.

  | Levels above the Unit | 1 | 2 | 3 | 4 | 5 |
  | --- | --- | --- | --- | --- | --- |
  | Seen up to, with a Sight of 1 | 3 tiles | 1 tile | Never | Never | Never |
  | Seen up to, with a Sight of 2 | 8 tiles | 6 tiles | 4 tiles | 2 tiles | Never |

- **It is not on top of a cliff.** It must be less than 3 levels above the Unit, or above the last tile before it on the line of sight. On a gradual slope a Unit can see enemies well above it. At the top of a cliff it cannot, from any distance.

#### What this means in play

- **Exploring works both ways, but watching does not.** Troops on a cliff can watch a Force below that only sees empty ground above it.
- **Hilltops** see furthest. **Valleys** hide what is in them until somebody reaches the edge, or looks from high enough.
- **A rise of one level** is enough to hide a Force behind it from Units on flat ground.
- **Attacking uphill** means advancing on troops that may not be visible yet.
- A watched enemy is only shown to the Command that sees it. See [What a Command does in battle](combat.md#what-a-command-does-in-battle).

Night and weather are to reduce the range in step 1. See [Vision: later plans](#vision-later-plans).

### Terrain improvements

Terrain improvements (especially fortifications) are visible and potentially active on the battle
map.

- Possibly, when a unit first fortifies, the player designs the fortifications (from available tech
  and assets) and they are built over time. The UI must be quick, and fortifications must be
  built **before** the player sees their foe (so they can't be tailored to the attacker).
- A **farm** improvement uses most of the land (except edges); no fortifications can be built on the
  used area — the farm must be destroyed first.
- Possible land features: forests, tree outcrops, rock outcrops, marshes, hills, valleys, cliffs,
  lakes, rivers, bridges, reefs.

### Fortifications

Some fortifications are **passive** (e.g. fence, tank trap) and block movement. Others are
**active** and fire on the enemy — active fortifications get **1 turn per round** if visible enemy
units are within range.

> Open question: should active fortifications fire blindly? Defending Forces with high enough
> **Discipline** can target specific enemies; lower-ranked soldiers fire at a random enemy in range.

| Function | Sub-function | Examples | Notes |
| --- | --- | --- | --- |
| MOVEMENT | Impede | Palisade | Blocks all movement |
| | | Walls (wood/stone) | Blocks all movement except tanks |
| | | Medium/large wall (wood/stone/concrete) | Blocks movement; +range for units on top; defensive bonus |
| | | Moat | Blocks movement; can be forded |
| | | Tank traps | Block tank movement |
| | | Horse "x" sticks | Block cavalry movement |
| | Slow | Embankment | Slows movement |
| | Speed up | Road | |
| | Extra paths | Tunnel / tunnel entrance / teleporter | |
| HEALTH | Injure on cross | Caltrops, man traps, anti-personnel mine, anti-vehicle mine, naval mine, laser grid | |
| | | Barbed wire | Damages human units only |
| | Heal | Medic tent | Increases unit survival likelihood |
| SIGHT | Increase | Fire | +sight at night / bad weather |
| | | Tower | +sight of surroundings; +range for units on top |
| | | Underground/underwater sensors, radar | |
| | Decrease | Signal jammer, hidden bunker | |
| | | Camouflage | Makes a unit on the tile less likely to be seen |
| DEFENSE | Defensive bonus | Trenches, bunker | Defence against ranged units |
| DETONATION | Detonation points | Claymore | |
| | | Oil bags | Ignitable by archers; lights up the tile (chance of fire spread?) |
| ACTIVE ATTACK | Active weapons | Catapult, artillery, turret | |
| EXPERIENCE | +experience | Command tent | +experience points for defenders |
| TERRAIN | Change terrain | Clear forest (preserve asset), despoil forest (destroy asset), desecrate land (poison/unusable), scorched earth, clear rocks | |
| MORALE | Damage morale | Speaker system | |

**Persistence:** fortifications built *during* combat do **not** remain after the battle. Any
*destruction* of pre-existing fortifications **is** kept after a battle.

### Vision: later plans

None of this is built. Each rule belongs to the feature it depends on.

| Depends on | Rule |
| --- | --- |
| Fortifying | A defender that has been fortifying the tile starts with the whole battle map explored, as the tile's owner does, because it has spent time learning the ground. |
| Fortifying | Fortified Units have positions set before the battle, and watch the map from them. |
| Structures on battle maps | Full exploration includes the structures that stood there when the battle began. |
| Structures on battle maps | Some structures are **active**, such as turrets, and watch the map themselves. What they watch is shown whichever Force is selected, and also when none is. A structure can be selected as a Force can. |
| Alliances | An ally of the tile's owner also starts with the whole battle map explored. |
| Ranged combat | Open question: does a Unit that attacks from high ground, where its target cannot see it, reveal itself? |
| Day/night and weather | Night and bad weather reduce Sight. Sight range is worked out in one place so that this can be added there. |

Battle maps have no detection, to keep them simple. If hiding on a battle map is wanted later, it should be much less forgiving than on the campaign map: only a small Force of 5 troops or fewer could stay hidden, with a chance of at most 50% depending on Detection and Visibility, and only for a short time. Camouflaged snipers are the example.

## Open questions

- Where a tile is ocean surrounded by ocean, should one battle map be reused? See [One map for each campaign tile](#one-map-for-each-campaign-tile).
- Should active fortifications fire blindly? See [Fortifications](#fortifications).
- Does the Player design their fortifications when a unit first fortifies? See [Terrain improvements](#terrain-improvements).
- Does a Unit that attacks from high ground, where its target cannot see it, reveal itself? See [Vision: later plans](#vision-later-plans).
- Should small Forces ever be able to hide on a battle map? See [Vision: later plans](#vision-later-plans).
- If a tile may only hold so many troops, does its ground change the limit? See [Troop cap](combat.md#troop-cap).
- Is the effect of biomes on sight still wanted as BM-12 designed it, and how much does Obscured ground shorten sight? See [Sight](#sight).
- Hiding in Tall Grass, Wadi and Mangrove conflicts with the rule that an enemy on a watched tile is always shown. Which one holds? See [Sight](#sight) and [Vision: later plans](#vision-later-plans).
- Does high ground also help a Unit to attack or defend, or only to see? [Ranged attack](../units/unit-mechanics.md#ranged-attack) says it slightly increases range. See [Altitude and sight](#altitude-and-sight).
