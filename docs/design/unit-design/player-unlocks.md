# Player Unlocks

How a player comes to own a unit component or a unit template, and where the code that grants it lives.

The per-player *state* is `PlayerUnlockedComponent` and `PlayerUnlockedTemplate`, both described in [unit-design-system.md](unit-design-system.md#per-player-unlock-state). This page covers the **granting** side: who writes those rows, when, and by what rule.

> **Scope.** This is the mechanism, not the sources. What *causes* an unlock — research, trade, espionage, battlefield capture, conquest — belongs to [technology.md](../technology.md). What the player is *offered* when an unlock supersedes something older belongs to [unit-design-supercessions.md](unit-design-supercessions.md). This page is the seam between them.

---

## The writers

Two places write unlock rows, and nothing else does:

| Writer | When | What it writes |
| --- | --- | --- |
| `GameSetupService.SeedStarterUnitsAsync` | Game creation | Every starter template, its body and every fitted component, for every player, stamped `0` |
| `PlayerUnitUnlockService.ReconcileAsync` | End of Turn, from `ApplyResearch`, when the pass discovered at least one technology | The components the player's discovered technologies grant, and the global templates those complete, stamped with the current Round |

Four read paths consume the rows:

| Reader | What it filters |
| --- | --- |
| `GetUnlockedBodiesHandler` | Bodies the player may design on |
| `GetSlotCandidateComponentsHandler` | Components that may be fitted into a slot |
| `GetPlayerTemplatesHandler` | Global templates the player has, plus their own custom ones |
| `UnitTemplateAssembly.ResolveAsync` | Every component referenced by a save must be unlocked |

Each reader writes its own `PlayerId == x && ObsoleteOnTurn == null` filter; there is no shared predicate (see [Follow-ups](#follow-ups)).

---

## `IPlayerUnitUnlockService`

In `Features/Technologies/Services`, registered scoped beside `IPlayerOfficerRankUnlockService` and `IPlayerAssetUnlockService`, which follow the same shape.

```csharp
Task<UnitUnlockResult> ReconcileAsync(AscendantEmpireContext context, int playerId, int roundNumber, CancellationToken cancellationToken);
```

`UnitUnlockResult` carries the component ids and template ids the call newly unlocked.

### It reconciles rather than grants

The service is not told what to unlock. It works out what the player *should* hold from their discoveries and adds whatever is missing:

1. The player's `PlayerTechnologies` are loaded into the tracker and read back from `Local`, so a discovery made earlier in the same unsaved pass counts.
2. Every `TechnologyGrant` of target type `UnitComponent` and effect `Unlock` on a Discovered technology names a component. A grant whose target no longer exists is skipped, since `TargetId` carries no foreign key.
3. Each such component the player has no row for gets one.
4. Every global template (`GameId == null`, `PlayerId == null`) the player has no row for is checked against the player's full component set, including the rows just added. A template whose body and every fitted component are held gets a row.

Templates are never named by a grant: a template unlocks only through step 4. Game setup is the one exception, granting its starter templates outright.

### Decisions

**The caller's context, and the caller saves.** Every caller is mid-transaction: `ApplyResearch` writes research state, the discoveries, the unlocks and their notifications in one unit of work. A service that saved on its own would split that, and a failure between the halves would leave a player with research they were never given the parts for. The service never calls `SaveChangesAsync`.

**Convergent and one-way.** A row that exists is left completely alone — not duplicated, not re-dated, and not reinstated if it is obsolete. Re-running a reconcile therefore costs nothing, and a grant authored after a player discovered its technology reaches them at their next discovery. Obsolescence is a deliberate player choice under [unit-design-supercessions.md](unit-design-supercessions.md); a reconcile undoing it would be a bug. Enforcing this in code rather than leaning on the composite primary keys also keeps the tests off the containerised tier.

**The Round is passed in.** `UnlockedOnTurn` is a plain `int` with no foreign key. `ApplyResearch` passes `TurnPipelineContextData.CurrentRoundNumber`; game setup writes `0`, which carries the same "before the campaign" meaning it carries on compiled template snapshots. Taking the Round as a parameter keeps a database round-trip out of a per-player loop.

**The cascade writes rows rather than being derived on read.** Deriving template availability from the component set on every read was rejected:

- **Per-player facts need somewhere to live.** `UnlockedOnTurn` records *when*, and `ObsoleteOnTurn` records a player's retirement decision. A derived view can hold neither.
- **The reads are the hot path.** The designer's template list would become a group-by over `UnitTemplateComponent` with a subset test, on every load, for every player.
- **Unlocking is an event.** `ApplyResearch` raises a `UnitComponentUnlocked` and a `UnitTemplateUnlocked` notification for each id the reconcile returns; derived state has no moment at which it becomes true.

**Custom templates are exempt.** A player-owned template is assembled only from parts the player already holds — `UnitTemplateAssembly` enforces that on save — so it never needs a row, and the cascade looks only at global templates.

**The cascade is not narrowed.** Step 4 checks every global template the player lacks, not only those containing a newly granted component. That is what lets a template unlock when its last part came from game setup or an earlier reconcile, and the catalogue is small. If it grows enough to matter, narrow by the granted component ids through `IX_UnitTemplateComponent_Component`, the way `AffectedTemplateRecompiler.FindAffectedTemplateIdsAsync` does — and accept that a template whose parts were all held beforehand would then stay locked.

**Obsolete components still count towards a template.** The cascade tests against every component row the player holds, obsolete ones included, so a template built on a retired part does unlock.

---

## Game setup

`SeedStarterUnitsAsync` grants the starters itself, inline, inside the same `SaveChangesAsync` that spawns the starting `UnitInstance` rows. Every player gets the same set: each starter template, plus the distinct union of their bodies and fitted components, all at `UnlockedOnTurn = 0`. The loud failures around it are documented in [starting-requirements.md](../starting-requirements.md#verifying-the-setup), and `StarterUnitSpawnTests` covers the behaviour end to end.

Game setup does **not** run `IPlayerUnitUnlockService`, although it does run the officer-rank reconcile. A component granted by a *starting* technology is therefore not unlocked until the player's first discovery, when `ApplyResearch` reconciles.

---

## The starter set stays a code constant

`GameSetupService.StarterTemplateCodes` (`SETTLER`, `SCOUT`) stays a constant. The alternatives — a flag on the global `UnitTemplate`, or a `DatabaseSeeding/SeedData` class beside `TagTypeSeedData` — were weighed and declined for now:

- The seed does create the starter templates themselves (`StarterTemplateSeedData`, see [starting-requirements.md](../starting-requirements.md)), but **which codes are required** is a different question from **what those templates contain**. Moving the required list into seed data would make one array marginally more editable at the cost of the guarantee below.
- A flag on `UnitTemplate` lets a database silently disagree with the application. Today a missing or misconfigured starter fails game creation with a specific, actionable message; a data-driven set can instead be *empty*, which fails as a game with no units and no error.
- The current arrangement is documented end to end, including how to add one ([starting-requirements.md](../starting-requirements.md#adding-another-starting-unit-later)).

**Revisit when starter sets become per-faction or per-scenario.** At that point the set is genuinely data — different players get different starters — and a single compiled array cannot express it.

---

## Testing

The reconcile is covered through `ApplyResearchTests`: a discovery unlocks the component it grants and every global template it completes, and announces both, while a template still missing a part stays locked; and rows the player already holds are neither duplicated nor re-dated. `StarterUnitSpawnTests` covers the game-setup grant.

---

## Follow-ups

- **Game setup should reconcile.** Running `IPlayerUnitUnlockService` once per player after the starting technologies are discovered would close the starting-technology gap above.
- **A shared predicate.** A `PlayerUnlockQueries` exposing `UnlockedComponentIds` / `UnlockedTemplateIds` as composable `IQueryable<int>`s would let the four readers stop restating `ObsoleteOnTurn == null`.
- **Obsolete grants.** `TechnologyGrantEffect.Obsolete` grants on unit components are not applied, and nothing stamps `ObsoleteOnTurn`. The write belongs to the obsolete-offer handler owned by [unit-design-supercessions.md](unit-design-supercessions.md#out-of-scope-explicit-follow-ups).
- **`PlayerUnitDesignState` is dead weight.** The prototype entity — `IsUnlocked` / `IsObsolete` booleans over `UnitDesign` — is still mapped alongside the pair that replaced it. Removing it is its own task.
- **`HasBeenPrototyped` is written by nothing.** `GetPlayerTemplatesHandler` projects it and it is always `false`. Either prototyping sets it or the field should go.

## Open questions

- **Does an unlock ever need to be revoked outright?** Conquest can take territory; nothing in [technology.md](../technology.md) says knowledge can be taken back, so there is no delete path. If one is ever needed, deciding between a hard delete and a third timestamp is a real decision, not a detail.
- **Should an obsolete component still complete a template?** Today it does. Handing a player a new design built on a part they have retired may be wrong, but it has not been play-tested.
