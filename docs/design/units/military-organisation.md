# Military Organisation

## Overview — the model at a glance

Military organisation is built from a few concepts that are **separate but associated**.
The two that are easy to conflate — *rank* and *organisation* — are deliberately kept
apart and joined by a single positional rule:

> **A note on the word "formation".** Everywhere else in the design set it has been retired, because it
> meant three different things across documents (see [Terminology.md](../../Terminology.md)). It survives
> here, lower-case and with one narrow meaning: **a grouping of soldiers at one tier inside a Unit** — a
> company, a platoon, a battalion. That is deliberately neither a `Unit`, a `Command` nor a `Force`; it is
> the internal structure of a single Unit, and it needs a noun because "tier" names the level rather than
> the thing sitting at it.

* **OrganisationStructure** — the *shape* of a Unit: an ordered list of 1–5 tiers,
  each with an authored size. Reusable; owned by nothing in particular.
* **MilitaryOrganisation tag** — a *pointer* to one OrganisationStructure. A tag is just a
  named handle; the structure it points at is the real definition.
* **Leadership model** — authored *on the tag*: **Commissioned** (Units led by officers, which this document mostly describes) or **Unled** (no officers — scouts, snipers, drones, settlers). Unled Units sit entirely outside the officer economy.
* **Rank (OfficerClass)** — the *seniority* of an individual officer. Supplies a **hard
  ceiling** on formation size and a cap on attached specialists. It never defines a
  formation's size — it only limits it.
* **Officer** — a person with a permanent movement domain and a rank, grown from combat. Officers lead a Command from above its Units. There are none inside a Unit or its formations.
* **Population cap** — how many officers of each rank a player may hold at once.
* **Command** — what stands on a tile and moves as one `Force`. Every Unit is in exactly one, so a Unit by itself is a Command of one. A Command may have no commander.

For **Commissioned** structures, the join between shape and seniority is **positional**: *tier N can be no larger than a Rank-N officer may lead*. It limits sizes only, and puts no officer in the tier. **Unled** structures never enter that join — see [Leadership model](#leadership-model).

---

## Core concepts

### OrganisationStructure

An ordered list of **1 to 5 tiers**, from smallest (tier 1) to largest (tier N). It is the
reusable definition of a formation's internal shape. Many templates and components can
share one structure by pointing at it through a tag.

Each **tier** carries:

* a **name** — customisable, with domain-flavoured defaults (Land: *Company → Platoon →
  Battalion → …*; Sea: *Ship → Squadron → Flotilla → …*).
* an **operative size** — the authored strength of a single formation at that tier
  (e.g. Infantry tier 1 = 10 men).
* an implied **rank requirement** — its tier index. Tier 1 → Rank 1, tier 5 → Rank 5.

**Tier sizes must be integer multiples of the tier below** — a tier always contains a whole number of the formations beneath it (Infantry 50 = 5 × 10, 100 = 2 × 50, …). Non-integer ratios are **not permitted**, so formations always divide cleanly.

The shape a player starts with comes from `MilitaryOrganisationDefaults`: the infantry shape (10 / 50 / 100 / 500 / 2000) for most tags, and a per-tag shape where one is authored against the tag's code. `ranged` has one — Squad 5, Platoon 10, Company 30 — and it is also shallower, at three tiers rather than five. A structure the player saves replaces the default entirely.

### MilitaryOrganisation tag

A **pointer** to one OrganisationStructure — *not* an embedded copy. Editing the structure
updates every tag that points at it.

A tag reaches a Unit Template through three sources, in increasing specificity (later wins):

1. **Body default** — the Body component seeds a default tag (a human body → `Infantry`).
2. **Component override** — equipping a component can swap the tag
   (e.g. adding `camping-goods` applies the `Settler` tag).
3. **Manual override** — the player authors or selects a different tag *on the template*
   in the Unit Designer.

Players may keep many structures and tags, and different templates may use different ones.

Beyond being a pointer, the tag carries a small amount of **authored** (catalogue-level, non-player-editable) data: its movement domain, its **leadership model**, and — for unled tags — the unled size values and whether its troops **count towards a Command's troop limit** (see below). The tag is the right home for authored guardrails precisely *because* the player cannot edit it: per-player data (the structure's tiers) is where player freedom lives, and the tag is where the limits on that freedom live.

