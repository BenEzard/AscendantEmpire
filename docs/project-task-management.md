# Project Task Management (Planner API)

Work on Ascendant Empire is tracked in a separate application, **Planner** (`P:\Development\Planner`), which exposes a REST API. This document explains how to add and manage Ascendant Empire tasks through that API.

Planner is a .NET solution with a React frontend. It is **not** part of this repository — this document only describes how to talk to it.

---

## 1. Connecting

| | |
|---|---|
| **Base URL** | `https://localhost:7207` — routes are flat, exactly as written throughout this document |
| **Base URL (alternate)** | `http://localhost:5273/api` — the same routes under an `/api` prefix |
| **Base URL (plain HTTP)** | `http://localhost:5150` — issues a **307 redirect** to the HTTPS URL |
| **Auth** | None. The API is unauthenticated and local-only. |
| **Content type** | `application/json` |
| **API reference (dev only)** | `https://localhost:7207/scalar/v1` (OpenAPI doc at `/openapi/v1.json`) |

Both bases reach **one database**, so either is safe to write through, and which ones are listening depends on how Planner was launched. **Use `https://localhost:7207` and don't test it first** — the value of a probe is one HTTP call's worth of certainty about something that is almost always true. If a call fails to connect, *then* try `http://localhost:5273/api`, and if that fails too, say the API isn't reachable.

The dev certificate is self-signed, so certificate validation has to be skipped:

- **Git Bash / curl:** add `-k`
- **PowerShell:** call `curl.exe` explicitly (bare `curl` is an alias for `Invoke-WebRequest`, and Windows PowerShell 5.1 has no `-SkipCertificateCheck`)

Planner can be started from `P:\Development\Planner` with `dotnet run --project Planner.Api --launch-profile https`. **Do not start it without being asked** — assume it is running, and say so if it isn't.

---

## 2. The data model

```
Project  (Ascendant Empire, id 4)
  ├── ProjectColour / ProjectLabel   ← the project's own palette and tag vocabulary
  └── ProjectComponent   (Battle Map, Combat Mechanics, …)   ← has an abbreviation, e.g. "BM"
        └── Epic         (a titled body of work, e.g. "CM-93 Implement Rivers")
              └── Task   (the unit of work, e.g. "BM-3")     ← what you normally create
```

The important consequences:

- **A task is created against a Component, never against the Project.** The owning component is part of the URL, so you must resolve the right component id first.
- **Every task belongs to exactly one Epic** of its own component. A task created without an `epicId` goes into the component's **"Unsorted"** Epic, which the server creates on demand. Unsorted is an ordinary Epic in every other respect.
- An Epic's **status is derived** from its tasks, never stored or set (see §4).
- **Links** connect tasks and Epics within one project — either a precedence ("A must be done before B") or an undirected relationship. A task with an unfinished prerequisite is **blocked**.
- Colours and labels are **per-project vocabularies**: a task refers to them by id, and only to its own project's.

### How the routes are shaped

The hierarchy above is the URL shape, and it decides where each route lives:

- A **collection** that only exists inside a parent hangs off that parent — `/projects/{projectId}/components`, `/components/{componentId}/tasks`, `/components/{componentId}/epics`, `/projects/{projectId}/labels`, `/projects/{projectId}/colours`.
- An **individual item** has an id that is unique on its own, so it is addressed flat — `/components/{id}`, `/tasks/{id}`, `/epics/{id}`, `/links/{id}`. Labels and colours are the exception: they stay under their project (`/projects/{projectId}/labels/{id}`).
- The **batch create**, `POST /tasks`, and the link create, `POST /links`, are posted to flat collections: a batch may span several components, and a link may join two of them, so there is no one parent to nest under.

A parent id never appears as a query parameter. Query parameters are only ever filters that narrow a collection (`includeDeleted`, `statuses`, `search`, …).

### Collection responses are wrapped

Every collection comes back as an object with one named array, not a bare JSON array:

