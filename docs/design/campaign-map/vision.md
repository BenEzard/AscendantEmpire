# Vision on the campaign map

Part of the [Campaign Map](README.md) design.

What a Force or Building can see is determined by both **Sight** and **Detection**.

> This section is the *design* of vision. For how it is stored, sent to the client and drawn —
> explored ground versus ground currently watched — see [Fog of War](../../fog-of-war.md).

Rivers are not part of any of this. They do not block sight, and they are **explored terrain**: a
player sees a river on ground they have explored whether or not anything is watching it, and an edge
shows as soon as either of its two banks has been explored. See
[tiles.md](tiles.md#what-a-player-is-shown).

## Sight

Sight is the ability to see the *geography of the land, buildings, and certain assets* from a
distance. It is determined by:

- the Sight value of the observer, worked out by the rules below;
- the presence of specialists with a `SIGHT_PERK`;
- the geography type of the occupied and surrounding tiles;
- the biome type of the occupied and surrounding tiles;
- vision-blocking infrastructure (e.g. a border wall).

A unit automatically sees the tile it occupies. For every additional point of unit sight it may see
one more tile, provided nothing impedes the line of sight.

### How an observer's Sight is worked out

- A **Unit's** Sight is the **sum** of the Sight values of its components — the base and everything
  fitted to it. Sight is authored per component and is optional: a component with no Sight value
  contributes nothing, so a Unit built entirely from such components sees only the tile it stands on.
- A **Command's** Sight is the **maximum** Sight of the Units within it. A Command does not add its
  members' Sight together.
- A Unit or Command standing on a tile with a **Structure** sees `MAX(own Sight, Structure Sight)`.
- Two Commands standing on the same tile **do not** share Sight or Detection.
  They observe independently; neither lends the other its range.

> **Implementation note.** Every Unit and every Structure is emitted as its own map observer, and the
> revealed map is the union of what they each see. A union of ranges radiating from the same tile is
> arithmetically the maximum of those ranges, so the Command and Structure rules above already hold
> without being special-cased anywhere in the sight pipeline. Only the per-Unit sum is computed
> explicitly, at template compile time into `CompiledUnitTemplate.TotalSight`.
>
> The rules in this section are computed in exactly one place, the pure `FieldOfView` class, which both the live map read and the intelligence witness service use. See [intelligence-and-sightings.md](../intelligence-and-sightings.md#the-witness-service).

| Geography | Relative elevation | | Biome | Blocks sight |
| --- | --- | --- | --- | --- |
| Unexplored | 0 | | Unexplored | False |
| Ice | 0 | | Arid | False |
| Coastal | 0 | | Coastal | False |
| Ocean | 0 | | Desert | False |
| Plain | 0 | | Forest | True |
| Hilly | 1 | | Grassland | False |
| Mountainous | 3 | | Ice | False |
| Void | 10 | | Jungle | True |
| | | | Lake | False |
| | | | Mangrove | True |
| | | | Ocean | False |
| | | | Tundra | False |
| | | | Void | True |
| | | | Woodland | True |

### Standing in dense terrain

A sight-blocking biome takes an observer's sight away outright: it reports the tile it occupies and
nothing else. That beats the elevation bonus — a hilly jungle is still a jungle, and the extra height
buys nothing through the canopy.

There is one addition, and it is not a weakening of the blindness. A blinded observer also reveals
each **adjacent tile its own movement domain could not enter**:

| Observer | Reveals | Stays dark |
|---|---|---|
| A land force | Water, mountains, void | Every ordinary land neighbour |
| A ship | Land, mountains, void | Open water |
| A flier | Mountains, void | Everything passable |
| A **structure** | Judged as a land force | — |

Deep in a jungle every neighbour is ordinary land, so a land force reveals **nothing at all** and the
biome is exactly as concealing as it looks. On a jungle coast it reveals the sea and not the shoreline
beside it.

> **Why the addition exists.** With no sight, the only way left to uncover a neighbouring tile is to
> walk onto it. That works for land — step out of the jungle and look back — but not for anything the
> observer is barred from. A jungle-covered coastline could otherwise never reveal the sea beyond it,
> by any legal action in the game, and the same held for a mountain or void tile beside a jungle. The
> reveal is therefore not really *sight*; it is the map conceding what the player could never have
> gone to find out.

The rule asks the movement rules themselves, so "revealed" and "refused a step" are the same
question with the same answer. The map can never show water it would then let a force sail into, nor
refuse a step onto ground it had never revealed.

It asks the **tile** rules, not the step rules, and rivers are deliberately outside them. A river
belongs to the step across it rather than to either tile, and a tile beyond a Large river can still be
entered from another side — so a river changes nothing about what is revealed here.

A **structure** has no movement domain of its own and is judged as a land force. Without that, a
settlement founded on a coastal jungle would sit beside sea nothing could ever uncover — the force
that founded it was standing on the same blocking tile, so it revealed nothing either.

This is all a rule about the *occupied* tile. A sight-blocking tile further out still stops vision
dead at itself, exactly as before, and is what the sight path below is walking to find.

### Technical implementation of sight

For a unit at (40, 40) with a Sight value of 4:

1. If the occupied tile has a sight-blocking biome, the unit can see no further — sight is zero and the
   walk below never starts. It still reveals the neighbours it could not have reached; see
   [Standing in dense terrain](#standing-in-dense-terrain).
2. Calculate the coordinates of tiles surrounding the occupied tile in a rectangle.
3. For each, compute a **relative (focal-offset) grid** — how many x/y values return to the occupied
   tile — and note whether the tile is diagonal, on the same horizontal/vertical, and its radius.

**Sight path** — to find where obstacles block further vision, each tile has a **sight parent** from
which its value flows:

- the occupied tile has no parent;
- a radius-1 tile's parent is the occupied tile;
- tiles on a diagonal/horizontal/vertical from the occupied tile use the preceding tile;
- the remaining tiles are more complex — each quadrant is split into an upper and a lower triangle,
  and the parent is the diagonal tile for as long as possible (e.g. for radius 3, evaluating (2,7)
  looks back at (6,2) then (5,3)).

Notation: `US` = Unit Sight, `B` = Biome, `G` = Geography, `b` = buff, `p` = perk. A value of 200
gives a radius of 2.

| Occupied tile | R1 | R2 | R3 | Outcome |
| --- | --- | --- | --- | --- |
| US=100, B=Jungle (200b) | | | | `US > Bb` false → 0; current tile only |
| US=100, G=Hilly (200b;100p), B=Jungle (200b) | | | | `US > Bb` false → 0; current tile only |
| US=100, G=Plain (100b;0p), B=Arid (0b;0p) | | | | `US > Bb`=100; +Gp=100; see 1 tile |
| US=100, G=Hilly (200b;100p), B=Arid | B=Arid | B=Arid | | `US > Bb`=100; +Gp=200; see 2 tiles |
| US=100, G=Mountainous (300b;200p), B=Arid | B=Arid | B=Arid | B=Arid | `US > Bb`=100; +Gp=300; see 3 tiles |
| US=100, G=Plain, B=Arid | B=Jungle (200b) | | | see 1 tile, then blocked by Jungle |
| US=100, G=Hilly (200b;100p) | B=Jungle (200b) | | | see 1 tile, then blocked by Jungle |

## Detection

Sight decides which tiles an Observer can see. **Detection** decides whether it notices an enemy Force standing on one of them. Hiding is the default: an enemy Force inside a Player's Sight is not shown until it is **spotted**.

> Spotting is built: `SpottingRules` holds the chance and the seeded roll, `PlayerSpottedForce` records which Forces each Player has spotted, the `ReconcileSpottedForces` start-of-round process rolls and clears, and every step rolls through `ISpottingService`. [Spotting and battle](#spotting-and-battle) is built, including **Initiate battle** on the toolbar.

### Spotting

Every round, each Player rolls once for every enemy Force inside the Sight of their Observers or their allies'. A Force spotted by one ally is spotted by all of them; non-allied Players each roll for themselves.

**Once spotted, a Force stays spotted** for as long as it stays inside that Player's (or an ally's) Sight. It is lost only when it leaves every such Sight, and must be spotted afresh if it comes back.

A Force is also rolled for the moment it first enters a Player's Sight during a move in that round, so nothing can walk across open ground between rolls unseen. That roll is made before the move's sightings are written, so the [witness pass](../intelligence-and-sightings.md#the-witness-service) never reports a Force its Player has not spotted.

Each spotting records the round and the turn sequence it happened at. That is what decides which of two Forces was spotted first, and so which defends.

The roll is deterministic, seeded from the round, the observing Player and the Force, so re-running a pass never changes a result already reported.

What is spotted is the **Force**, which is a whole Command, whether it has one Unit or several. Spotting any Unit in a Command spots the Command, so its Units are shown or hidden together.

Splitting never hides anybody: every Force a split leaves behind is spotted by each Player who had spotted the original, with the same stamp and the same answer on a shared tile. Settlers who leave a party to build a camp are spotted in the same way.

The start of each round first clears every Force that has left a Player's Sight, then rolls for every enemy Force in it not yet spotted. A step rolls in both directions: every other Player who can see the moved Force at its destination rolls for it, and the moving Player rolls for every enemy Force now in their Sight. Spotting by one ally is copied to the rest, keeping the earliest stamp.

Both passes also search for undiscovered MapResources, on the same fields of view. Unlike spotting, that belongs to one Player and is not shared with allies. See [Discovery](map-resources.md#discovery).

When spotting first goes live in a game already under way, every enemy Force starts hidden until the next round's roll.

### The chance of being spotted

`chance per round = 1 − e^(−k × exposure × detection × √(watching ÷ 100))`

`k` is calibrated so that 100 troops moving on grassland, watched by 100 ordinary troops (Detection 1) one tile away, are spotted 30% of the time.

**Exposure** is how conspicuous the Force is:

| Factor | Value |
| --- | --- |
| Troops | All the Force's troops, healthy and injured, linearly: a larger Force is harder to hide, and the wounded are still there to be seen. |
| Design | `1 + TotalVisibility`, never below 0.1. Early components carry no Visibility; later ones (engines, polished armour) raise it, camouflage lowers it. |
| Terrain | Open ground 1.0 · Woodland 0.6 · Forest 0.4 · Jungle and Mangrove 0.3. Hilly geography multiplies a further 0.7, Mountainous 0.5 (which only a flier can be on). |
| Took no actions | 0.5 for a Force that took no actions in its last Turn: it spent no campaign movement points. Building a Settlement or taking resources spends points without leaving the tile, so it is an action. |
| [Movement Mode](../units/unit-movement.md#movement-mode) | Forced March 2 · Normal 1 · Stealth 0.4. The most visible mode the Force counts as being in. Unafraid is not a factor: the Force is spotted for certain, as settlers are. |

**Watching** is how many eyes the Player has on the Force. It is pooled across every Observer of that Player and their allies with the Force in Sight, so three Forces of 100 troops watch exactly as well as one of 300:

`watching = Σ healthy troops × distance factor`

Only healthy troops watch; the wounded are not on lookout.

**Detection** is how sharp those eyes are: the highest Detection among the Observers keeping watch (any with healthy troops). It multiplies the chance directly rather than going under the square root, so a scout with Detection 10 watches like 100 ordinary troops, and one scout attached to an army raises the whole army's watch. An ordinary body has Detection 1; Basic Recon training brings a scout to 10. An Observer whose Force has Forced Marched this Turn watches with half its Detection. That applies to spotting only: searching for MapResources and the detail of a sighting report use its full Detection.

| Distance | Same tile | 1 | 2 | 3 | 4 |
| --- | --- | --- | --- | --- | --- |
| Factor | 2.0 | 1.0 | 0.5 | 0.33 | 0.25 |

Beyond the same tile the factor is `1 ÷ distance`. Watching enters under a square root, so piling on Observers helps less and less.

**Structures detect too.** A Structure watches as 50 healthy troops with its own Detection; until Structures carry their own Detection value it is the `STRUCTURE_DETECTION` stand-in of 2.0, so a Structure watches like 200 ordinary troops.

**Settlers are always spotted.** Camping Materials carry a `conspicuous` tag, and a conspicuous Force is spotted as soon as it is in the Sight of an Observer keeping watch. One with no healthy troops, or with Detection 0, spots nobody. It is a rule rather than a large Visibility value, so no camouflage can cancel it. An Unafraid Force is spotted by the same rule, and the tag beats every mode.

Calibrated examples, watched by 100 ordinary troops one tile away unless stated:

| Spotted Force | Per round | Within 3 rounds |
| --- | --- | --- |
| 10 troops, open | 4% | 10% |
| 100 troops, open | 30% | 66% |
| 300 troops, open | 66% | 96% |
| 1,000 troops, open | 97% | ~100% |
| 100 troops, Forced March | 51% | 88% |
| 100 troops, Stealth | 13% | 35% |
| 100 troops, Unafraid | 100% | 100% |
| 100 troops, watched by 100 troops that Forced Marched | 16% | 41% |
| 100 troops, taking no actions | 16% | 41% |
| 100 troops, forest, taking no actions | 7% | 19% |
| 100 troops, watched by 300 troops | 46% | 84% |
| 100 troops, watched from the same tile | 40% | 78% |
| 100 troops, watched from 3 tiles | 19% | 47% |
| 1,000 troops, forest, taking no actions | 51% | 88% |
| 100 troops, watched by one scout | 30% | 66% |
| 100 troops, watched by 99 troops and a scout | 97% | ~100% |
| 1 scout, watched by 1 scout | 0.4% | 1% |

### Spotting and battle

Only a Player who has spotted an enemy can start a battle with it:

- Stepping onto a tile with an enemy Force the Player has **spotted** is an attack, and a battle begins.
- Stepping onto a tile with an enemy Force the Player has **not** spotted is an ordinary move, and both Forces share the tile.
- A Player who has spotted an enemy on a shared tile — on arrival or in a later round — may choose **Initiate battle** from the [Force context action toolbar](../units/force-context-action-toolbar.md) on their own Turn, or leave the enemy be.

A battle is always a choice. Forces that have spotted each other share the tile until either Player attacks, whether or not the two peoples have met. A battle is not an introduction either: two peoples can fight and stay unknown to each other.

However a battle begins, every enemy Force on the tile defends, whether spotted or not. Every battle records, for each side, whether it had spotted any Force of the enemy when the battle began (`BattleParticipant.HadSightAtCommencement`).

Forces that attack where they already stand are given their deployment area by their last step onto the tile, or as if stepping North when they were created there.

#### Discovering an enemy on a shared tile

A dialog asks the Player what to do when a tile holds one of their Forces and an enemy Force they have spotted but not yet answered for. It appears when their Turn opens and after each of their steps, once per tile, and never on a tile with a battle under way.

| | The enemy has not spotted the Player | The enemy has spotted the Player |
| --- | --- | --- |
| **Not met** | Make Contact · Attack · Remain Hidden | Make Contact · Attack |
| **Already met** | Attack · Remain Hidden | Attack · Leave Be |

- **Attack** sends every Force the Player has on the tile that is not building.
- Every other choice is remembered on the spotting itself (`PlayerSpottedForce.AnsweredAtRound`), for every enemy Force the Player has spotted on the tile. If a Force leaves Sight and is spotted again, the Player is asked again; if it steps off the tile and back while still in Sight, they are not.
- Closing the dialog answers nothing, so it returns after their next step or when their next Turn opens.

Making contact is described in [foreign-relations.md](../foreign-relations.md#first-contact).

### Hidden Forces and food

A Force in **ambush** or **recon** stance takes nothing from the tile at all. It adds nothing to the
shared `Taken`, so nothing about the tile's sustenance values gives it away, and it must be supplied
another way instead — see [unit-support-and-supply.md](../units/unit-support-and-supply.md).

> TODO (CM-45): A Force merely **hiding** still feeds, and feeding adds to the tile's shared `Taken`.
> That lowers what every watching Player sees on the tile — the toolbar's sustenance values, the
> support level and the turns in the [support indicator](support-indicator.md) — which signals the
> Force is there. Going hungry must not give it away either. Waits on hiding and detection being
> modelled.

## Ambush and recon

Both stances start the same way. A Force moves onto a tile without the Player holding it seeing the
move, and then sets **ambush** or **recon**. Setting the stance takes a turn.

Whether the Force then stays unseen is the ordinary [spotting roll](#the-chance-of-being-spotted), made every round, so concealment is never permanent and a long stay is a risk that compounds.

Because the roll is per round and per Player:

- Two Forces hidden on the **same tile** can spot one another. The spotter may then start a battle, as in [Spotting and battle](#spotting-and-battle), and the Force that was *seen* is the defender.
- **Allies share vision**, so spotting by one ally reveals the Force to all of them. Non-allied Players each roll for themselves and each fight for themselves.
- Being spotted does not force a battle. Two opposing Forces that have spotted each other share the tile until either Player attacks.

A hidden Force asserts nothing about the ground it stands on: it never claims a tile, never asserts
ownership, and never starts or advances the occupation timer. See
[tile-ownership.md](tile-ownership.md#the-attrition-timer).

What happens when the ambush or recon is sprung is in
[battle-map/combat.md](../battle-map/combat.md#ambush-and-recon-battles).