### Leadership model

Not every Unit is a military hierarchy. A settler caravan, a lone scout, a drone — these
have no officers, and pretending otherwise (free officers, hidden officers) creates entities
that then need special-casing everywhere. Instead, each MilitaryOrganisation tag declares a
**leadership model**:

| | **Commissioned** | **Unled** |
| --- | --- | --- |
| Officers | in the Command above the Unit, never inside it | none |
| Legal sizes | any whole number of the smallest formation, up to the [Command's troop limit](#a-commands-troop-limit) | any `n × Base`, up to `Max` |
| Why | a Unit can hold several formations, but its commander has to be able to lead it | nothing constrains the grouping |
| Size bound | the Command's troop limit for the Unit, and the rank ceiling for each tier | tag-authored `Max` |
| Splitting | detach whole formations | peel off quanta (see [Splitting and merging](#splitting-and-merging)) |
| Officer economy | full participant | outside it entirely: no roster slots, no population-cap consumption, no Command Experience, no ascension |

An unled tag is **not** officer suppression — it is a declaration that the Unit is not a
commissioned hierarchy, so no officer entity is ever created and there is nothing to hide.

Two alternatives were considered and rejected:

* **Free officers.** Free ≠ absent: a free officer still exists, still accrues Command
  Experience and still ascends — so a cheap, risk-free unled blob becomes an *officer farm*
  feeding the ladder. It also hides entities rather than removing them.
* **A suppression ability tag on the template.** Organisation tags already point at
  structures; a second independent "no officers" axis can contradict the structure it is
  attached to — two sources of truth for one question.

The leadership model is **authored on the tag**, never on the player's structure — if it
lived on player-editable data, a player could toggle Infantry to Unled and walk out of the
entire officer economy.

`Command` is structurally unaffected: a Command's commander is external to its Units, so an unled scout is in a Command like any other Unit, and the *(max tiers)+1* top rank is unchanged.

**Counting towards the troop limit.** Every tag counts unless it says otherwise (`CountsTowardsCommandLimit`), and only an Unled tag may say otherwise, so no soldier organisation can be exempted. `settler` is exempt; `scout` counts. The limit itself is under [A Command's troop limit](#a-commands-troop-limit).

A design whose tag is exempt **cannot have any attack**, whether from a fitted weapon or built into the body. It fails to compile, and the message names the organisation and each component that brings the attack. The rule runs one way only: a design without attack still counts unless its tag is exempt, so unarmed scouts count. An armed unled design whose tag counts, such as a sniper, is allowed. Changing the setting on a tag does not recheck existing designs until they are recompiled.

### Rank (OfficerClass)

Rank is an attribute of an **individual officer** — their seniority — not of a formation.

* Ranks are **unlocked per player** (Rank 1 is always available).
* A rank's **title is `rank × movement domain`** — the same underlying Rank 6 reads
  "General" for Land and "Admiral" for Sea. Titles are player-editable, for free, at any time.
* Rank supplies two **limits**, held in the OfficerClass table:
  * **Max soldiers (hard ceiling)** — the most troops an officer of this rank may lead, and so the most the tier of the same number may be sized to. This is a *ceiling*, not a definition (see [Size model](#size-model--operative-vs-ceiling)). The highest rank the player has unlocked and in use also sets [a Command's troop limit](#a-commands-troop-limit).
  * **Max attached specialists** — how many specialists an officer of this rank may have attached.

**Ladder height = (max tiers) + 1.** With a maximum of 5 tiers, the rank ladder must be 6 tall: five ranks to limit the tiers of a maximally-deep Unit, plus one more for the commander of a `Command` of several such Units. This is exactly why the table has 6 rows.

#### OfficerClass table

| Rank | Land title | Sea title | Air title | Max soldiers (hard ceiling) | Max attached specialists |
| --- | --- | --- | --- | --- | --- |
| 1 | Lieutenant | Ensign | Pilot Officer | 44 | 1 |
| 2 | Captain | Lieutenant | Flight Lieutenant | 220 | 3 |
| 3 | Major | Commander | Squadron Leader | 1,000 | 5 |
| 4 | Colonel | Captain | Wing Commander | 3,200 | 10 |
| 5 | Major General | Commodore | Air Commodore | 10,000 | 12 |
| 6 | General | Admiral | Air Marshal | — (governed by max Units in a Command) | 15 |

The ceilings are set so that the default fan-outs still fit when tier 1 is raised to its maximum of 44 (44 / 220 / 440 / 2,200 / 8,800).

Titles are **example defaults** — the player may rename any of them, for free, at any time.
Rank 6 has no soldier ceiling of its own; a `Command` at Rank 6 is bounded by its max number
of Units instead.

### Size model — operative vs ceiling

The numbers in play, deliberately stored in different places:

| Number | Applies to | Lives on | Player-editable? | Role |
| --- | --- | --- | --- | --- |
| **Operative size** | Commissioned | the structure's **tier** | yes | what this formation actually holds |
| **Hard ceiling** | Commissioned | the **rank** | no (fixed) | the most a tier at that rank may be set to |
| **Base (quantum)** | Unled | the **tag** | no (authored) | the indivisible group size; all sizes are multiples of it |
| **Default** | Unled | the **tag** | no (authored) | the size a unit takes when created without an explicit choice |
| **Max** | Unled | the **tag** | no (authored) | the largest a single unled unit may be |

For **Commissioned** structures the **constraint is enforced against the tier** but the
**ceiling value lives on the rank**:

```
Commissioned:  structure.tier[N].operativeSize  ≤  rank[N].maxSoldiers
               unit.size = n × structure.tier[1].operativeSize,  n ≥ 1,  unit.size ≤ the Command's troop limit
Unled:         unit.size = n × tag.Base,  n ≥ 1,  tag.Base ≤ unit.size ≤ tag.Max
```

A Commissioned Unit does not have to match a tier. With a smallest formation of 10 and a limit of 44 it can be 10, 20, 30 or 40, and with a smallest formation of 15 it can be 15 or 30. When the smallest formation is larger than the limit, the Unit has no legal size. Recruiting at a settlement takes any of these sizes.

The player may adjust a Commissioned tier's operative size **within the range** up to its
rank ceiling. The ceiling must live on the rank (which the player cannot edit per-structure)
— if it lived on the tier, a player could simply raise it, and the guardrail would mean
nothing. The same argument places the unled values on the **tag**: the rank ceiling models
how many men one officer can effectively lead, so with no officer it measures nothing, and
the tag's authored `Max` replaces it as the guardrail. The player's freedom moves to
**creation time** instead: an unled unit may be created at any multiple of `Base` up to
`Max` (e.g. a settler party of 50, 100 or 200), with `Default` used when no size is chosen
(e.g. game-start spawns).

Unled tags therefore need **no per-player structure at all** — there are no tiers to author.
The Military Organisation page shows unled tags read-only.

* **Floor (Commissioned):** a tier must contain a whole number **≥ 2** of the formations
  beneath it — a fan-out of 1 would just be a pointless duplicate of the tier below. So the
  smallest legal size for tier N is **2 × (tier N-1)**, and any operative size is a multiple
  `m × size[N-1]` with `m ≥ 2` that still fits under the rank ceiling. Unled tags have no
  tiers, so the rule does not apply to them; their floor is a single quantum (`Base`).
* The old `UnitComponentBody.MinimumUnitSize` / `MaximumUnitSize` fields are **removed** —
  size bounds now come from the structure tier and rank ceiling (Commissioned) or the tag's
  authored `Base`/`Max` (Unled), never from the body component.

### A Command's troop limit

A Command can hold as many troops as the **highest rank the player has unlocked and in use** may lead, which is 44 at Rank 1. Rank 6 has no ceiling, so it gives no limit.

* **It covers the whole Command**, whatever Units are in it, and applies even when the Command has no commander.
* **What counts:** every Unit at full strength, except those whose organisation [does not count](#leadership-model).
* **Which ranks:** those of the domain the Command's designs move in, not the domain on their organisation tags. A ship crewed by infantry uses the sea ranks. A fleet of ships and submarines uses the lower of its two limits.

The limit is the most the player could have a commander for. The [commander's rank](#officer) is a different question, asked of the same troops: the lowest rank that covers them and is above every junior officer's.

The rules are in `CommandTroopLimits`. [Recruiting](../settlements.md#recruiting) at a settlement enforces them, and the dialog works out the same limit to offer only the sizes that fit. Recruiting also refuses a second Unit Type that needs officers when the player has only the lowest rank in use, because [one officer of that rank cannot lead both](#officer). A Command already over the limit, because the player stopped using a rank, is left alone. The developer's spawn tool checks neither.

### Officer

An Officer is a person and a type of **embedded** `Specialist`. Each one is saved with its Command as a `CommandOfficer`, along with the troops they lead directly, because officers are to gain experience individually.

* Officers lead a `Command` in a **chain above its Units**, from the commander down through junior officers. Several Units can share an officer, an officer can lead parts of several Units, and no Unit or formation has one of its own.
* The chain is worked out once, by `OfficerChain`, when the Command is created, from its troops at full strength. A Command of only Unled Units has no officers.
* An officer of the **lowest rank** leads one [Unit Type](../../Terminology.md), across as many Units of it as fit. Each is filled with whole smallest formations up to their limit before the next is appointed, so an officer may lead part of a Unit. It makes no difference how the troops are divided into Units or in what order the Units were added.
* Each **higher rank** is filled the same way with the officers below it, until one officer is left: the **commander**. An officer left over alone reports straight to the next one up, with no rank between.
* The commander is therefore always at least one rank above every junior, and covers all the troops that [count towards the limit](#leadership-model). When no rank in use may lead so many, it is the most senior one.
* With the default limits and smallest formations of 10, 40 Infantry have a Lieutenant. 80 have a Captain over two Lieutenants, and so do 10 Infantry with 10 Archers. 500 Infantry have a Major over three Captains and thirteen Lieutenants.
* **Unled Units** are directly under the commander. Those that count, such as scouts, use up the commander's limit, and settlers don't.
* The chain uses the ranks of the domain the designs move in. In a fleet of ships and submarines, the officers are the ships'.
* An officer keeps their rank and its limit if the player stops using that rank.
* Losses never lower a rank. An officer **dies when every Unit they lead is gone**, directly or through juniors. An officer who shares a Unit with others outlives the losses inside it, until the whole Unit is gone. The commander dies with the Command's last commissioned Unit, and any Unled Units left carry on without one.
* A Command made without officers, before they were saved, shows none, and its commissioned Units cannot be split up.
* Every officer has a **permanent movement domain** (Land / Sea / Air) — set at creation and not transferable. A player's officer roster therefore partitions naturally by domain, and officers lead Units of the matching domain.
* An officer holds a **rank**, which is grown from combat (see
  [The officer economy](#the-officer-economy)).
* The senior-most officer in a `Command` determines how many `Units` it may contain and how
  many `Specialists` may be attached to it. (A Unit itself has no command experience.)

---

## The officer economy

> **Not built, and needs a redesign.** This section has officers start in a Unit's smallest formations and rise through its tiers, but there are no officers inside a Unit. How they are gained and promoted in the chain above the Units is undecided.

Officers are primarily **grown from combat**, not bought. Bodies are cheap; a seasoned
officer corps is the scarce, strategic asset.

### The bottom-tier officer is free

The tier-1 (`Company`) officer is provided **free** with the formation. Every deeper tier
requires a real, earned officer.

### Ascension and backfill

1. A company spawns with a **free Rank-1 officer**.
2. As it earns **Command Experience**, that officer eventually **ascends to Rank 2**.
3. On ascension the officer **vacates the company and moves up** to command the tier-2
   formation; the company **mints a fresh free Rank-1 officer** by promoting one man out of
   the ranks (that man is removed from the soldier count).

A higher tier may be **assembled from its sub-formations before a qualifying commander
exists** — it operates with a vacant (acting) top slot, and the experience it earns is
exactly what promotes one of its sub-officers up into that slot. That resolves the
chicken-and-egg: you never need an existing Rank-N officer to *start* growing one.

Net effect: growing a Rank-5 general means sustaining a real, adequately-manned 5-tier
Unit in action long enough for an officer to climb all five rungs, backfilling at the
bottom each time.

### Command Experience accrual gate

* Experience accrues **only while the officer is embedded in the next tier up**, and that
  tier is **properly manned**: the appropriate number of sibling formations are present, each
  at **≥ 30% of its authorised (operative) size**.
* This applies to **every** rung, including the first (Rank 1 → 2) — the rule is the same at
  all tiers. A lone or under-strength company earns nothing; you can only grow an officer as
  fast as you are willing to field — and man — the larger formation around him.
* Under-strength, empty, or lone formations stop earning.

### Combat Experience conversion ("the academy")

`Combat Experience` can be **converted** toward officers. An entire `Company` or `Unit` can
be sent "to the academy" via a button; a percentage then emerge at various ranks. Higher
`Combat Experience` raises the likelihood of higher ranks. This does not necessarily
*complete* their training, but can reduce it.

Training higher ranks is slower / costlier: you might generate 3,000 research points per
turn but the military academy may only spend 100 per turn; a general may take 500.

---

## Per-rank population cap (Promotion Ceiling)

To stop every officer becoming a General, the number of officers of **each rank** a player
may hold at once is capped. The cap scales with the size of the army actually fielded, plus
a few per-player perks:

```
maxOfficers(rank) = floor(totalSoldiers / divisor[rank]) + perkBonus[rank]
```

* `divisor[rank]` grows steeply with rank (Lieutenants plentiful, Generals rare).
* Rank 1 is effectively uncapped / always available.

### Cap collision → stall & bank XP

When a player is at the cap for a rank and an officer becomes experience-ready to ascend, the
officer **stalls at his current rank, banks the experience, and auto-promotes the instant a
slot at that rank frees up**. (Flagged for future review — see below.)

---

## Structural concepts, tiers and their labels

Two kinds of names are in play, and it matters which is which:

* **Structural concepts** — *Unit* and *Command* — are first-class game objects that exist no
  matter what anything is labelled.
* **Tier labels** — *Company*, *Platoon*, *Squadron*, … — are **cosmetic and fully
  customisable** names for the tiers *inside* a structure. Every label in this document is only
  an **example default**; the player may rename any tier, per structure, in the Unit Designer.

### Structural concepts (not labels)

**Unit** — a persistent body of soldiers of the same components, faction, training time,
location and authorised organisation; one instance built from a Unit Template. Its internal
shape *is* the tiers of the OrganisationStructure the template points at.

* Is a building block inside one Command, never a Force by itself.
* Has one or more bottom-tier formations, and no officer of its own.
* **Authorised Strength** — set at creation, bounded by the tier floor and rank ceiling.
* **Current Strength** — falls with casualties.
* **Initial Unit Strength** — *(Commissioned only)* the size at creation; the maximum the Unit
  can ever have. A Unit created with 1,000 men that loses 200 still has an Initial Unit
  Strength of 1,000. This models a bloodied Unit being reinforced back up to — but never
  beyond — its authorised strength. **Unled units are not bound by it**: they are bounded by
  their tag's `Max` instead, so a split-off settler group could merge back up to full size once
  [merging](#merging) is built.
* Bottom-tier formations persist through casualties, are not recalculated automatically, and
  may merge or disband during reorganisation (disbanded, merged, or critically depleted).

**Command** — a collection of one or more `Units` operating under a shared command structure on the same Campaign Tile. Every Force is a Command. This is the layer the **(max tiers)+1** top rank is for.

* Has at most one Command Commander, whose rank sets the **max total strength**, **max number of Units**, and **max attached Specialists**, and who may have a chain of [junior officers](#officer). A Command of only Unled Units has neither.
* Several Commands of one player can stand on the same tile. Each is a Force of its own.
* A Command's `Sight` is the **maximum** `Sight` of the Units within it — the best-placed pair of eyes
  sees for the whole Command, rather than their ranges being added together. See
  [Vision on the campaign map](../campaign-map/vision.md) for the full set of rules.
* `Detection` sharing within a Command is designed but **not yet implemented** — Detection currently
  plays no part in what a player can see.

### Example tier labels (customisable per structure)

The tiers inside a Unit are cosmetic-labelled. Suggested defaults by movement domain for a
full 5-tier structure — rename freely:

| Tier | Land (example) | Sea (example) | Air (example) |
| --- | --- | --- | --- |
| 1 | Company | Ship | Flight |
| 2 | Platoon | Squadron | Squadron |
| 3 | Battalion | Flotilla | Wing |
| 4 | Regiment | Task Group | Group |
| 5 | Division | Fleet | Air Command |

A structure with fewer tiers simply uses fewer labels — a 2-tier militia structure might be
*Band → Warband*, for instance. (Unled tags have no tiers and therefore no tier labels.)

---

## Splitting and merging

Splitting is a **player action, available at any time in the field** — not only at creation.

It costs every Unit of the Force its whole turn, and a Force in battle cannot be split from the campaign map.

### A Command

A Command is divided between its Units, and any of those Units can be cut in the same split. Each resulting Force is a Command, even one of a single Unit. The first keeps the original Command, with its name, and each of the others gets a new one.

### Who leads each Force

On the campaign map, every resulting Force with commissioned Units needs **one of the Command's own officers**, whose limit covers the Force's counted troops at full strength. An officer of the lowest rank can lead away only one Unit Type, along with any Unled Units. A split never creates or loses an officer, so a Command with only one cannot divide its soldiers. A Force of only Unled Units needs nobody, so settlers can always leave. A split for a Battle ignores officers, because the parts come back together.

The game decides who goes, in `OfficerDivision`:

* The Force that the fewest officers can lead is settled first, then the largest. The commander leads that one, even when it is not the one that keeps the original Command. A small Force of mixed Unit Types can therefore have the commander while a larger one has a junior officer.
* Each other Force, in the same order, gets the most junior officer left who can lead it. Between officers of the same rank, it is the one already leading the most of its troops, then the one who leaves the fewest behind.
* Officers who lead no Force go with their nearest superior who does. An officer who leads one reports to nobody.
* Officers keep those of their troops who are still with them, and the Force's leader takes over the rest directly.

### Commissioned

Splitting detaches **whole formations**. Each piece can be any whole number of the smallest formation, whose size the player sets for each organisation.

A Unit's formations are worked out from its size, which is its strength when recruited and not the troops it has left. It belongs to the smallest tier that can hold it, and is filled with full formations of the tier below, with any remainder as a last, smaller one. In a 10 / 50 / 100 structure a Unit of 90 is a Battalion of a full Platoon and a Platoon of 40, so a Unit that has given up a formation can be split again.

A Unit can be larger than the largest tier the player may field. It belongs to no tier, and is filled with full formations of that largest one, with any remainder last. A player with only Companies of 10 has a Unit of 40 as four Companies.

A Unit whose size is not a multiple of the smallest tier no longer fits the player's structure. It can only move whole.

### Unled

Splitting peels off **quanta**, subject to one invariant:

> Every resulting group is at least one quantum (`Base`). All but one of the groups are exact
> multiples of `Base`; one group carries the remainder.

Worked example — a 90-strength settler unit with `Base = 25` can split at most
`floor(90 / 25) = 3` ways. Legal outcomes are `25 + 25 + 40`, `25 + 65`, `50 + 40`, or no
split. A lone 15 never exists — the remainder always rides with a group. A unit below one
quantum cannot split at all.

This is the mechanic behind the settler decision: the starting party of 100 can found one village, or peel off 25s for camps. A village needs at least 60 people, so 100 cannot split into two, while a full party of 200 can.

### What each piece takes

The troops a Unit has left are shared between its pieces by size, and its wounded by the troops each piece receives, so no piece has more wounded than troops. Cargo is shared by healthy troops, since only they carry, and what a new piece cannot carry stays with the original. A cut that would leave a piece with no troops is refused.

### Merging

> **Not built.** No action merges Forces, so a split cannot be undone.

The design is that Unled units of the same tag on the **same tile** may merge, up to the tag's `Max`. Splitting would then be fully reversible (100 + 100 → 200), and ragged remainders could recombine into clean multiples (40 + 35 → 75). Commissioned merging would be governed by the reorganisation rules under [Structural concepts](#structural-concepts-not-labels).

---

## Worked examples

### Infantry (default for a human Body) — 5 tiers

Structure sizes: **10 / 50 / 100 / 500 / 2000**. Positional mapping to rank, all operative
sizes sit under their rank ceiling (leaving room to adjust up):

| Tier | Example label | Operative size | Rank | Rank ceiling |
| --- | --- | --- | --- | --- |
| 1 | Company | 10 | 1 | 44 |
| 2 | Platoon | 50 | 2 | 220 |
| 3 | Battalion | 100 | 3 | 1,000 |
| 4 | Regiment | 500 | 4 | 3,200 |
| 5 | Division | 2,000 | 5 | 10,000 |

### Settler (via a `camping-goods` component override) — Unled

The same human Body, but the `camping-goods` component swaps the tag to `Settler`, which is
**Unled** with authored sizes:

| Base (quantum) | Default | Max |
| --- | --- | --- |
| 25 | 100 | 200 |

**Zero officers**, at any size. Legal sizes are any multiple of 25 up to 200; a unit created without an explicit choice is 100 strong. The payoff is the settlement decision: put everyone into one village, or split off camps of 25 in the field first. Split-off settlers cannot rejoin, because [merging](#merging) is not built, so each camp leaves fewer people for the village.

### Scout, sniper, drone — Unled individuals

The cases that motivated the unled model: templates fielding one person (or machine), where
an officer in the chain is pure noise.

| Tag | Base | Default | Max |
| --- | --- | --- | --- |
| Scout | 1 | 1 | 1 |
| Sniper | 1 | 1 | 2 |
| Drone | 1 | 1 | 4 |

A `Max` above 1 (a sniper pair, a drone flight) allows a small pooled group that still has no
officers, no hierarchy and no tier structure — it splits and merges by ones.

---

## Future review

**Banked-XP promotion surge** (from the "stall & bank XP" cap-collision rule).
When a player is at their per-rank officer cap, an experience-ready officer stalls, banks the
experience, and auto-promotes when a slot frees.

* **Pros:** no wasted progress; forgiving; rewards expansion (grow the army → caps rise →
  your veterans finally earn their stars); minimal micromanagement.
* **Cons:** enables a *promotion surge* — bank experience-ready officers during peacetime,
  then expand territory/army to lift every cap at once and cash in a wave of instant
  high-rank officers, potentially swinging a war right after a conquest. Also makes the cap
  feel "soft".
* **Mitigations to weigh:** cap banked experience (e.g. at most one rank's worth), decay
  banked experience over time, or throttle promotions-per-turn.

**Overload** (parked). A commander taking responsibility for another's orphaned soldiers when
that officer dies — intentionally left out of the current model; revisit later.

**Unled units and the promotion ceiling.** Do unled soldiers count toward `totalSoldiers` in
`maxOfficers(rank) = floor(totalSoldiers / divisor[rank]) + perkBonus[rank]`? If they do,
settler spam inflates the officer cap — the same exploit shape as the rejected officer farm.

**Unled units and Combat Experience.** Command Experience is settled (unled units earn none).
Combat Experience is a separate currency: if unled units earn it, the academy conversion lets
a veteran scout corps feed the officer pool indirectly. Feature or leak — undecided.

**Compiled snapshots are replaced on recompile.** A fielded unit references its template's
compiled snapshot, which is overwritten when the template is recompiled — so fielded units
silently track template edits. That collides with "existing units keep working exactly as
they are" (see the obsolescence design). An obsolescence-era problem (snapshot versioning),
noted now rather than solved now.

**Promotion ceiling basis.** Cap is currently `floor(totalSoldiers / divisor[rank]) + perks`.
Consider whether settlement count or other factors should also feed it.

---

## Open TODOs

<span style="color:orange;">TODO: Units (up to the applicable quantity) of domain Land or Sea may be on the Water domain provided there are Units carrying a respective `LAND_CARRYING_CAPACITY` or `AIR_CARRYING_CAPACITY`.

<span style="color:orange;">TODO: Unit Design: component production time.

<span style="color:orange;">TODO: Material Class. When designing a Unit you choose which **Class** of component to equip (e.g. you choose to give a
soldier a sword). The *concrete* type of sword (broadsword, short sword, katana) is decided **at
creation time** from available assets, ordered by the player's [Material Preference](../production-and-assets.md).

<span style="color:orange;">TODO: Obsoleting a component check. When a component is made obsolete by a new technology discovery, it is no longer used in automatically generated unit designs. Existing units keep working and may upgrade. When **all**
components of a unit are obsolete, the unit design itself is obsoleted.

<span style="color:orange;">TODO: When a unit has multiple weapons, how is partial ammunition availability handled?

TODO: Integrated design with [Infrastructure](../campaign-map/infrastructure.md).</span>