| Endpoint | Shape |
|---|---|
| `GET /projects` | `{ "projects": [ … ] }` |
| `GET /projects/{projectId}/components` | `{ "components": [ … ] }` |
| `GET /components/{componentId}/tasks`, `POST /tasks` | `{ "tasks": [ … ] }` |
| `GET /components/{componentId}/epics` | `{ "epics": [ … ] }` |
| `GET /projects/{projectId}/labels` | `{ "labels": [ … ] }` |
| `GET /projects/{projectId}/colours` | `{ "colours": [ … ] }` |
| `GET /projects/{projectId}/task-status-counts` | `{ "counts": [ … ] }` |

Single-item responses (`GET /tasks/{id}`, `POST /components/{componentId}/tasks`, …) are the bare entity, unwrapped. An empty collection is a `200` with an empty array, never a `404`.

### Task and Epic codes

Every task gets a human-readable code of the form `<component abbreviation>-<number>`, e.g. `BM-3`. Every Epic gets one too, from the **same counter**, so an Epic code (`CM-93`) never collides with a task code in the same component.

- The number is **per-component** and **server-assigned** — never send it yourself.
- Numbers are **never reused**. Deleting or cancelling a task retires its number.
- The code is composed from the component's *current* abbreviation at read time, so renaming an abbreviation re-labels every task and Epic in that component immediately.
- Moving a task to an Epic in a different component re-keys it against the destination's counter.
- A create that implicitly makes a new Unsorted Epic claims a number for that Epic as well.

---

## 3. Ascendant Empire components

Project id **4**. The ids below are the live ones, last confirmed against `GET /projects/4/components` and each component's `GET /components/{id}/epics` on **2026-12-23**. Components are added rarely and never renumbered, so **treat this table as authoritative and post straight to it** rather than listing the components first. A `404` from a component route is the signal that it has gone stale; re-list then.

| Component id | Name | Abbreviation | Named Epics (`epicId`: code title) |
|---|---|---|---|
| 5 | Battle Map | `BM` | none |
| 6 | Combat Mechanics | `COMM` | none |
| 7 | City Development | `CD` | 18: CD-36 Settlement-construction refactor · 43: CD-38 All construction works inside a Settlement · 44: CD-40 Settlement Stockpiles · 45: CD-43 Interaction with Settlements on the Game UI |
| 8 | Campaign Map | `CM` | 3: CM-91 Unit Support and Regeneration · 4: CM-92 Map Resources · 6: CM-93 Implement Rivers · 8: CM-94 Tile Ownership · 19: CM-96 Spotting and Concealment |
| 9 | Diplomacy | `D` | 22: D-3 First Contact · 41: D-4 Players are unknown at the start of the Game |
| 10 | Entity Setup | `ES` | none |
| 22 | Forces | `F` | 1: F-52 Intelligence and Sightings · 2: F-53 End of Dev Tidy-Up · 12: F-54 Force carrying MapResources · 13: F-55 Movement · 42: F-57 Add an Experience value to Forces |
| 11 | General | `G` | 10: G-199 Accessibility (WCAG 2.2 AA) · 14: G-200 In-Game Notification Panel · 15: G-201 Fable Review |
| 12 | Game Mechanism | `GM` | none |
| 13 | Game Setup | `GS` | none |
| 14 | Map Editor | `ME` | 5: ME-60 Map Resources |
| 23 | MatchMaker | `MM` | none |
| 15 | Resource System | `RS` | 9: RS-81 Code Cleanup · 11: RS-82 Asset Bank refactor · 17: RS-83 Tile Resource Usage simplification |
| 24 | System | `S` | none |
| 16 | Technology | `T` | none |
| 17 | Unit Design | `UD` | 46: UD-69 Component Selection Wiring |

Every component except Diplomacy also has an **Unsorted** Epic, which isn't listed: a task sent with no `epicId` lands there, so it never needs an id. Epic ids are global, not per-component, which is why they are addressed flat at `/epics/{id}`. Epics are the one part of this table that moves, so a task destined for a named Epic is the one case worth a `GET /components/{componentId}/epics` first; a task going into Unsorted needs no lookup at all.

Use **General (11)** when a task doesn't clearly belong to a specific component (cross-cutting refactors, tidy-ups, infrastructure).

> Component **22, Forces (`F`), was abbreviated `TM`** when it was called Troop Management. Because a code is composed from the component's *current* abbreviation at read time, the `TM-n` codes that appear in older commit messages and documents now read `F-n` and refer to the same tasks.

