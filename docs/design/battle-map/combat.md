# Battle Map Combat

How a battle on the battle map starts, deploys, is fought and ends. The map itself is in [battle-maps.md](battle-maps.md), and what the Player sees and clicks is in [battle-map-interface.md](battle-map-interface.md). How a single attack is worked out is in [units/combat.md](../units/combat.md).

> In this document, **Unit** means one fielded body of soldiers - the thing that is placed, moved and fought with on the battle map. Where several Units act under one commander, that is a **Command**; **Force** covers either. See [Terminology.md](../../Terminology.md). 
>
> Claude: Always use the right term, and confirm if it looks like I've used the wrong one.

## Triggering a battle

Definitions:

- A unit is **assaulting** an enemy when it attempts to enter the same tile.
- A unit being assaulted is **defending**. A defender may be:
  - **resting** (stationary on the tile),
  - **fortifying** (actively preparing a defensive position),
  - **preparing to ambush**, or
  - **hiding** (hoping not to be seen).
- A stationary **ranged** unit can attack an enemy on a tile within its range of fire.

A battle occurs when an empire moves a Force onto a tile holding another (non-allied) empire's Force that it has **spotted**. Hiding is the default, so stepping onto a tile with an enemy Force that has not been spotted is an ordinary move, and the two share the tile. A side that has spotted the other may choose to start a battle on its own Turn; nothing starts one automatically, so two Forces that have spotted each other share the tile until either Player attacks. Every battle records whether each side had spotted the enemy when it began. The spotting rules are in [campaign-map/vision.md](../campaign-map/vision.md#spotting-and-battle).

## Deployment design

