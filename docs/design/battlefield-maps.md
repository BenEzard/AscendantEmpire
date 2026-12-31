# Battlefield Maps

Battlefield maps are the tactical maps where battles play out. Most combat happens here — the
exceptions (artillery bombardments, plane sorties, ICBMs) occur on the [campaign map](campaign-map/README.md).

> In this document, **Unit** means one fielded body of soldiers - the thing that is placed, moved and fought with on the battle map. Where several Units act under one commander, that is a **Command**; **Force** covers either. See [Terminology.md](../Terminology.md).

## Triggering a battle

Definitions:

- A unit is **assaulting** an enemy when it attempts to enter the same tile.
- A unit being assaulted is **defending**. A defender may be:
  - **resting** (stationary on the tile),
  - **fortifying** (actively preparing a defensive position),
  - **preparing to ambush**, or
  - **hiding** (hoping not to be seen).
- A stationary **ranged** unit can attack an enemy on a tile within its range of fire.

A battle occurs when an empire moves a Force onto a tile holding another (non-allied) empire's Force that it has **spotted**. Hiding is the default, so stepping onto a tile with an enemy Force that has not been spotted is an ordinary move, and the two share the tile. A side that has spotted the other may choose to start a battle on its own Turn; nothing starts one automatically, so two Forces that have spotted each other share the tile until either Player attacks. Every battle records whether each side had spotted the enemy when it began. The spotting rules are in [campaign-map/vision.md](campaign-map/vision.md#spotting-and-battle).

On the first battle on a tile, a **battlefield map is generated**; subsequent battles reuse it.