### Colours and labels

Project 4's colours, by id: `1` `#ef4444` · `2` `#f97316` · `3` `#f59e0b` · `4` `#22c55e` · `5` `#14b8a6` · `6` `#3b82f6` · `7` `#8b5cf6` · `8` `#ec4899`. None is named. Project 4 has **no labels** yet.

---

## 4. Enumerations

All are sent and returned as **integers**, not strings.

### `status` — `ProjectTaskStatus`

| Value | Meaning |
|---|---|
| `0` | Not Started |
| `1` | Underway |
| `2` | Completed |
| `3` | Cancelled |

Omitted on create → `0` (Not Started).

An **Epic's** status is derived from its live tasks, ignoring cancelled ones: all Not Started → `0`, all Completed → `2`, anything else → `1`. An Epic also carries `isFinished`, true when it has at least one task and every task is Completed or Cancelled.

### `priority` — `TaskPriority`

| Value | Meaning |
|---|---|
| `0` | Low |
| `1` | Medium |
| `2` | High |

Omitted or `null` on create → **`1` (Medium)**, deliberately *not* the enum's zero member.

### `type` — `TaskType`

| Value | Meaning |
|---|---|
| `0` | Feature |
| `1` | Bug |
| `2` | Technical |
| `3` | Documentation |
| `4` | Research |
| `5` | Design |
| `6` | Testing |

Omitted on create → `0` (Feature).

### `kind` — `LinkKind`

| Value | Meaning |
|---|---|
| `0` | Precedence — `from` must be done before `to`. |
| `1` | Relationship — undirected; the server stores its ends in a canonical order. |

### `createdWithin` — `TaskCreatedDateRange`

A **read filter only**; it is never stored on a task.

| Value | Meaning |
|---|---|
| `0` | All Time — no narrowing by age. The resting state. |
| `1` | Today — created at or after local midnight this morning. |
| `2` | Yesterday — created during the local day before today, and no later. |
| `3` | Last 30 Days — today plus the 29 days before it. |

Unlike `statuses` and `priorities` this is a **single** value, not a repeated parameter: the windows nest inside one another, so asking for several could only ever mean the widest one. Windows are whole **local** days on the server, not rolling 24-hour spans. Omitting the parameter binds to `0`, which is why All Time is the zero member.

### `colourId` and `labelIds`

A task's highlight colour is `colourId`, the id of one of **its project's colours** (§6), or `null` for none; `null` is a **real value** — passing it clears the colour. Its labels are `labelIds`, an array of its project's label ids; duplicates collapse. An id from another project is a `400`. Reads return both the ids and the resolved values: `colourId` plus `colour` (the hex), and `labels` as `[{ "id", "name" }]` sorted by name.

---

## 5. Adding a task

### Single task

`POST /components/{componentId}/tasks` → **201 Created**, returning the created task including its new `id`, `taskNumber` and `taskCode`, with its URL (`/tasks/{id}`) in the `Location` header.

The owning component comes from the path, so the body carries **only the task's own fields** — there is no `projectComponentId` in it.

```bash
curl -k -X POST https://localhost:7207/components/11/tasks \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Attach permissions to a User",
    "description": "# Overview\nCreate permissions that can be attached to a user account.\n\n# Detail\n* create a game\n* join a game",
    "priority": 1,
    "type": 0
  }'
```

#### Request fields

| Field | Required | Notes |
|---|---|---|
| `title` | **yes** | Non-empty, **max 200 characters**. |
| `description` | no | Omitted, `null`, empty and whitespace-only are all treated alike and stored as `null`. Otherwise stored exactly as sent — **not trimmed**, because leading whitespace is meaningful in Markdown. No length cap; multi-line and Markdown-style content is normal and expected. |
| `epicId` | no | Put the new task in that Epic. Omitted or `null` puts it in the component's **Unsorted** Epic, creating it if needed. An unknown or soft-deleted Epic is a `404`; a live Epic of a **different component** is a `400`. The task is appended to the end of the Epic either way. |
| `status` | no | Defaults to `0` (Not Started). |
| `priority` | no | Defaults to `1` (Medium). |
| `type` | no | Defaults to `0` (Feature). |
| `colourId` | no | A project colour id, or `null`. |
| `labelIds` | no | Array of project label ids. |
| `canvasX`, `canvasY` | no | The task's cell on its Epic's dependency canvas, in grid units. Give **both or neither**; omitted puts it in the Epic's next free cell. |
| `taskOrdering` | no | Legacy manual ordering within the component; the board orders by Epic now. Must be `>= 0`. Defaults to `0`. |

