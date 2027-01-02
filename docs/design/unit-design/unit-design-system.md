# Unit Design System

The Unit Design System lets a player assemble their own unit designs from a catalogue of unlockable parts. This page covers the player-facing concepts first, then the technical model that backs them.

## Concepts & In-Game Considerations

**Terminology specific to this page:**

* Cost - a cost is both a type and a quantity of `Asset`.

* A `Template Slot` is a place where a `Unit Component` can be plugged in to a Body Component. Only Body Components expose Template Slots. It has the following properties:
  
  * Visible - y/n
  
  * X/Y (where it sits on the UI)
  
  * 1 or more Unit Component acceptance rules (e.g. must be of type weapon, must have a weight no greater than X, must be a subtype of Y)

### The building blocks

* A **Unit Component** is a single part you fit onto a design. Every component has a category — a body, weapon, engine, armour, equipment or training aid.

* A **Body** is the chassis every design is built around. It decides the Domain the unit moves in (land, sea, air or near-Earth orbit), how fast it moves, how much health it has, how many individuals the unit fields, and — crucially — which **Template Slots** are available to fit other parts into.

* A **Template Slot** is a socket on the body. Each slot only accepts certain kinds of part (via its acceptance rules), so a "weapon mount" won't take an engine.

* A **Unit Template** is a finished design: one body, plus the parts fitted into its slots.

### Unit Template

* As the Player gains certain technological advances, they unlock `Unit Components`.

* Once all Unit Components are unlocked, a `Unit Template` is unlocked.
  
  * <span style="color:orange;">TODO (later): The player will need to be notified that this is available</span>
  
  * <span style="color:orange;">TODO (later): Need to analyse existing models for obsoleting</span>

### Designing a unit — the trade-offs

The interesting decisions live in how the parts play off each other:

* **Weight vs. mobility & power.** Heavier loadouts cost movement and power budget. Concretely, a body's battle-map movement is its **Power less the weight of everything fitted to it**: a man carrying a knife crosses 6.5 tiles a turn, the same man with a sword or spear 6, and in armour with a spear and shield 5. Every piece of kit is therefore paid for in tiles. See [Battle-map movement points](#battle-map-movement-points) for the arithmetic.

* **Sight vs. detection vs. visibility.** Sight is how far the unit sees terrain, buildings and assets — summed across its components, it is what sets the unit's reveal radius on the campaign map. Detection is how well it spots *other units*; visibility is how easily it is spotted. A scout wants high sight and detection, and low visibility. All three are optional per component: leaving one empty means that component contributes nothing to it.

* **Weapons.** Damage is split across five types — crush, pierce, burn, slash and poison — and a weapon has a range band, may be dual-wielded, and can only engage the Domains it is built to hit. A ranged weapon's shots either arc or fly straight, which is its [trajectory](#weapon-trajectory).

* **Armour.** Reduces incoming damage per damage type, so armour choices are a direct answer to the weapons you expect to face.

* **Unit size.** Size bounds no longer live on the body (the min/max/step fields were removed in UD-29). A unit's legal sizes come from its military organisation: the structure's tiers and rank ceilings for commissioned units, or the tag's authored Base/Default/Max for unled units. See [military-organisation.md](../units/military-organisation.md#size-model--operative-vs-ceiling).

* **Tags.** Tags act both as buffs and as classification labels (e.g. "sword", "stealth"). Because slot acceptance rules can match on tags, they also decide what is allowed to fit where.

### Upgrades & obsolescence

Newer components and templates can **supersede** older ones, forming upgrade paths. When a player unlocks a superseding part, the game can offer to retire the part it replaces. (See the supersession design doc for detail.)

### Past Decisions

1. **Only a Body component can have slots.** I previously lifted this, but design complexity wasn't worth the pay-off.

2. **Slots are not locked per Player.** In fact, I've removed all locking functionality on a slot. Customisation is prevented by components only.

## Technical Details

### Model overview