> Design, not built. What is built today is in [Starting positions — interim placement](#starting-positions--interim-placement), [Deploying](#deploying) and [Dividing a Command or a unit](#dividing-a-command-or-a-unit).

How firm each part is:

| Part | State |
| --- | --- |
| A unit can stay whole on one tile, or divide into its formations | Agreed, and built |
| Units can split and merge during the battle, to react to what happens | Agreed. Splitting is built, merging is not |
| A cap on the troops on one tile, whatever their structure | Wanted. How it is measured is open |
| One [Unit Type](../../Terminology.md) on each tile, even within a Command. Several units of that type can share it | Agreed, and built |
| Everything marked **Proposed** below | A suggestion to react to |

### One Unit Type on each tile

Two Forces can never share a tile. Within **one Command**, a tile can hold several units, or parts of them, but only of one [Unit Type](../../Terminology.md). How that is enforced is in [Dividing a Command or a unit](#dividing-a-command-or-a-unit).

**Why:**

- It helps to prevent a giant stack of death, together with the [troop cap](#troop-cap).
- [An attack](../units/combat.md) is worked out between one attacker and one defender. A mixed tile would need rules for who is hit, who counter-attacks and whose armour counts.
- Position matters more when units stand apart: spearmen have to stand in front of the archers they protect.
- Each Unit Type moves at its own speed, rather than at the speed of the slowest in a mixed group.

**What it costs:** more pieces to deploy and to move. See [the interface ideas](battle-map-interface.md#ideas).

### How deployment would work

1. Each unit is given a deployment area as the battle starts, as it is today.
2. A Command is listed in the panel with a separate entry for each of its Unit Types, as it is today.
3. Before deploying, the Player can divide an entry between its units and their formations, and each part becomes an entry of its own. Until they are deployed, parts of one Unit Type can be put back together.
4. A unit above the [troop cap](#troop-cap) has to be divided before it can deploy.
5. The Player drags each entry onto a free tile of its own in its deployment area.
6. Anything that is not deployed can wait for a later battle turn, as it can today.

**Dividing a unit.** With a smallest formation of 10, a unit of 100 spearmen can deploy and move as:

- one group of 100 on one tile, if the cap allows it; or
- any combination of multiples of 10, each on its own tile, such as 10 + 40 + 50, 10 + 20 + 70, or ten groups of 10.

### What a Command does in battle

- On the **campaign map** a Command makes movement convenient, as it moves as one Force. That does not change.
- On the **battle map** its units share what they see with each other and with nobody else, however it is divided. The parts of a divided unit share sight in the same way. That is built and does not change.
- Apart from letting units of one type share a tile, shared sight is the only benefit a Command has in battle.

**Idea, not agreed:** units fight better near their commander, or beside others of their Command. Players would want to keep a Command close together, but in a line that can be flanked rather than in a stack.

### Room to deploy

An edge area is one row or column, and the centre is the middle third of the map both ways:

| Battle map size | Tiles in an edge area | Tiles in the centre |
| --- | --- | --- |
| 18 (smallest) | 14 | 36 |
| 27 (default) | 23 | 81 |
| 51 (largest) | 47 | 289 |

With one Unit Type on each tile and a cap, a large army no longer fits. At a cap of 100, for example, an edge of the default map holds 2,300 troops, while a Colonel can lead a single unit of 3,200. Either the area is made deeper, or armies arrive over several battle turns.

## Troop cap

> Design, not built.

There is a limit to how many troops can stand on one tile at any time, whatever their structure. It applies to deploying, moving, splitting and merging. This is the main defence against a stack of death: one Unit Type on each tile does not prevent one, as a single unit can be very large.

**Proposed:**

- **Measure space, not heads.** Each body takes up an amount of space, so a tile might hold 100 infantry, 40 cavalry or 5 tanks. The Player sees it as a plain "max per tile" on each unit. A flat headcount is simpler, but treats 100 tanks like 100 men.
- **Count the wounded.** They take up space, and otherwise a tile could go over its limit as they recover.
- **Let any unit divide to fit.** An unled unit, or one whose size is not a whole number of its smallest formation, only moves whole in a battle today. Above the cap it could never deploy, so it would divide by headcount instead. The same goes for a player whose smallest formation is larger than the cap.

## Deployment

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

How the undeployed units are listed is in [Deployment panel](battle-map-interface.md#deployment-panel). An enemy's undeployed units are never sent to the Player.

### Deploying

The Player drags each entry of the `ForceDeploymentPanel` onto its own tile of the battle map.

- A Force can be deployed on any free tile in its deployment area, and the whole entry deploys together.
- A tile holds one Force, whoever owns it, and only one Unit Type. A group that mixes types is refused until it is divided. A Force with no troops left does not hold its tile.
- Each drop is saved straight away and is final: the Force leaves the panel, and cannot be placed again, put back or regrouped.
- Deploying costs no movement, but is only allowed during the Player's own battle turn. A Force can be left in the panel for a later one.
- Before deploying, the Player sees the ground only where they own the campaign tile, attacking or defending, or have explored it in an earlier battle.
- `POST /force-orders/deploy` (`DeployForceHandler`) takes the `BattleUnit` ids of one whole group and a tile. No `ForceOrder` is recorded.
- Every deployment also updates the `Battle` row, so of two sent at the same moment the second fails its `RowVersion` check and two Forces cannot share a tile. `BattleUnit.BattleMapTileId` is a concurrency token, so a Force cannot be deployed and divided at once.

Once deployed, a Force can be moved. See [Stepping a Force on the battle map](../units/unit-movement.md#stepping-a-force-on-the-battle-map--built).

### Dividing a Command or a unit

A Player can divide a Command, or a single unit, into groups before deploying it. The Command and its units are not changed, so they are whole again when the battle ends.

- A `BattleUnit` is a whole unit in a battle, or one piece of it, with its own size, healthy and wounded troops, battle movement and tile. The pieces of a unit always add up to its `UnitInstance`, which campaign systems keep reading as one unit. No piece is the original.
- `BattleUnit.BattleGroupNumber` says which group it is in. Null is the part that was not separated. Pieces of one unit in the same group are always one `BattleUnit`.
- On the battle map a Force is one group of a Command. Each takes one tile. The groups of one Command share everything they see.
- A group holds one Unit Type, though it can hold several units of it (`BattleTileRules`). As the battle starts, a Command is given a group for each of its types. Dividing, deploying and splitting all refuse a group that mixes them.
- A Command can be cut between its units, and a commissioned unit between its formations. A formation can share a group with other units of its type in its Command. A unit larger than the largest formation its Player may field divides too. An unled unit, or one whose size is not a whole number of its smallest formation, only moves whole.
- Troops and wounded are shared out by size, as in a campaign split. A piece left with no troops is refused.
- It is free, needs no turn and can be changed until a group is deployed. A deployed piece keeps its troops, and changes group only by being split on the map. What is still waiting can be divided again, but cannot join a group that is already on the map.
- No cargo moves, and Carrying Capacity is not checked.
- Each group has its own [Movement Mode](../units/unit-movement.md#movement-mode-on-the-battle-map), which can be changed only once it is deployed. What is waiting therefore shares its Command's mode, and keeps it however it is divided or rejoined.
- `PUT /force-orders/battle-groups` (`SetBattleGroupsHandler`) takes the pieces of each group, each a unit id and a size, which together must be everything the Force has undeployed. The first group takes the null number where it is free, and one group for each Unit Type puts the Force back together. The undeployed `BattleUnit` rows are replaced in one save, and no `ForceOrder` is recorded.

A deployed Force can be split again on the battle map, with the Split action in the toolbar of the selected Force. It is offered to a group of several units, and to a lone commissioned unit with formations to cut:

- It is cut between its units and their formations by the same rules as before deployment, and only during the Player's own battle turn. A unit's formations come from its size in the battle, not the troops it has left.
- Exactly one part stays where it is. Each other part goes to a neighbouring tile of its own, so nine parts are the most. The tiles are judged as for a [step](../units/unit-movement.md#stepping-a-force-on-the-battle-map--built), but only for the units in that part, so ground closed to horses is still open to a part on foot. A formation is judged as the unit it is cut from.
- Every unit in the group pays 1 battle movement, including those that stay. Each piece of a unit that is cut starts with the movement the unit had left and pays for itself. A unit or piece that moves also pays what its [step](../units/unit-movement.md#stepping-a-force-on-the-battle-map--built) would normally cost, and cannot go to a tile when it lacks the movement for both. As with a step, a unit with its full allowance can always go one tile, for everything it has.
- `POST /force-orders/battle-split` (`SplitBattleForceHandler`) takes the pieces of each part, each a `BattleUnit` id and a size, and the direction it goes, which is null for the part that stays. Together the pieces must be the whole group at its full size, so an order sent twice is refused the second time. The piece that stays keeps its `BattleUnit`, or the first piece does when none stays, and every other piece is a new one. A part that moves is recorded as a step and takes the lowest group number that nothing else in the Command has. If anything is refused, nothing changes.
- Every part keeps the Movement Mode the group had.

The dialogs for both are in [Splitting](battle-map-interface.md#splitting).

## Merging

> Design, not built. Today, parts can only be put back together before they are deployed.

Splitting and merging during the battle let the Player react to what happens on the ground. For example, a unit spreads out to cross open ground under fire, then closes up before it meets the enemy. The enemy has a turn in between, so the timing matters.

**Proposed:**

- **Action:** a part steps onto the tile of another part, and they become one group.
- **Who:** only parts of the same unit. Two different units may have different veterancy, and would have to come apart again after the battle with their losses kept separately.
- **Cost:** the step, plus 1 battle movement for every part involved, the same as a split. If it were free, units could scatter and regroup every turn at no cost.
- **Movement:** the merged group has the lowest movement left of its parts, so merging never restores any.
- **Movement Mode:** the merged group takes the most visible mode of its parts: Unafraid, then Forced March, Normal and Stealth. Merging therefore never hides a part that was easier to see.
- **Cap:** refused when the total would be over the [troop cap](#troop-cap).
- **Losses:** healthy and wounded troops are added up, so a part of 50 that is down to 40 and another that is still at 50 make a unit of 100 with 90 troops left.

## Fighting

> Every battle mechanic is still up for debate. How a single attack is worked out is sketched in [units/combat.md](../units/combat.md), and facing, flanking and range in [units/unit-mechanics.md](../units/unit-mechanics.md). None of it is built.

The aim is that massing and spreading out are both worth doing at different moments:

| | Good for | Risk |
| --- | --- | --- |
| **Massed** on one tile | Hitting hard and surviving in melee | Ranged weapons, and being surrounded |
| **Spread** over several tiles | Crossing ground under fire, covering ground, flanking and blocking | Being beaten one group at a time |

- **Ranged weapons** will decimate large groups of troops.
- **Flanking** and similar tactics may do more damage.

The draft numbers favour massing. Attack and defence both grow with the number of troops, and a defender dies outright when the attack is more than 1.5 times its defence, so a group of 10 is likely to be wiped out by a group of 100. Against that, each extra enemy beside a defender takes only about 5% off its defence, or 20% when one stands opposite the attacker.

## Battle flow

The battle is divided into **rounds**, executed in real time:

- In each round every player takes one battle turn, in which they move any of their units. The **attacker** normally goes first ([turn-structure.md](../turn-structure.md#battle-turns)), but a concealed Force springing a trap takes the first turn instead — see [Ambush and recon battles](#ambush-and-recon-battles).
- How far a unit moves in a round, and when its movement is restored, is in
  [unit-movement.md](../units/unit-movement.md#rounds).
- A battle lasts at most **X rounds** (suggested: 2× the turns it takes the slowest unit to cross
  the map). At round `X − 3`, the **defender is given perfect vision** of all enemy units.

## Ambush and recon battles

How a Force comes to be hidden on a tile in the first place, and the per-round chance of it being
spotted, is in [vision.md](../campaign-map/vision.md#ambush-and-recon).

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

## Open questions

**Deployment and tiles**

- Is any pairing of Unit Types worth an exception to one type on each tile, such as a general with a bodyguard, or artillery with an infantry escort?
- Is the deployment area made deeper for large armies, or do they arrive over several turns?
- A deployment is final today. Should the Player be able to rearrange units until their first battle turn ends?
- Should an undeployed part be able to join a part of the same unit that is already on the map?

**Troop cap**

- Is it measured as space or as headcount, and what is the limit?
- Does it grow with technology, or change with the ground or fortifications?
- Does it also limit the size of formation a player can design?

**Splitting and merging**

- Should two depleted units of the same type be able to combine during a battle?
- What does merging cost?
- One split makes at most nine parts, one that stays and one for each tile around it. Is that enough?

**Fighting**

- When an attacker enters a defender's tile and wins, does it take the tile? Today a step onto any occupied tile is refused.
- How much damage do ranged weapons do to a large group, and does it depend on how full the tile is?
- How strong does flanking have to be to make splitting worthwhile?
- Should a Command give a bonus in battle beyond shared sight?
- Do manoeuvres such as Porcupine need a minimum number of troops on the tile, or neighbours in line?

**Where these notes disagree**

- **Who goes first:** [Battle flow](#battle-flow) and [turn-structure.md](../turn-structure.md#battle-turns) say the attacker. [Ambush and recon battles](#ambush-and-recon-battles) says rounds start with the defender, and builds its argument on that.
- **When a battle starts:** [Triggering a battle](#triggering-a-battle) says two Forces that have spotted each other share the tile until one attacks. [Ambush and recon battles](#ambush-and-recon-battles) says there is a battle once they can see each other.
- **What an ambusher has explored:** [Ambush and recon battles](#ambush-and-recon-battles) gives it the whole map, then limits that to tiles inside the ambushed Player's territory.
- **Size of the assaulter's zone:** [Starting positions — assaulter](#starting-positions--assaulter) says it is big enough for every unit. The area that is built is a single row.