A component id that doesn't resolve to a live component is a `404`.

Do **not** send `id`, `taskNumber`, `taskCode`, `epicOrderNumber`, `isBlocked`, `createdAt`, `updatedAt` or `completedAt` on create — they are all server-assigned.

#### Response

```json
{
  "id": 230,
  "projectComponentId": 11,
  "taskNumber": 132,
  "taskCode": "G-132",
  "title": "Attach permissions to a User",
  "description": "# Overview\n…",
  "taskOrdering": 0,
  "epicId": 37,
  "epicOrderNumber": 27,
  "canvasX": 2,
  "canvasY": 5,
  "isBlocked": false,
  "status": 0,
  "priority": 1,
  "type": 0,
  "colourId": null,
  "colour": null,
  "labels": [],
  "createdAt": "2026-08-01T23:49:23.801508+00:00",
  "updatedAt": "2026-08-01T23:49:23.801508+00:00",
  "completedAt": null
}
```

`isBlocked` is true when the task is Not Started or Underway and has a live prerequisite — on the task itself, or via an Epic at either end — that is itself Not Started or Underway.

### Many tasks at once

`POST /tasks` → **201 Created**, returning the created tasks (with their new ids) as `{ "tasks": [ … ] }`. No `Location` header, since a `201` can only point at one resource.

The body is a **JSON array**, and the array is what distinguishes this from the single create. Each item is the single-create shape plus its **own `projectComponentId`**, since a batch may span several components — that is also why it is posted to the flat collection rather than nested under a component. `epicId` is honoured per item, and items without one go into their component's Unsorted Epic. The insert is **atomic and all-or-nothing** — one bad item fails the whole batch. Maximum **500** tasks per batch.

```bash
curl -k -X POST https://localhost:7207/tasks \
  -H "Content-Type: application/json" \
  -d '[
    { "projectComponentId": 5,  "title": "Fog of war on the battle map", "description": "…", "priority": 2 },
    { "projectComponentId": 8,  "title": "Rivers block line of sight",   "description": "…", "epicId": 6 },
    { "projectComponentId": 5,  "title": "Unit stacking rules",          "description": "…", "type": 1 }
  ]'
```

Each component's numbers are claimed as one contiguous block, so codes never interleave, and tasks are numbered in the order they were listed.

**Prefer the batch whenever adding more than one task** — it is one round-trip and one transaction.

---

## 6. Full endpoint reference

### Projects — `/projects`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects` | All projects, as `{ "projects": [ … ] }`. Optional `?includeDeleted=true`. |
| `GET` | `/projects/{id}` | One project. Optional `?includeDeleted=true`. |
| `POST` | `/projects` | Create (`name`, `description`). → 201 |
| `PUT` | `/projects/{id}` | Full replacement of the mutable state (`name`, `description`, `lastOpenedAt`, `closedAt`). |
| `PUT` | `/projects/{id}/last-opened-at` | Stamp `lastOpenedAt` with server time. **Empty body** — the value written is the server's clock. Returns the updated project. |
| `DELETE` | `/projects/{id}` | Soft-delete. → 204 |

A single project is its own resource with its own URL, so `GET /projects` takes no `id` filter.

### Components — `/components`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects/{projectId}/components` | A project's components, as `{ "components": [ … ] }`. Optional `?includeDeleted=true`. |
| `GET` | `/components/{id}` | One component. Optional `?includeDeleted=true`. |
| `POST` | `/projects/{projectId}/components` | Create (`name`, `abbreviation`, `componentOrdering`) under that project. → 201 |
| `PUT` | `/components/{id}` | Full replacement (`name`, `abbreviation`, `componentOrdering`). Cannot move between projects. |
| `DELETE` | `/components/{id}` | Soft-delete. → 204 |

