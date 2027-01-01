# Unit Mechanics

Covers how units face, see, and attack. For how units move, see [unit-movement.md](unit-movement.md); for how
Units are grouped into Commands, see [military-organisation.md](military-organisation.md); for how a unit is
designed from components, see [unit-design-system.md](../unit-design/unit-design-system.md).

## Positioning (facing)

A unit facing one direction that is attacked from another side suffers a **defensive penalty**.

- Changing a unit's facing does **not** use movement points, but must be done before the end of the
  round.
- A unit **retains its facing** regardless of how it moves (e.g. a unit facing left that moves down
  a tile is still facing left).
- The UI must make it easy to move *all selected units* as a group.
- Some units (cavalry, artillery) have attacks that can **push** defenders off their
  position/facing, making them vulnerable or breaking through enemy lines.

### Tactics

When a unit is attacked, the **9 tiles around it** are analysed. Enemy units on sides *other than*
the attacker's confer additional defensive penalties:

- Each additional enemy unit reduces defensive value (the source notes roughly −5% per enemy above).
- When a unit is attacked **and has enemies opposite the attacker**, the defender receives a **20%
  defensive penalty**.

## Vision: fog of war

The battle map has the campaign map's three states, unexplored, explored and Watched ([fog-of-war.md](../../fog-of-war.md#the-two-states)), but its own sight rules. How they are worked out is in [Vision](../../campaign-and-battle-maps.md#vision).

- **Range:** a Unit sees its Sight × 5 in battle tiles, plus a bonus for standing on high ground. Range is the same over water as over land, so open sea has fog too.
- **Line of sight:** higher ground and trees block the view, and a depression hides what is in it. Water counts as level with the ground, so a flat shore doesn't hide what is on it. A tree is seen but hides what is behind it, unless the viewer is high enough to see over. A Unit among trees can see out.
- **High ground:** a Unit sees less of what is above it. It cannot see enemies on top of a cliff from below, and other higher ground has to be closer the higher it is. The range bonus for standing on high ground doesn't help it look further up. The ground itself is still explored. Looking down has no such limit, so a Unit on a cliff can watch troops below without being seen.
- **Hiding:** a Unit can hide just behind a hill, or in a valley until an enemy reaches the edge or looks from high enough.
- **No detection:** an enemy on a Watched tile is always shown. The [spotting roll](../campaign-map/vision.md#spotting) belongs to the campaign map only.
- **Explored ground** is shared by all of a Player's Forces and kept for good. The owner of the campaign tile starts with the whole battle map explored, which shows the ground but not the enemies on it.
- **Watched ground** is shared only within a Command. A Unit in no Command sees only for itself, so what is drawn depends on which Force is selected, and with nothing selected no enemies are shown. (E.g. an Egyptian cavalry Unit on a hilltop sees two enemies in the valley. When the Player switches to an *unaffiliated* Egyptian infantry Unit, those enemies are no longer shown. The Player may remember where they were, but it's harder.)
- Specialists attached to a Force can affect vision and other stats (not built yet).

What later features add to this is in [Vision: later plans](../battle-map/battle-maps.md#vision-later-plans).

## Strength

A unit's **Strength** is how much effort it can put into building or combat. (Movement is excluded —
it has its own calculation.)

```
Strength = number of healthy combatants + (number of wounded combatants × 50%)
```

## Ranged attack

With the exception of aerial attacks, artillery, and ICBMs (which can occur on the campaign map),
all ranged weaponry is used on the **battle map only**.

Range is expressed in **battle-map tiles** (a range of 10 = 10 battle tiles). A `c` suffix means
**campaign tiles** (`1c` is the neighbouring tile, `2c` the neighbour's neighbour). A weapon with
range `1c` can fire anywhere within a battle map.

### On the battle map

- Weapons like a bow, sniper rifle, or mortar can attack an enemy unit (even when not assaulting the
  tile) on the attacker's turn.
- Range is multiplied (roughly ×5) versus the campaign map. Higher altitude slightly increases
  range.

### Open questions

- Should a weapon have a **minimum** range (e.g. artillery)? Part of the component system, or a
  modifier on a few weapons only?
- Should a ranged unit get a "free shot" when an attacker enters its tile (defending), and/or when
  attacking? (Leaning yes, except for ambush.)
- Can a ranged unit fire multiple times at an incoming unit (on its own or the enemy's turn)?
- When can a unit retreat / how committed is an attack? (Likely depends on the power differential —
  a much stronger unit should simply obliterate the weaker one.)
