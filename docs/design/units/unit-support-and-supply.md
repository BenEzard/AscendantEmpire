# Unit Support and Supply

Units have ongoing **support** needs. There are four types: **fuel**, **ammunition**, **food**, and
**medical supplies**. Within an empire's own territory (or an ally's, under a Support Agreement)
supply is implicit; beyond it, a **supply chain** is required.

## Supply sets

A need is stated against a **supply set**, not against one Asset. A set names the Assets that satisfy it, so a requirement reads "human food" and is met by whatever the tile actually offers.

- A set carries a **supply type** — `Food`, `Fuel` or `Repair` — which decides what a quantity of it is measured against: per individual, per movement point, or per point of damage.
- Each Asset in a set carries an **amount per unit**: how much of that Asset one unit of the need costs. Although technically an Asset can be consumed at a variable rate per Asset, in practice food is kept simple at 1 unit = 1 ration — one unit of any food feeds one individual for one turn. The kind of food a body needs is expressed by which set it requires, not by what each food is worth. Fuel and repair sets do price their members apart.
- A `Repair` set is **drawn from** rather than summed: when damage is taken, one member is picked at random, weighted by each member's **random weighting**. A force of tanks taking a hit therefore needs steel plate, or circuitry, or tank tracks — whichever the draw lands on.
- A **unit component** states its needs as quantities of sets, and only a **body** may carry any. A
  mounted body needs human food for its rider and a fodder set as its fuel, which is why fodder is a
  `Fuel` set rather than a second food.
- A component carries **at most one requirement per supply type**. The rule is stated per type rather
  than as a list of the types that exist, so one added later is covered; it is also why naming the same
  set twice is refused, that being two requirements of one type. A body owes one ration, not a choice
  between two.
- A body's requirements are **compiled onto its templates**, as a set and a quantity per supply type on
  `CompiledUnitTemplate`. The end-of-turn feed asks this of every Force on the map, and a snapshot is
  read without the per-player unlock filter, so the support forecast can weigh an enemy design's
  appetite the same way it weighs its own. A type the body needs nothing of compiles as null.
- Ammunition is not a supply set. Its options are meant to carry damage profiles of their own, so they
  live on the weapon rather than in a set drawn from blindly — see **Ammunition** below.
- The starting sets are seeded: `human-food` (the foodstuffs a force may be fed on, named one by one rather than swept up by meta-category), `mount-fodder` and `human-medical`. Each member states what it costs, so the same Asset may be priced differently in two sets. They are edited in the Entity Setup Tool's Supply Sets dialog.

General notes:

- Some specialists (e.g. a fuel tanker) can supply units for a single turn when out of supply.
- Some terrain improvements (e.g. a concealed fuel/ammunition dump) can supply.
- When a unit lacks its requirements, this must be shown clearly on the UI.
- An intelligent, simple way is needed to decide which Units in a Command miss out on fuel and
  ammunition. (Perhaps the player selects which units are resupplied in the event of a battle.)

## Supply chains

A **supply chain** is the logistics link back to allied supplies for a unit operating outside
friendly territory.