The create body carries no `projectId`: the owning project is the path, so a body cannot name a different parent to the URL it was posted to.

`abbreviation` is **required**, **uppercase letters and digits only**, and **unique within its project** — two different projects may each have a component abbreviated `API`, but one project may not have two. The uniqueness is DB-enforced across **every** row, soft-deleted ones included, so a deleted component's abbreviation cannot be reused in the same project. A clash is a `409`. Renaming an abbreviation **re-labels every task and Epic in the component immediately**, since codes are composed at read time.

### Project colours — `/projects/{projectId}/colours`

The palette a project's tasks are highlighted from.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects/{projectId}/colours` | The project's colours in palette order, as `{ "colours": [ … ] }`. Each is `id`, `projectId`, `hex`, `name`, `ordering` and `taskCount` (live tasks using it). |
| `POST` | `/projects/{projectId}/colours` | Create (`hex`, optional `name`). → 201 |
| `PUT` | `/projects/{projectId}/colours/{id}` | Replace `hex` and `name`. |
| `PUT` | `/projects/{projectId}/colours/order` | Reorder. Body `{ "colourIds": [ … ] }` listing **every** colour of the project exactly once. → 204 |
| `DELETE` | `/projects/{projectId}/colours/{id}` | Delete. In use by any task → `409` naming how many; `?force=true` deletes anyway and clears it from those tasks. → 204 |

`hex` must be a full `"#rrggbb"` string and unique within the project (a duplicate is a `400`). `name` is optional, max **30** characters; blank means unnamed.

### Project labels — `/projects/{projectId}/labels`

The vocabulary a project's tasks are tagged from.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects/{projectId}/labels` | The project's labels, as `{ "labels": [ … ] }`. Each is `id`, `projectId`, `name` and `taskCount`. |
| `POST` | `/projects/{projectId}/labels` | Create (`name`). → 201 |
| `PUT` | `/projects/{projectId}/labels/{id}` | Rename. |
| `DELETE` | `/projects/{projectId}/labels/{id}` | Delete. In use → `409` naming how many tasks carry it; `?force=true` deletes anyway and strips it from them. → 204 |

`name` is 1 to **30** characters and unique within the project (a duplicate is a `400`).

### Project settings — `/projects/{projectId}/settings`

The defaults a project's board opens with in the Planner UI — its saved filter state. **Nothing in the task workflow needs these**; they are listed for completeness. A project has at most one set, so they are addressed as a singleton under the project rather than as a collection.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects/{projectId}/settings` | The project's settings. A project that has never saved any gets the built-in defaults with `isSaved: false` — a `200`, not a `404`. A `404` means the *project* doesn't exist. |
| `PUT` | `/projects/{projectId}/settings` | Upsert. `201` on the first save (with a `Location` header), `200` thereafter. Returns the saved settings either way. |
| `DELETE` | `/projects/{projectId}/settings` | Discard the saved settings, so the project falls back to the defaults. → 204 |

The body mirrors the task filters: `filterStatuses`, `filterPriorities`, `filterColours` (project colour ids), `filterNoColour`, `filterCreatedWithin`, `filterSearchTitle`, `filterSearchDescription`, plus `filterShowEmptyComponents` and `filterApplyOtherFilters`.

### Tasks — `/tasks`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/components/{componentId}/tasks` | A component's tasks, as `{ "tasks": [ … ] }`. See the filter table below. |
| `GET` | `/projects/{projectId}/task-status-counts` | Per-status counts across the whole project, as `{ "counts": [ … ] }`. Statuses with no tasks are absent rather than zero, and the counts ignore the list endpoint's filters. It hangs off the project because the project is what it summarises. |
| `GET` | `/tasks/{id}` | One task. Optional `?includeDeleted=true`. |
| `GET` | `/tasks/{id}/dependencies` | The task's prerequisites, dependents and relationships, including its Epic's links — see §6 Links. |
| `POST` | `/components/{componentId}/tasks` | Create one under that component. → 201 |
| `POST` | `/tasks` | Create many, atomically, from a JSON array. → 201 |
| `PUT` | `/tasks/{id}` | Full replacement — see below. |
| `PATCH` | `/tasks/{id}` | Partial update of status, priority, type, colour, labels and/or Epic — see below. |
| `PATCH` | `/tasks/{id}/position` | Move the task to another canvas cell (`canvasX`, `canvasY`, both `>= 0`). Returns the task. |
| `DELETE` | `/tasks/{id}` | Soft-delete (stamps `deletedAt`; the row survives). → 204 |