Each side gets its own fog-of-war view of the battlefield map when the battle starts. A player fighting on a tile they own starts with the whole map explored: its ground, but not the enemies on it. Everybody else starts with none of it, apart from what they explored in an earlier battle there. What counts as owning the tile is in [campaign-map/tile-ownership.md](campaign-map/tile-ownership.md), and what an ambusher sees is in [Ambush and recon battles](#ambush-and-recon-battles). See [Player Battle Map](../campaign-and-battle-maps.md#player-battle-map-gameplayerbattlemap).

What a Unit can see during the battle is in [Vision: fog of war](units/unit-mechanics.md#vision-fog-of-war), and what later features add is in [Vision: later plans](#vision-later-plans).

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
means, is in [unit-movement.md](units/unit-movement.md#boundaries-and-the-safe-zone).

The boundary is generated and is part of the battle map's size, and a step across the red border is refused. Nothing can be placed in the boundary yet, so its other rules are not built. A river on the campaign map runs along the line between the boundary and tile E. How it is drawn is in [Rivers](../campaign-and-battle-maps.md#rivers).

### Geography type

If the geography is hilly, individual hills are rendered — opening up vantage points, blind spots
(valleys), and strategic locations (hilltops). Assets like forests are rendered and impose
movement and sight penalties.

### Trees

Trees stand on Forest, Jungle and Woodland battle tiles in proportion to the timber left on the campaign tile, so not every such tile has one. Felling thins them in a fixed order and regrowth brings the same ones back. They are worked out each time the map is loaded, and they block the view ([Vision: fog of war](units/unit-mechanics.md#vision-fog-of-war)). How they are placed is in [Trees](../campaign-and-battle-maps.md#trees).

### Altitude

Altitude is the average altitude of the tile, from -2 (deep water) through 0 (ground) to 5 (peak). The difference between adjacent battle tiles sets the incline steepness: 1 is moderate, 2 is steep, and 3 or more is a cliff. For movement, rivers and the sea count as height 0, while a lake on high ground keeps its own height. Each level climbed costs extra, and some slopes and cliffs are closed to some Units — see [unit-movement.md](units/unit-movement.md#terrain).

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

## How a battle works

### Starting positions — defender

Depends on what the defender was doing:

- **Resting** → placed in a random zone (a contiguous set of tiles); the player then places each
  unit onto those tiles (one unit per tile).
- **Fortifying** → starts in the predefined positions chosen earlier.
- **Ambush** → sees where the ambushed Force has been placed — auto-placed in the **centre third**,
  see [Ambush and recon battles](#ambush-and-recon-battles) — and *then* sets its own unit positions.
- **Hiding** → places units *before* seeing where the assaulting units are.

### Starting positions — assaulter

Placed in a zone along the side of the battle map they entered the campaign tile from. Each zone is
big enough for every unit. Certain advances/settings let a player shuffle units along their edge
before the battle begins.

Walking into an **ambush** is the exception: the assaulter is placed in the centre third of the map
instead of on the edge it came from, and chooses nothing. See
[Ambush and recon battles](#ambush-and-recon-battles).

### Starting positions — interim placement

What is built today. The defender's stance isn't modelled.

As the battle starts, each unit joins it (`UnitInstance.BattleId`) and is given a deployment area, saved as `UnitInstance.DeploymentArea`: north, east, south, west or centre (`BattleDeploymentAreaRules`). It also gets a `BattleUnit`, which stands for it in the battle. While that has no `BattleMapTileId` the unit is **undeployed**: it is in battle and can do nothing on the campaign map, but it is not on the battle map, sees nothing there and cannot be seen.

- Each **attacker** starts from the edge it entered by: the edge behind the direction of its own latest step onto the tile. Stepping North means it starts on the south edge. One Player's attackers can start from different edges.
- A **diagonal** step came in through a corner, so one of the two edges beside that corner is chosen at random, from the game's seed. Attackers that stepped in the same direction get the same edge.
- An attacker with no recorded step takes the edge of the attacker that stepped there last. When none has one, they all start on the south edge.
- The **defenders** start on the opposite edge when every attacker shares one edge. When the attackers start from two or more edges, the defenders start in the centre: the middle third of the map both ways.
- An edge area is the first row or column inside the red border.

While the Player has undeployed units, the side panel has a **Deployment** tab, and opens at it as the map opens. Its `ForceDeploymentPanel` is headed by the Player's ruler, title first, and lists the units in one section for each area, headed by the area and how many entries it still has to deploy. Clicking a **Forces to deploy** notification opens the tab at that Force's section. A border surrounds each Command, or unit in no Command, and each of its groups is one entry inside; one that is not divided is a single group. An entry shows the unit's name and its healthy troops, as in "Settler (30)". A group of several units shows its largest unit's picture, the Command's name and their healthy troops together. An enemy's undeployed units are never sent to the Player.

### Deploying

The Player drags each entry of the `ForceDeploymentPanel` onto its own tile of the battle map.

- Clicking an entry scrolls to where it can be dropped: sideways to the column for west or east, or to the first row of the area for north, south or centre. A faint green rectangle marks the area until the map is clicked or a Force is deployed there.
- While an entry is dragged, the rectangle marks its deployment area, and the tile it would land on is marked more strongly. A drop on a free tile inside it deploys everything in the entry. A drop anywhere else changes nothing.
- A tile holds one Force, whoever owns it. A Force with no troops left does not hold its tile.
- Each drop is saved straight away and is final: the Force leaves the panel, and cannot be placed again, put back or regrouped.
- Deploying costs no movement, but is only allowed during the Player's own battle turn. A Force can be left in the panel for a later one.
- The deployed Force is selected, so that what it sees shows at once. Before that, the Player sees the ground only where they own the campaign tile, attacking or defending, or have explored it in an earlier battle.
- `POST /force-orders/deploy` (`DeployForceHandler`) takes the `BattleUnit` ids of one whole group and a tile. No `ForceOrder` is recorded. A refusal leaves the Force in the panel, and the reason is shown.
- Every deployment also updates the `Battle` row, so of two sent at the same moment the second fails its `RowVersion` check and two Forces cannot share a tile. `BattleUnit.BattleMapTileId` is a concurrency token, so a Force cannot be deployed and divided at once.

Once deployed, a Force can be moved. See [Stepping a Force on the battle map](units/unit-movement.md#stepping-a-force-on-the-battle-map--built).

### Dividing a Command or a unit

A Player can divide a Command, or a single unit, into groups before deploying it. The Command and its units are not changed, so they are whole again when the battle ends.

- A `BattleUnit` is a whole unit in a battle, or one piece of it, with its own size, healthy and wounded troops, battle movement and tile. The pieces of a unit always add up to its `UnitInstance`, which campaign systems keep reading as one unit. No piece is the original.
- `BattleUnit.BattleGroupNumber` says which group it is in. Null is the part that was not separated. Pieces of one unit in the same group are always one `BattleUnit`.
- On the battle map a Force is one group of a Command, or of a unit in no Command. Each takes one tile, so an undivided Command takes one tile. It is drawn as one marker, with the icon of its unit with the most healthy troops and a health bar for the whole Force. The groups of one Command, or of one unit, share everything they see.
- A Command can be cut between its units, and a commissioned unit between its formations. A formation can share a group with other units of its Command. An unled unit, or one whose size does not fit its tiers, only moves whole.
- Troops and wounded are shared out by size, as in a campaign split. A piece left with no troops is refused.
- The Split icon, at the top of each Command or lone unit with something to divide, opens the campaign map's split dialog on the groups as they are now, with each unled unit as a single card.
- It is free, needs no turn and can be changed until a group is deployed. A deployed piece keeps its troops, and changes group only by being split on the map. What is still waiting can be divided again, but cannot join a group that is already on the map.
- No cargo moves, and Carrying Capacity is not checked.
- `PUT /force-orders/battle-groups` (`SetBattleGroupsHandler`) takes the pieces of each group, each a unit id and a size, which together must be everything the Force has undeployed. The first group takes the null number where it is free, and one group puts the Force back together. The undeployed `BattleUnit` rows are replaced in one save, and no `ForceOrder` is recorded.

A deployed Force can be split again on the battle map, with the Split action in the toolbar of the selected Force. It is offered to a group of several units, and to a lone commissioned unit with formations to cut:

- It is cut between its units and their formations by the same rules as before deployment, and only during the Player's own battle turn. A unit's formations come from its size in the battle, not the troops it has left.
- Exactly one part stays where it is. Each other part goes to a neighbouring tile of its own, so nine parts are the most. The tiles are judged as for a [step](units/unit-movement.md#stepping-a-force-on-the-battle-map--built), but only for the units in that part, so ground closed to horses is still open to a part on foot. A formation is judged as the unit it is cut from.
- Every unit in the group pays 1 battle movement, including those that stay. Each piece of a unit that is cut starts with the movement the unit had left and pays for itself. A unit or piece that moves also pays what its [step](units/unit-movement.md#stepping-a-force-on-the-battle-map--built) would normally cost, and cannot go to a tile when it lacks the movement for both. As with a step, a unit with its full allowance can always go one tile, for everything it has.
- The split dialog shows the nine tiles below the parts, headed "Select destination after split", laid out and drawn as they are on the map but without heights. Tiles that cannot be chosen are hatched in red. Each part has a green tick once it has a tile, and says "Please select destination" until then. Force 1, the part the others are cut from, is always on the current tile and cannot be moved. Every other part has to be dragged onto a tile of its own. A tile closed to a part takes no drop and says why.
- `POST /force-orders/battle-split` (`SplitBattleForceHandler`) takes the pieces of each part, each a `BattleUnit` id and a size, and the direction it goes, which is null for the part that stays. Together the pieces must be the whole group at its full size, so an order sent twice is refused the second time. The piece that stays keeps its `BattleUnit`, or the first piece does when none stays, and every other piece is a new one. A part that moves is recorded as a step and takes the lowest group number that nothing else in the Command has. If anything is refused, nothing changes.

### Battle flow

The battle is divided into **rounds**, executed in real time:

- In each round every player takes one battle turn, in which they move any of their units. The **attacker** normally goes first ([turn-structure.md](turn-structure.md#battle-turns)), but a concealed Force springing a trap takes the first turn instead — see [Ambush and recon battles](#ambush-and-recon-battles).
- How far a unit moves in a round, and when its movement is restored, is in
  [unit-movement.md](units/unit-movement.md#rounds).
- A battle lasts at most **X rounds** (suggested: 2× the turns it takes the slowest unit to cross
  the map). At round `X − 3`, the **defender is given perfect vision** of all enemy units.

### Ambush and recon battles

How a Force comes to be hidden on a tile in the first place, and the per-round chance of it being
spotted, is in [vision.md](campaign-map/vision.md#ambush-and-recon).

**An ambush triggers on pass-through**, not only on a Force ending its move there. The ambushed
Force's remaining movement points are **set to 0**, stranding it on the tile, and the battle begins.

- The **ambushed** Force is auto-placed, caught in the open: a group or line in the **centre third**
  of the map, at the top, middle or bottom of it. It chooses nothing.
- The **ambusher** then places its own units wherever it likes, having seen where its victim stands,
  and **takes the first turn**.
- The ambusher has **full exploration of the battle map**, with fog of war still applying. Where the
  tile lies inside the ambushed Player's owned territory the ambusher gets full exploration of it;
  outside that territory it has explored only the tiles it saw in an earlier battle on this map.

**Recon** springs no battle on contact. If the Force that walked in stays on the tile, the
reconnoitring Player may choose to attack on their own turn:

| Recon Force was | Attacker | Moves first | Recon Force's placement |
| --- | --- | --- | --- |
| Still hidden | the recon Force | the recon Force | Auto-placed, no manual choice |
| Already spotted | the Force that moved in | the Force that moved in | Chosen as normal |

Either way the Force that moved onto the tile is placed on the edge it entered from, and the recon
Force sits in the **middle or back third** — never the front third.

Two opposing Forces only share a tile without fighting while at least one is hidden from the other;
once they can see each other there is a battle, and the Force that was *seen* defends.

A concealed Force that **springs** the trap takes the first turn — the ambusher, and a still-hidden
recon Force that chooses to attack. That inverts the usual order, since
[Battle flow](#battle-flow) alternates rounds *starting with the defender* and so ordinarily sends
the Force that moved in second. An ambush satisfies both rules at once: the ambusher is a defender by
[Triggering a battle](#triggering-a-battle) ("a defender may be *preparing to ambush*") and is also
the one springing it. A **spotted** recon is the exception in the other direction — concealment is
already lost, so the Force that moved onto the tile both attacks and moves first.

## Battle objectives

When Empire A moves onto a tile with Empire B, one of the following must happen:

- **≥ 85% of one side is destroyed** — the first side to do this wins.
- **One side's survivors reach the opposite edge** (from where they started) without destroying 85%
  of the enemy — the attacker wins; the units on the edge are "safe" and pass through to the
  adjacent campaign tile (which may trigger a new battle).
- **The maximum number of battle rounds is exceeded** — the **defender wins**; surviving enemy units
  are repulsed to the tile they came from.
- **The attacker retreats** (via a button) — 30% of the remaining force, at random, is killed.
- **The defender retreats** — the attacker wins; on the following campaign turn the attacker may
  destroy all fortifications.

## Battle manoeuvres

- **Tuxedo** — significantly reduces missile damage; slows movement.
- **Porcupine (phalanx)** — attack bonus against cavalry.
- **Shield wall**.