The catalogue is a single `UnitComponent` table (schema `unitdesigns`, see `AscendantEmpireContext`), with each row carrying at most one type-specific extension: `UnitComponentBody`, `UnitComponentWeapon` or `UnitComponentArmour` (each 1:1, sharing the component's primary key). A component's `ComponentType` decides which extension it has. A body may additionally carry an *inherent* weapon and/or armour (e.g. a cavalry charge) alongside its body extension.

Template Slots (`UnitComponentSlot`) hang off `UnitComponentBody` — only bodies expose slots. Each slot owns one or more acceptance rules (`UnitComponentSlotRule`).

### Component types

`ComponentType` is: `Body`, `Weapon`, `Engine`, `Armour`, `Equipment`, `Training`, `Extension`. `Extension` exists in the enum but is currently a no-op (no special handling); the others behave as their names suggest, though only Body/Weapon/Armour have a dedicated extension table today.

### Bodies, weapons and armour

* `UnitComponentBody` holds the movement Domain (`DomainType`), the movement class (see [Movement class](#movement-class)), campaign and battlefield movement points, power, hitpoints, and the body's `Slots`. (The unit-size bounds — min/max/increment — were removed in UD-29; sizing is a military-organisation concern.) Its `BattlefieldMovementPoints` column is ignored, because the value is derived at compile time (see [Battle-map movement points](#battle-map-movement-points)). `CampaignMovementPoints` is authored and copied through unchanged.

* `UnitComponentWeapon` holds an attack `DamageProfile` (a five-value complex type: Slash, Pierce, Crush, Burn, Poison), a min/max range, a trajectory (see [Weapon trajectory](#weapon-trajectory)), a dual-wield flag, and a set of `UnitComponentWeaponDomainModifier` rows. Each modifier both declares a Domain the weapon can attack and scales its damage there.

* `UnitComponentArmour` holds a resistance `DamageProfile`.

### Weapon trajectory

`WeaponTrajectory` says how a ranged weapon's shots travel. An `Arcing` weapon can hit an enemy seen by any Unit of the same Command, while a `DirectFire` weapon needs the shooting Unit to see the enemy itself. Combat does not read it yet.

A weapon is ranged when its maximum range is above 1. A ranged weapon must have a trajectory and a melee weapon must not. `UnitComponentReconciler.ValidateComponent` enforces this for every path that saves a weapon, including a body's inherent one: the Entity Setup Tool, the bulk upsert, the catalogue import and the database seed. There is no database constraint behind it.

It is authored beside the range in the Entity Setup Tool, where a weapon that becomes ranged starts as direct fire. The catalogue export and import and the component reads carry it, and the Unit Designer shows it with the weapon's range. The seeded sling is `Arcing`.

### Movement class

`MovementClass` says how a Land body gets about: `Foot`, `Mounted` or `Wheeled`. It is required for a Land body and empty for any other Domain. `UnitComponentReconciler.ValidateComponent` enforces this for every path that saves a body: the Entity Setup Tool, the bulk upsert, the catalogue import and the database seed. There is no database constraint behind it.

The class is authored on the body's Properties page in the Entity Setup Tool, where a new Land body starts with none chosen. `CompileUnitTemplateHandler` copies it onto `CompiledUnitTemplate`, and the catalogue export and import carry it. The seeded human is `Foot`. Nothing reads the class yet, and the player-facing reads do not return it. The battle map ground costs that will use it are designed in [the battle map movement spec](../../superpowers/specs/2026-12-29-battle-map-movement-design.md).

### Movement tags

Movement tags say which rivers, lakes and cliffs a Unit can cross. The seeded human is `can-learn-swimming`, and the Rock Climbing and Abseiling Training components carry `rock-climber` and `abseiler`. The technology `TerrainMasteryHilly` grants both components. The human body has one Training slot, so a design takes one or the other.

A swimmer that carries too much compiles with a `drownable` capability, which is worked out rather than authored. What each tag means, and the drownable rule, are in [tags-and-modifiers.md](tags-and-modifiers.md#movement-tags).

### Tags and supersession

Bonus/classification tags live in `Tag` (`TagType` categorises them) and attach to components through the `UnitComponentTag` join. Upgrade paths are directed links: `ComponentSupersession` between components and `TemplateSupersession` between templates, each keyed predecessor→successor with an `IsRecommended` flag.

### Slots and acceptance rules

A `UnitComponentSlot` records its owning body (`UnitComponentBodyId`), a required `DisplayName`, a `Code`, a visibility flag, a normalized UI position, and its rules. The `Code` is the slot's portable identity (unique per body, and what a catalogue import matches on) but is never hand-authored: the Entity Setup Tool slugifies the display name into it, using the same lowercase/hyphen convention as component and tag codes. That is why the display name is required, and why two slots on one body may not share a name — they would derive the same code. A `UnitComponentSlotRule` has a `RuleType` (`ComponentType` or `HasTag`), a `SlotRuleOperator` (`Equals`, `NotEquals`, `In`) and a string value. `SlotRuleEvaluator` is the single authority for "what fits where" — a candidate is accepted only if it satisfies *every* rule on the slot.

### Templates and compilation

A `UnitTemplate` references its `BodyComponent` and holds one `UnitTemplateComponent` per filled body slot (each pins a slot to the fitted component; at most one component per slot). Global/common templates carry a unique `Code` and no game/player; custom templates are owned by a player.

`UnitTemplateAssembly` resolves a save request (a base body code plus a positional list of slot codes), enforcing that the base is a Body and that every fitted part passes `SlotAssemblyValidator` — which checks each fitted component sits in one of the body's own slots, satisfies that slot's rules, and that no slot is filled twice. `CompileUnitTemplateHandler` then produces a denormalized snapshot (`CompiledUnitTemplate` + `CompiledUnitTemplateComponent` + `CompiledUnitTemplateCapability`) with the design's aggregated stats, readable without the per-player unlock filter (e.g. for enemy designs). Most of those stats are sums or straight copies; battle-map movement is the one that is *calculated* — see [Battle-map movement points](#battle-map-movement-points).

### Battle-map movement points

A template's battle-map movement is derived at compile time from its body's power and the weight of what is
fitted to it. The formula, its calibration and its two implementations are in
[unit-movement.md](../units/unit-movement.md#the-allowance--built).

### Per-player unlock state

`PlayerUnlockedComponent` and `PlayerUnlockedTemplate` track which parts and templates a player has unlocked, each with an `ObsoleteOnTurn` field for soft obsolescence. There is **no** per-player slot locking — slots have no lock flag and no per-player unlock table (see Past Decisions).

How rows get *written* — game setup, the research reconcile, the component-to-template cascade, and the turn stamping — is in [player-unlocks.md](player-unlocks.md).

### Conventions

* **Fixed-point (Scale 1,000).** Weight, sight, detection, visibility, movement points, power, hitpoints, every `DamageProfile` value and weapon domain multipliers are stored as raw `long`s where 1,000 = 1.0 (`ScaledAmount`). Editors convert to/from human-friendly decimals at the edit boundary.

* **Enums serialize as their string names** over the API — `Program.cs` registers a `JsonStringEnumConverter` — so the frontend TypeScript contracts use string unions matching the C# member names, not numbers.

* **Normalized slot positions.** A slot's UI X/Y is an offset from the owning body image's centre, where 0 is centre and ±1 the edges; values may fall outside −1…1 for slots beyond the image bounds.

### API surface & tooling

Unit design is served by **five controllers**, split out of a single 712-line `UnitDesignController` one endpoint per commit (see [UD-32](../../work-in-progress/UD-32.md) for the increment-by-increment record). Routes come from the class name via `KebabCaseParameterTransformer`, so each controller owns exactly one URL prefix.

| Controller | Route prefix | Endpoints | Authorization |
|---|---|---|---|
| `UnitDesignerController` | `/unit-designer` | `GET bodies`, `GET bodies/{bodyComponentId}/slots/{slotId}/components`, `GET templates`, `POST templates`, `PUT templates/{templateId}`, `GET templates/{templateId}/compiled` | `[Authorize]`, any authenticated player |
| `UnitDesignCatalogueController` | `/unit-design-catalogue` | `GET`, `GET {code}`, `POST`, `PUT {code}`, `POST bulk` | `EntitySetupTool` on the writes; the two reads are ungated — see below |
| `UnitDesignTagsController` | `/unit-design-tags` | `GET`, `POST`, `PUT {id}`, `GET types`, `PUT types` | `EntitySetupTool` on the writes; the two reads are ungated — see below |
| `UnitDesignTransferController` | `/unit-design-transfer` | `POST export`, `GET export/download`, `POST import` | `SystemPanel` |
| `GlobalUnitTemplatesController` | `/global-unit-templates` | `POST`, `PUT {id}`, `POST recompile-all` | `EntitySetupTool` |

**The designer** is the player-facing assembly bench, and the only one of the five reachable by an ordinary player. It never takes identity from the request: game and player come from the caller's game token via `TryGetGameContext`, which answers 403 when no game has been entered. Its feeds are unlock-scoped — `GET bodies` returns only bodies the player has unlocked, and the slot-candidate feed returns only unlocked components that satisfy the slot's rules, evaluated in memory by the shared `SlotRuleEvaluator`. The route names `bodies` because the owner of a slot is always a body; `GetSlotCandidateComponentsHandler` enforces that by matching the slot on `UnitComponentBodyId`. `GET templates` returns the player's unlocked global templates and own designs, each with the compiled `Stats` a Settlement's recruitment dialog describes and sizes it by; `Stats` is null for a template with no compiled snapshot. The compiled-snapshot read is the one feed that is not unlock-filtered, because it serves enemy designs as readily as the caller's own. It is still scoped to the caller's game: it returns global templates and custom templates from that game, and answers 404 for a custom template from any other.

**The catalogue** is the dev "god-view" over every component: `GET /unit-design-catalogue` returns the whole graph, `GET /unit-design-catalogue/{code}` one component in full for the edit dialog, and authoring goes through either the single-component `POST`/`PUT {code}` pair or the bulk upsert path (`POST /unit-design-catalogue/bulk`, `BulkUpsertUnitComponentsHandler`, keyed by `Code`). Tags and tag types are the same shape of dev-authored reference data and sit on their own controller, with `{id:int}` on the tag update keeping it distinct from the literal `types` segment.

**Transfer** round-trips the catalogue between databases as a zip through the dev Entity Setup Tool, carrying each component with its slots nested under the body. It is the only controller here that is not purely mediator-dispatched: export and import run as background processes and return a `processId` the caller polls, while the download reads the process row through an `IDbContextFactory` and streams a file off disk. That mix of authorization posture (`SystemPanel`, not `EntitySetupTool`) and architectural style is why transfer is its own controller rather than part of the catalogue.

**Global templates** are separated from the player templates they share a table with because they are a different asset: no game, no player, a required and unique `Code`, and no unlock check on save. `POST /global-unit-templates/recompile-all` is the exception to that controller's name — it rebuilds every compiled snapshot, custom templates included, and lives there for its permission gate rather than its scope. Saving a component, singly or in bulk (the database seed included), already recompiles every template built on it, through `AffectedTemplateRecompiler`. A template that fails to recompile there is only logged, so run `recompile-all` to see the failures, or after a change to the compile itself.

> **Four reads carry no permission gate**: `GET /unit-design-catalogue`, `GET /unit-design-catalogue/{code}`, `GET /unit-design-tags` and `GET /unit-design-tags/types`. They are not anonymous — the `FallbackPolicy` still requires a token — but any authenticated account can read the whole dev catalogue. Gating them is tracked as **UD-35**, and is blocked on the designer moving onto its own unlock-scoped feeds rather than loading through the god-view.