#### `GET /components/{componentId}/tasks` filters

All of them **AND** together, and all are optional. They narrow the collection; the component itself is the path, not a filter.

| Parameter | Form | Notes |
|---|---|---|
| `includeDeleted` | `bool` | Default false. |
| `statuses` | repeated | `&statuses=0&statuses=1`. Omitted or empty means every status. |
| `priorities` | repeated | `&priorities=2&priorities=0`. Omitted or empty means every priority. |
| `types` | repeated | `&types=1`. Omitted or empty means every type. |
| `labelIds` | repeated | A task carrying **any** of them is kept. |
| `colourIds` | repeated | A task with any of these project colours is kept. |
| `noColour` | `bool` | Default false. Alone it narrows to *only* uncoloured tasks; alongside `colourIds` it widens to "one of those colours, or none". |
| `readyOnly` | `bool` | Default false. When true, only Not Started tasks that are **not blocked**. |
| `search` | string | Case-insensitive `like '%term%'`. Empty or whitespace means "no search". **Max 500 characters.** A term is also matched against the **whole task code**, whatever the two flags below say — `search=G-13` finds `G-13` and not `G-132`. |
| `searchTitle` | `bool` | Default **true**. Whether `search` looks at the title. Ignored with no term. |
| `searchDescription` | `bool` | Default **true**. Whether `search` looks at the description. With both flags false, only the task code is left to match. |
| `createdWithin` | single int | `TaskCreatedDateRange` — see §4. Omitted means `0` (All Time). |

An unrecognised status, priority, type or creation-date value is a `400`, not an empty list. So is a non-positive id or an over-long search term.

#### `PUT /tasks/{id}` is a **full replacement**

Send the complete intended state, not just the changed fields — anything omitted is overwritten with its default. Body: `projectComponentId`, `title`, `description`, `taskOrdering`, `status`, `priority`, `type`, `colourId`, `labelIds`, `completedAt`.

- `projectComponentId` must be the task's **current** component; a different one is a `400`. A task changes component only by moving it to an Epic of that component with `PATCH`.
- `priority` and `type` are the two exceptions to full replacement: `null` leaves them alone.
- `colourId` and `labelIds` are replaced outright — omitting them **clears** the colour and the labels.
- There is no `epicId` or canvas cell: this endpoint leaves Epic membership and position alone.

For anything short of a full replacement, use the patch below.

#### `PATCH /tasks/{id}` for a partial update

```json
{ "status": 1 }
{ "priority": 2 }
{ "type": 1 }
{ "colourId": 6 }
{ "colourId": null }
{ "labelIds": [3, 4] }
{ "epicId": 6, "epicOrderNumber": 0 }
```

Only the properties **actually present in the JSON** are applied; the rest of the task is left alone. Presence is tracked rather than inferred from null, because null is a real value for two of these fields:

| Field | Notes |
|---|---|
| `status` | Omit to leave alone. An explicit `null` is a `400` — a task always has a status. Setting `2` (Completed) stamps `completedAt`; any other status clears it. |
| `priority` | Omit to leave alone. An explicit `null` is a `400`, for the same reason. |
| `type` | Omit to leave alone. |
| `colourId` | Omit to leave alone, or pass **`null` to clear it**. |
| `labelIds` | The **complete** new label set, not an addition. Omit to leave alone; `null` or `[]` clears. |
| `epicId` | Omit to leave the task where it is. An explicit `null` is a `400` — every task belongs to an Epic. The Epic must exist, be live and be in the task's **project**; one in another component **moves the task to that component** and gives it a new code. A move that would close a dependency cycle is a `400`. |
| `epicOrderNumber` | Zero-based position **among the other tasks** in the destination Epic, or omitted/`null` for last. Only read when `epicId` is present. Negative is a `400`; anything too large is **clamped**. |

