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

### Trees

Trees stand on Forest, Jungle and Woodland battle tiles in proportion to the timber left on the campaign tile, so not every such tile has one. Felling thins them in a fixed order and regrowth brings the same ones back. They are worked out each time the map is loaded, and they block the view ([Vision: fog of war](../units/unit-mechanics.md#vision-fog-of-war)). How they are placed is in [Trees](../../campaign-and-battle-maps.md#trees).

### Altitude

Altitude is the average altitude of the tile, from -2 (deep water) through 0 (ground) to 5 (peak). The difference between adjacent battle tiles sets the incline steepness: 1 is moderate, 2 is steep, and 3 or more is a cliff. For movement, rivers and the sea count as height 0, while a lake on high ground keeps its own height. Each level climbed costs extra, and some slopes and cliffs are closed to some Units — see [unit-movement.md](../units/unit-movement.md#terrain).

Even a **plain** is generated with small tree outcrops, rocks, or other features to make battle more
interesting. Coastal waters may have reefs, sandbanks, tiny islands, or occasional shipwrecks.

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