- A supply chain is **implicit** (not needed) inside the empire's own territory, or an ally's where a Support Agreement exists. (Assets are still deducted as support — there is just no chaining required.) What counts as an empire's own territory is in [campaign-map/tile-ownership.md](../campaign-map/tile-ownership.md).
- **Built for the empire's own managed land** (owned, not occupied): on its own Settlement territory a Force's need is drawn at the end of its turn from that Settlement's bank and then its network, then its own load, and never the tile. On land held by a structure or enclosure no bank is in reach: it eats from the tile, which is full every round, then its load. Only then does it go short. Reaching banks beyond Settlement territory is for supply caravans and depots, not yet built. See [campaign-map/tile-yield.md](../campaign-map/tile-yield.md#feeding-a-force). An ally's territory under a Support Agreement is not built.
- A Force in **ambush** or **recon** stance takes nothing from the tile it sits on, so that its
  feeding cannot give it away ([campaign-map/vision.md](../campaign-map/vision.md#hidden-forces-and-food)).
  It must be supplied some other way, which means a concealed stance is only sustainable inside
  friendly territory until supply trains exist.
- An **intact** supply chain exists where units carrying the SUPPLY component are daisy-chained back
  to friendly territory. The chain is **broken** when it is not contiguous; any units beyond the
  break (including supply units) are unsupplied.
- The supply radius of chained units must **overlap or touch** (be adjacent) for the chain to be
  active.
- **Rivers cut supply.** A chain cannot cross a Medium or Large river edge unless a bridge or ferry
  carries it over. Neither bridges nor ferries exist yet. Rivers do not block vision. See
  [unit-movement.md](unit-movement.md#rivers--built) for how rivers are modelled.

## Fuel

- A body states its fuel need as a quantity of a `Fuel` supply set, per movement point. Any one of the
  set's Assets will do, each at its own amount — diesel and petrol are interchangeable at different rates.
- Fuel sets: fodder (mounted units), steam (wood), coal, oil, diesel, marine diesel, petrol,
  airplane fuel, nuclear.
- How fuel limits movement is in unit-movement.md, for [the campaign map](unit-movement.md#fuel) and
  [battle](unit-movement.md#fuel-1).

## Ammunition

- A weapon component declares the kinds of ammunition it accepts — **between 0 and 3** of them — by
  naming an Asset for each. An empty list is a weapon that needs none, which is every melee weapon.
- An attack or a defence spends **one unit** of whichever kind is loaded, so an option carries no rate
  of its own. How dear a round is belongs to the Asset, and a weapon that empties a magazine where a
  bow looses one arrow is expressed by what its Asset counts — a box of bullets rather than a single
  round.
- Declaring several is not carrying several: a weapon accepts up to three kinds and **fires one of
  them**, so what it needs to attack and defend is 0 or 1 ammunition type.
- The options are authored on the weapon itself, in the Entity Setup Tool's component dialog: on the Properties page for a Weapon component, and on Attack (Body) for a body's inherent attack. The picker offers the Assets under `Weapons.Ammunition` and nothing else. The seed and the catalogue import can name any Asset, and the dialog shows and keeps one from elsewhere but cannot add it back once removed.
- Throwing Stones fires Generic Rock, a construction material from outside `Weapons.Ammunition`, so a thrower uses the same stone a Settlement gathers.
- Ammunition is not a supply set, because an option is meant to carry a **damage profile** of its own —
  an anti-personnel and an anti-tank shell change what the weapon does, rather than being drawn from
  interchangeably. That profile is not built yet, so for now the options differ only in what they cost.
- Seeded ammunition Assets: sling shot, arrows, bullets (generic) and artillery rounds, under
  `Weapons.Ammunition`. They are ungraded, unlike the weapons themselves. Further types — high-energy
  rounds, piercing rounds, rockets — are authored in the Asset Manager as they are needed.
- A unit **out of ammunition** attacks and defends at **30%** of its normal values.
- A unit may carry multiple weapons and uses the most effective weapon for which it has ammunition.
- Nothing consumes ammunition yet: a Force carries no ammunition stock, so the 30% penalty and the
  best-supplied-weapon choice are design rather than behaviour.

## Food

- A unit base component requires a **food supply set** to remain healthy, at a quantity per individual.
  `human-food` is the set men eat; a mount's fodder is a `Fuel` set, not a food one.
- Healthy and injured individuals each eat a **full ration**: a wound is no cheaper to feed.
- A unit that goes short of food takes **casualties in proportion to its shortfall**. At total starvation it loses **34%** of its individuals in one turn; going half short costs half of that. The total is rounded **down**, and because the need is itself the individuals times one ration, the unit's size cancels out of that sum — what is left is 34% of the **absolute** shortfall, so a deficit of under about three rations rounds away to nobody whether it is a scouting band or an army going without.
- A shortfall of at least **1% of what the unit needed** costs it **at least one** casualty, even where the proportional total rounds down to nobody. Without that floor nothing could starve to death: a unit shrinks only until its need comes within those three rations of what the tile yields and then holds there, and on a tile yielding nothing at all a couple of individuals would live indefinitely. The threshold is a share of the need rather than a count of rations, so that it scales with appetite and so that the fractions left behind when a tile's shortfall is split between its units cost nobody. It buys one casualty and not one death, so a unit with healthy men left to wound still wastes away into the injured before it begins losing anybody.
- A single roll splits that total between **dead** and **wounded**: between 10% and 30% of the
  casualties die and the rest are wounded, rounded in the wounded's favour. How many suffer is
  fixed by the shortfall; only who dies is left to chance.
- Deaths are taken from the **already wounded** first and reach the healthy only once the wounded
  are gone. Wounds are taken from the healthy — and a wound with no healthy man left to take it
  **kills instead**. A unit left hungry therefore accumulates wounded and then begins losing men.
- Each Force takes its own casualties; a shortfall shared by several units on one tile is split
  between them in proportion to their individuals before any of this is applied.
- With the **Mobile Scavenging** technology, a unit takes a percentage of a tile's food as it moves
  *through* it (i.e. it neither starts nor ends its turn there).
- A unit consumes food from the tile in which it **ends** its turn. If that tile doesn't produce
  enough on its own, the excess must come via a supply chain. Tile food replenishes at a set rate;
  if a unit consumes more than remains, it must move or starve.
- What a tile offers is its biome's own Forage, Hunt and Fish — each of which is an Asset — together with any MapResource patch standing on it. Whichever of them the required set holds is food, each at the set's own price. See [campaign-map/tile-yield.md](../campaign-map/tile-yield.md).

**Food algorithm (per turn):**

1. If the unit moves through a tile with remaining movement points, take *x%* of the tile's food.
2. On the tile where the unit can move no further, calculate the food required for the units there.
3. Deduct the food available on the tile. Is more food still required?
   - **No** → end.
   - **Yes** → is this territory owned, with a Support Agreement in place with the host empire?
     - **Yes** → deduct food from the asset banks of the appropriate empires.

See [campaign-map/tile-yield.md](../campaign-map/tile-yield.md) for the full tile depletion and regeneration mechanics.

## Medical supplies

- Medical supplies are a `Repair` supply set, so the materials a wounded unit needs are drawn from the
  set rather than fixed — see **Supply sets** above.
- When a unit contains wounded, medical supplies aid quicker restoration of health.
- Without medical supplies, casualty rates from battles are higher and restoration is much slower.
- Nothing supplies medicine yet, so every Force heals at the rates below whatever it carries.

### Healing without medical supplies

At the end of every Campaign Round (`HealTroops`) a share of each Force's **injured** recover, by where it stands. Only the best rate that fits applies, and the number is rounded **up**, so anywhere that heals at all heals at least one. The rates are in `NaturalHealing`, starting values to tune.

| Where the Force stands | Share of the injured healed |
| --- | --- |
| On the tile of its owner's own finished settlement, camps included | 5% |
| On any other tile its owner owns | 2.5% |
| On unowned land | 1% |
| On another player's tile | none |

- The tile's **owner** decides, not whoever occupies it, and an ally's tile counts as any other player's.
- A Force that went short of food this round, by any amount, does not heal. A Force eats at the end of its owner's turn, so the shortfall is kept on it as `StarvedOnRound` until the round ends. A Force fed a short ration in full has gone short of nothing, and heals.
- A Force in a battle does not heal.
- A settlement's sick recover too — see [Healing](../settlements.md#healing).