**`title` and `description` are not patchable.** A body naming only those is a `400`, `A patch must change at least one field.`, because neither is in the list above. Editing either means `PUT /tasks/{id}` — read the task first and carry every mutable field back over, or the omitted ones reset to their defaults.

An empty body (`{}`) is a `400` rather than a quiet no-op. A patch naming several fields applies them one at a time and stops at the first failure, so it is **not atomic across fields** — one field at a time always is.

Epic order numbers are maintained as a dense `0..n-1` sequence: both the destination and the Epic the task left are renumbered in full, so gaps never accumulate.

### Epics — `/epics`

Titled bodies of work inside a component. Every task belongs to one.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/components/{componentId}/epics` | A component's Epics in their manual order, as `{ "epics": [ … ] }`. Optional `?includeDeleted=true`. |
| `GET` | `/epics/{id}` | One Epic. Optional `?includeDeleted=true`. |
| `GET` | `/epics/{id}/canvas` | The Epic's dependency canvas: `{ "epicId", "tasks": [ … ], "links": [ … ] }` — its live tasks with their cells, and every live link touching the Epic or one of its tasks. |
| `GET` | `/epics/{id}/dependencies` | The Epic's own prerequisites, dependents and relationships. |
| `POST` | `/components/{componentId}/epics` | Create an empty Epic at the end of the component (`title`, optional `description`). → 201 |
| `PUT` | `/epics/{id}` | Replace `title` and `description` — an omitted description is cleared. |
| `PUT` | `/components/{componentId}/epics/order` | Reorder. Body `{ "epicIds": [ … ] }` listing **every** live Epic of the component exactly once. → 204 |
| `PATCH` | `/epics/{id}/positions` | Move several of its tasks at once. Body `{ "positions": [{ "taskId", "canvasX", "canvasY" }] }`; every task must be in this Epic and appear once. → 204 |
| `DELETE` | `/epics/{id}` | Soft-delete the Epic **and every live task in it**. → 204 |

An Epic's response is `id`, `projectComponentId`, `number`, `code`, `title`, `description`, `epicOrdering`, the derived `status` and `isFinished` (§4), `statusCounts` (`{ notStarted, underway, completed, cancelled }`), `createdAt` and `updatedAt` — **not its tasks**. The component's task collection already returns every task with its own `epicId`, so fill the Epics by matching on that.

`title` is required, max **100** characters. An Epic cannot be moved to another component, and membership is never changed from this side — it is always changed from the task, via `PATCH /tasks/{id}`.

> **Deleting an Epic deletes its tasks.** Move any task worth keeping out first.

### Links — `/links`

Precedence and relationship links between tasks and Epics. A link has no `GET` of its own; it is read through the canvas and dependency endpoints of its ends.

| Method | Route | Purpose |
|---|---|---|
| `POST` | `/links` | Create. → 201 (no `Location` header) |
| `DELETE` | `/links/{id}` | Remove for good — links are **hard-deleted**. → 204 |

```json
{ "kind": 0, "fromTaskId": 230, "toEpicId": 6 }
```

The body is `kind` plus **exactly one** of `fromTaskId` / `fromEpicId` and exactly one of `toTaskId` / `toEpicId`. For a precedence, `from` must be done before `to`. Both ends must exist and be live (`404` otherwise) and be in the **same project**, though they may be in different components. A `400` for a self link, a task linked to its own Epic, a duplicate, or a precedence that would create a **dependency cycle**.

A created link, and each link in a canvas, is `{ id, kind, from, to, createdAt }`, each end resolved as `isEpic`, `taskId`, `epicId`, `epicCode`, `componentId`, `code`, `title`, `status` (plus `statusCounts` for an Epic end).

A dependencies response is `{ prerequisites, dependents, relationships }`, each a list of `{ link, other, viaEpic }` where `other` is the far end. A task's lists include its Epic's links, marked `viaEpic: true`.

---

## 7. Status codes and errors

| Code | Meaning |
|---|---|
| `200` | Success with a body |
| `201` | Created; the created entity is returned |
| `204` | Success, no content (deletes, reorders) |
| `400` | Validation error |
| `404` | The entity — or a referenced parent, e.g. the component in the path — doesn't exist or is soft-deleted |
| `409` | A duplicate component abbreviation, or deleting a colour or label still in use without `?force=true` |
| `500` | Server error |

Every non-success response uses the same shape, **an array of messages**:

```json
{ "errors": ["Task Title is required.", "Task Ordering cannot be negative."] }
```

Validation failures are aggregated, so one response can list several problems at once. On a batch create, failures are aggregated across the whole batch.

### Soft deletes

Projects, components, Epics and tasks are **soft-deleted** — a `deletedAt` timestamp is stamped and the row stays. They're excluded from reads by default; pass `?includeDeleted=true` to see them. Links, colours and labels are removed outright.

---

## 8. Adding a task: the workflow to follow

1. **Pick the component** from the table in §3 — no lookup call; that table is the authoritative list. Use **General (11)** if nothing fits. If you're unsure which component is right, **ask** — a task in the wrong component gets the wrong code, and codes are never reissued.
2. **Write the task.** A short `title` (≤ 200 chars) and a `description` carrying the real content. Existing tasks use Markdown-ish headed sections, and matching that is worth doing:

   ```
   # Overview
   One or two sentences on what this is and why.

   # Detail
   * the specifics
   * bullet by bullet
   ```

   Some older tasks instead use `Current Functionality` / `Proposed Functionality` headings for changes to existing behaviour — either is fine.
3. **Set `priority` deliberately** if you have an opinion; otherwise omit it and let it default to Medium.
4. **Set `type`** when the task isn't a Feature — `1` for a bug, `2` for a technical refactor or tidy-up, and so on (§4). Omit it for features.
5. **Pick the Epic.** If one of the component's named Epics in §3 plainly covers the work, confirm it with `GET /components/{componentId}/epics` and send its `epicId`. Otherwise omit `epicId` and the task lands in Unsorted, with no lookup needed. Don't create a new Epic without asking.
6. **`POST /components/{componentId}/tasks`** for one, **`POST /tasks`** with a JSON array for several. Both honour `epicId`.
7. **Report the returned `taskCode`** (e.g. `G-133`) back to the user — that's the handle they'll use to refer to the task.

8. **Link the dependencies.** Where one task must be done before another, create a precedence link with `POST /links` (`kind: 0`, §6 Links), whichever components they are in. Link direct dependencies only: if A comes before B and B before C, A to C is already implied.

**A dependency takes precedence over a reference.** Where a precedence link joins two tasks, don't also record the same pair as a relationship link (`kind: 1`), a "Depends on" section or a mention in either description.

Leave colours, labels and canvas cells alone unless asked.

### Finishing a task

When the work on a task is done, always update its description before closing it:

1. **Correct anything the work proved wrong.** Where the implementation differs from what the description says (a number, a rule, a file, an approach), fix the description so it states what was built.
2. **Add an `# Implementation Notes` section at the end** with what someone picking the work up later needs to know: decisions made during the work, values chosen that the description left open, limits or quirks, and anything that has to be done by hand (a database seed, a migration to apply).
3. **Send it with `PUT /tasks/{id}`**, carrying every mutable field back from a fresh `GET /tasks/{id}` (§6), then set the status with `PATCH /tasks/{id}` if asked to.

### Things not to do

- Don't put a parent id in the query string. The owning project or component goes in the path; query parameters are filters only.
- Don't invent or send `taskNumber` / `taskCode` — the server assigns them.
- Don't use `PUT /tasks/{id}` to change one field; `PATCH /tasks/{id}` can't accidentally blank the rest of the task, and `PUT` silently clears the colour and labels if you leave them out.
- Don't create a new component to hold a task without asking. An abbreviation is unique within the project, can never be reused once taken (even after the component is deleted), and prefixes every task code in the component — that's not a reversible decision to take unilaterally.
- Don't create a new Epic without asking either. Putting tasks into an *existing* Epic that clearly fits is fine and reversible; inventing the organising scheme is not your call.
- Don't delete an Epic to tidy up — it takes its tasks with it.
- Don't re-create a task that failed validation without fixing the reported error; the `errors` array says exactly what was wrong.
