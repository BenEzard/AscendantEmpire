# Project Task Management (Planner API)

Work on Ascendant Empire is tracked in a separate application, **Planner**
(`P:\Development\Planner`), which exposes a REST API. This document explains how to add
and manage Ascendant Empire tasks through that API.

Planner is a .NET solution with a React frontend. It is **not** part of this repository —
this document only describes how to talk to it.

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

Both bases reach **one database**, so either is safe to write through, and which ones are
listening depends on how Planner was launched. **Use `https://localhost:7207` and don't test it
first** — the value of a probe is one HTTP call's worth of certainty about something that is
almost always true. If a call fails to connect, *then* try `http://localhost:5273/api`, and if
that fails too, say the API isn't reachable.

The dev certificate is self-signed, so certificate validation has to be skipped:

- **Git Bash / curl:** add `-k`
- **PowerShell:** call `curl.exe` explicitly (bare `curl` is an alias for
  `Invoke-WebRequest`, and Windows PowerShell 5.1 has no `-SkipCertificateCheck`)

Planner can be started from `P:\Development\Planner` with
`dotnet run --project Planner.Api --launch-profile https`. **Do not start it without being
asked** — assume it is running, and say so if it isn't.

---

## 2. The data model

```
Project  (Ascendant Empire, id 4)
  └── ProjectComponent   (Battle Map, Combat Mechanics, …)   ← has an abbreviation, e.g. "BM"
        ├── TaskGroup    (an optional named box inside the component, e.g. "Intelligence and Sightings")
        └── Task         (the unit of work, e.g. "BM-3")     ← what you normally create
                          ↳ may sit inside one TaskGroup of the same component, or loose
```

The important consequence: **a task is created against a Component, never against the
Project.** The owning component is part of the URL, so you must resolve the right component
id first.

A **TaskGroup** is a named box a component uses to arrange its own tasks — a group and the
tasks in it always belong to the same component, and a task is in at most one group. Groups
are optional; a task with `taskGroupId: null` is simply loose in the component's well.

### How the routes are shaped

The hierarchy above is the URL shape, and it decides where each route lives:

- A **collection** that only exists inside a parent hangs off that parent —
  `/projects/{projectId}/components`, `/components/{componentId}/tasks`,
  `/components/{componentId}/task-groups`.
- An **individual item** has an id that is unique on its own, so it is addressed flat —
  `/components/{id}`, `/tasks/{id}`, `/task-groups/{id}`.
- The one exception is the **batch create**, `POST /tasks`: a single atomic batch may span
  several components, so there is no one parent to nest it under.

A parent id never appears as a query parameter. Query parameters are only ever filters that
narrow a collection (`includeDeleted`, `statuses`, `search`, …).

### Collection responses are wrapped

Every collection comes back as an object with one named array, not a bare JSON array:

| Endpoint | Shape |
|---|---|
| `GET /projects` | `{ "projects": [ … ] }` |
| `GET /projects/{projectId}/components` | `{ "components": [ … ] }` |
| `GET /components/{componentId}/tasks`, `POST /tasks` | `{ "tasks": [ … ] }` |
| `GET /components/{componentId}/task-groups` | `{ "taskGroups": [ … ] }` |
| `GET /projects/{projectId}/task-status-counts` | `{ "counts": [ … ] }` |

Single-item responses (`GET /tasks/{id}`, `POST /components/{componentId}/tasks`, …) are the
bare entity, unwrapped. An empty collection is a `200` with an empty array, never a `404`.

### Task codes and numbering

Every task gets a human-readable code of the form `<component abbreviation>-<number>`,
e.g. `BM-3`.

- The number is **per-component** and **server-assigned** — never send it yourself.
- Numbers are **never reused**. Deleting or cancelling a task retires its number.
- The code is composed from the component's *current* abbreviation at read time, so
  renaming an abbreviation re-labels every task in that component immediately.
- Moving a task to a different component re-keys it against the destination's counter.

---

## 3. Ascendant Empire components

Project id **4**. The ids below are the live ones, last confirmed against
`GET /projects/4/components` on **2026-11-21**. Components are added rarely and never renumbered,
so **treat this table as authoritative and post straight to it** rather than listing the
components first. A `404` from a component route is the signal that it has gone stale; re-list
then.

| Component id | Name | Abbreviation | Task groups (`taskGroupId`: title) |
|---|---|---|---|
| 5 | Battle Map | `BM` | none |
| 6 | Combat Mechanics | `COMM` | none |
| 7 | City Development | `CD` | none |
| 8 | Campaign Map | `CM` | 3: Unit Support and Regeneration · 4: Map Resources · 6: Implement Rivers · 8: Tile Ownership · 19: Spotting and Concealment |
| 9 | Diplomacy | `D` | none |
| 10 | Entity Setup | `ES` | none |
| 22 | Forces | `F` | 1: Intelligence and Sightings · 2: End of Dev Tidy-Up · 12: Force carrying MapResources |
| 11 | General | `G` | 10: Accessibility (WCAG 2.2 AA) |
| 12 | Game Mechanism | `GM` | none |
| 13 | Game Setup | `GS` | none |
| 14 | Map Editor | `ME` | 5: Map Resources |
| 23 | MatchMaker | `MM` | none |
| 15 | Resource System | `RS` | 9: Code Cleanup · 11: Asset Bank refactor |
| 24 | System | `S` | none |
| 16 | Technology | `T` | none |
| 17 | Unit Design | `UD` | none |

Group ids are global, not per-component, which is why they are addressed flat at
`/task-groups/{id}`. Groups are the one part of this table that moves, so a task destined for a
group is the one case worth a `GET /components/{componentId}/task-groups` first; a task going in
loose needs no lookup at all.

Use **General (11)** when a task doesn't clearly belong to a specific component
(cross-cutting refactors, tidy-ups, infrastructure).

> Component **22, Forces (`F`), was abbreviated `TM`** when it was called Troop Management.
> Because a task code is composed from the component's *current* abbreviation at read time,
> the `TM-n` codes that appear in older commit messages and documents now read `F-n` and refer
> to the same tasks.

---

## 4. Enumerations

All three are sent and returned as **integers**, not strings.

### `status` — `ProjectTaskStatus`

| Value | Meaning |
|---|---|
| `0` | Not Started |
| `1` | Underway |
| `2` | Completed |
| `3` | Cancelled |

Omitted on create → `0` (Not Started).

### `priority` — `TaskPriority`

| Value | Meaning |
|---|---|
| `0` | Low |
| `1` | Medium |
| `2` | High |

Omitted or `null` on create → **`1` (Medium)**, deliberately *not* the enum's zero
member.

### `createdWithin` — `TaskCreatedDateRange`

A **read filter only**; it is never stored on a task.

| Value | Meaning |
|---|---|
| `0` | All Time — no narrowing by age. The resting state. |
| `1` | Today — created at or after local midnight this morning. |
| `2` | Yesterday — created during the local day before today, and no later. |
| `3` | Last 30 Days — today plus the 29 days before it. |

Unlike `statuses` and `priorities` this is a **single** value, not a repeated parameter: the
windows nest inside one another, so asking for several could only ever mean the widest one.
Windows are whole **local** days on the server, not rolling 24-hour spans. Omitting the
parameter binds to `0`, which is why All Time is the zero member.

### `colour`

An optional highlight colour: a full `"#rrggbb"` hex string (e.g. `"#1d4ed8"`), or `null`
for no colour. Unlike priority, `null` is a **real value** here — passing it clears the
colour. Anything that isn't a full six-digit hex string is a `400`.

---

## 5. Adding a task

### Single task

`POST /components/{componentId}/tasks` → **201 Created**, returning the created task
including its new `id`, `taskNumber` and `taskCode`, with its URL (`/tasks/{id}`) in the
`Location` header.

The owning component comes from the path, so the body carries **only the task's own
fields** — there is no `projectComponentId` in it.

```bash
curl -k -X POST https://localhost:7207/components/11/tasks \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Attach permissions to a User",
    "description": "# Overview\nCreate permissions that can be attached to a user account.\n\n# Detail\n* create a game\n* join a game",
    "taskOrdering": 0,
    "status": 0,
    "priority": 1,
    "colour": null
  }'
```

#### Request fields

| Field | Required | Notes |
|---|---|---|
| `title` | **yes** | Non-empty, **max 200 characters**. |
| `description` | no | Omitted, `null`, empty and whitespace-only are all treated alike and stored as `null`. Otherwise stored exactly as sent — **not trimmed**, because leading whitespace is meaningful in Markdown. No length cap; multi-line and Markdown-style content is normal and expected. |
| `taskOrdering` | no | Manual ordering within the component. Must be `>= 0`. Defaults to `0`. |
| `taskGroupId` | no | Put the new task straight into a group. An unknown or soft-deleted group is a `404`; a live group belonging to a **different component** is a `400`. `null` (the default) creates it loose. The task is appended to the end of the group. **Ignored by the batch create** — see below. |
| `status` | no | Defaults to `0` (Not Started). |
| `priority` | no | Defaults to `1` (Medium). |
| `colour` | no | `"#rrggbb"` or `null`. |

A component id that doesn't resolve to a live component is a `404`.

Do **not** send `id`, `taskNumber`, `taskCode`, `createdAt`, `updatedAt` or `completedAt`
on create — they are all server-assigned.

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
  "taskGroupId": null,
  "taskGroupOrderNumber": 0,
  "status": 0,
  "priority": 1,
  "colour": null,
  "createdAt": "2026-07-28T08:52:39.6704978+00:00",
  "updatedAt": "2026-07-28T08:52:39.6704978+00:00",
  "completedAt": null
}
```

### Many tasks at once

`POST /tasks` → **201 Created**, returning the created tasks (with their new ids) as
`{ "tasks": [ … ] }`. No `Location` header, since a `201` can only point at one resource.

The body is a **JSON array**, and the array is what distinguishes this from the single
create. Because a batch may span several components, each item carries its **own
`projectComponentId`** — that is also why it is posted to the flat collection rather than
nested under a component. The insert is **atomic and all-or-nothing** — one bad item fails
the whole batch. Maximum **500** tasks per batch.

```bash
curl -k -X POST https://localhost:7207/tasks \
  -H "Content-Type: application/json" \
  -d '[
    { "projectComponentId": 5,  "title": "Fog of war on the battle map", "description": "…", "priority": 2 },
    { "projectComponentId": 14, "title": "Undo/redo in the map editor",  "description": "…" },
    { "projectComponentId": 5,  "title": "Unit stacking rules",          "description": "…" }
  ]'
```

Each component's numbers are claimed as one contiguous block, so codes never interleave, and
tasks are numbered in the order they were listed.

**Prefer the batch whenever adding more than one task** — it is one round-trip and one
transaction.

> **The batch ignores `taskGroupId`.** The field is accepted on the way in (the item shape
> otherwise matches the single create) but the handler does not copy it onto the created rows,
> so every task in a batch is created loose, silently. To put a batch into a group, create them
> and then follow up with one `PATCH /tasks/{id}` per task.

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

A single project is its own resource with its own URL, so `GET /projects` takes no `id`
filter.

### Components — `/components`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects/{projectId}/components` | A project's components, as `{ "components": [ … ] }`. Optional `&includeDeleted=true`. |
| `GET` | `/components/{id}` | One component. Optional `?includeDeleted=true`. |
| `POST` | `/projects/{projectId}/components` | Create (`name`, `abbreviation`, `componentOrdering`) under that project. → 201 |
| `PUT` | `/components/{id}` | Full replacement (`name`, `abbreviation`, `componentOrdering`). Cannot move between projects. |
| `DELETE` | `/components/{id}` | Soft-delete. → 204 |

The create body carries no `projectId`: the owning project is the path, so a body cannot name
a different parent to the URL it was posted to.

`abbreviation` is **required**, **uppercase letters and digits only**, and **unique within its
project** — two different projects may each have a component abbreviated `API`, but one project
may not have two. The uniqueness is DB-enforced across **every** row, soft-deleted ones
included, so a deleted component's abbreviation cannot be reused in the same project. A clash
is a `409`. Renaming an abbreviation **re-labels every task in the component immediately**,
since codes are composed at read time.

### Project settings — `/projects/{projectId}/settings`

The defaults a project's board opens with in the Planner UI — its saved filter state. **Nothing
in the task workflow needs these**; they are listed for completeness. A project has at most one
set, so they are addressed as a singleton under the project rather than as a collection.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/projects/{projectId}/settings` | The project's settings. A project that has never saved any gets the built-in defaults with `isSaved: false` — a `200`, not a `404`. A `404` means the *project* doesn't exist. |
| `PUT` | `/projects/{projectId}/settings` | Upsert. `201` on the first save (with a `Location` header), `200` thereafter. Returns the saved settings either way. |
| `DELETE` | `/projects/{projectId}/settings` | Discard the saved settings, so the project falls back to the defaults. → 204 |

The body mirrors the task filters: `filterStatuses`, `filterPriorities`, `filterColours`,
`filterNoColour`, `filterCreatedWithin`, `filterSearchTitle`, `filterSearchDescription`, plus
`filterShowEmptyComponents` and `filterApplyOtherFilters`.

### Tasks — `/tasks`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/components/{componentId}/tasks` | A component's tasks, as `{ "tasks": [ … ] }`. See the filter table below. |
| `GET` | `/projects/{projectId}/task-status-counts` | Per-status counts across the whole project, as `{ "counts": [ … ] }`. Statuses with no tasks are absent rather than zero, and the counts ignore the list endpoint's filters. It hangs off the project because the project is what it summarises. |
| `GET` | `/tasks/{id}` | One task. Optional `?includeDeleted=true`. |
| `POST` | `/components/{componentId}/tasks` | Create one under that component. → 201 |
| `POST` | `/tasks` | Create many, atomically, from a JSON array. → 201 |
| `PUT` | `/tasks/{id}` | Full replacement — see below. |
| `PATCH` | `/tasks/{id}` | Partial update of status, priority, colour and/or group membership — see below. |
| `DELETE` | `/tasks/{id}` | Soft-delete (stamps `deletedAt`; the row survives). → 204 |

#### `GET /components/{componentId}/tasks` filters

All of them **AND** together, and all are optional. They narrow the collection; the component
itself is the path, not a filter.

| Parameter | Form | Notes |
|---|---|---|
| `includeDeleted` | `bool` | Default false. |
| `statuses` | repeated | `&statuses=0&statuses=1`. Omitted or empty means every status. |
| `priorities` | repeated | `&priorities=2&priorities=0`. Omitted or empty means every priority. |
| `search` | string | Case-insensitive `like '%term%'`. Empty or whitespace means "no search". **Max 500 characters.** |
| `searchTitle` | `bool` | Default **true**. Whether `search` looks at the title. Ignored with no term. |
| `searchDescription` | `bool` | Default **true**. Whether `search` looks at the description. Setting both this and `searchTitle` to false leaves the term nowhere to match and returns an empty collection. |
| `createdWithin` | single int | `TaskCreatedDateRange` — see §4. Omitted means `0` (All Time). |
| `colours` | repeated | `"#rrggbb"`, matched case-insensitively. **The `#` must be percent-encoded** as `%23`, or everything after it is read as the URL fragment: `&colours=%23ef4444`. |
| `noColour` | `bool` | Default false. Alone it narrows to *only* uncoloured tasks; alongside `colours` it widens to "one of those colours, or none". A separate parameter because null can't be an element of `colours`. |

An unrecognised status, priority or creation-date value is a `400`, not an empty list. So is a
malformed colour or an over-long search term.

#### `PUT /tasks/{id}` is a **full replacement**

Send the complete intended state, not just the changed fields — anything omitted is
overwritten with its default. Body: `projectComponentId`, `title`, `description`,
`taskOrdering`, `status`, `priority`, `colour`, `completedAt`.

There is deliberately **no `taskGroupId`** in that list: this endpoint cannot change group
membership, and does not blank it either. Use `PATCH /tasks/{id}`.

Supplying a **different** `projectComponentId` **moves the task to that component** and
re-keys its code — and, as a side effect, **ungroups it**, since its old group belongs to the
component it just left.

For anything short of a full replacement, use the patch below.

#### `PATCH /tasks/{id}` for a partial update

```json
{ "status": 1 }
{ "priority": 2 }
{ "colour": "#1d4ed8" }
{ "colour": null }
{ "taskGroupId": 5, "taskGroupOrderNumber": 0 }
```

Only the properties **actually present in the JSON** are applied; the rest of the task is left
alone. Presence is tracked rather than inferred from null, because null is a real value for two
of these fields:

| Field | Notes |
|---|---|
| `status` | Omit to leave alone. An explicit `null` is a `400` — a task always has a status. Setting `2` (Completed) stamps `completedAt`; any other status clears it. |
| `priority` | Omit to leave alone. An explicit `null` is a `400`, for the same reason. |
| `colour` | Omit to leave alone, or pass **`null` to clear it**. |
| `taskGroupId` | Omit to leave group membership alone, or pass **`null` to ungroup**. The destination group must exist, be live, and **belong to the same component as the task** — that last one is a `400` rather than a `404`, since both rows exist and just don't belong together. |
| `taskGroupOrderNumber` | Zero-based position **among the other tasks** in the destination. Only read when `taskGroupId` is present. Must be `>= 0` (a negative is a `400`), and is otherwise **clamped**, so a large number simply means "put it last". |

**`title` and `description` are not patchable.** A body naming only those is a `400`,
`A patch must change at least one field.`, because neither is in the list above. Editing either
means `PUT /tasks/{id}` — read the task first and carry every mutable field back over, or the
omitted ones reset to their defaults.

An empty body (`{}`) is a `400` rather than a quiet no-op. A patch naming several fields
applies them one at a time and stops at the first failure, so it is **not atomic across
fields** — one field at a time always is.

Order numbers are maintained as a dense `0..n-1` sequence: both the destination and the group
the task left are renumbered in full, so gaps never accumulate. Ungrouping resets
`taskGroupOrderNumber` to `0`, since position is meaningless outside a group.

### Task groups — `/task-groups`

Named boxes a component uses to arrange its own tasks.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/components/{componentId}/task-groups` | A component's groups, **oldest first**, as `{ "taskGroups": [ … ] }`. Optional `&includeDeleted=true`. |
| `GET` | `/task-groups/{id}` | One group. Optional `?includeDeleted=true`. |
| `POST` | `/components/{componentId}/task-groups` | Create under that component. `title` is the only body field. → 201 |
| `PUT` | `/task-groups/{id}` | Rename. `title` is the **only** mutable field. |
| `DELETE` | `/task-groups/{id}` | Soft-delete the group. → 204 |

A group's response carries only `id`, `title`, `projectComponentId`, `createdAt` and
`updatedAt` — **not its tasks**. The component's task collection already returns every task
with its own `taskGroupId`, so fill the boxes by matching on that rather than fetching the same
rows twice.

A group cannot be moved to another component, and membership is never changed from this side —
it is always changed from the task, via `PATCH /tasks/{id}`.

**Deleting a group deletes no tasks.** Only the box goes; every task inside it is released back
into the component's well in the same operation.

#### Group membership and the other task endpoints

- `PATCH /tasks/{id}` is the only way to change membership: `taskGroupId` to a group, or `null`
  to turn it loose.
- `PUT /tasks/{id}` (full replacement) has **no `taskGroupId` field** and deliberately leaves
  membership alone — with one exception: supplying a different `projectComponentId` **moves the
  task to that component and ungroups it**, because a group belongs to one component and a
  foreign task has no place in its box.
- `POST /components/{componentId}/tasks` accepts `taskGroupId`; the batch `POST /tasks`
  silently ignores it.

---

## 7. Status codes and errors

| Code | Meaning |
|---|---|
| `200` | Success with a body |
| `201` | Created; the created entity is returned |
| `204` | Success, no content (deletes) |
| `400` | Validation error |
| `404` | The entity — or a referenced parent, e.g. the component in the path — doesn't exist or is soft-deleted |
| `409` | Uniqueness conflict — a duplicate component abbreviation. Only the component endpoints raise it. |
| `500` | Server error |

Every non-success response uses the same shape, **an array of messages**:

```json
{ "errors": ["Task Title is required.", "Task Ordering cannot be negative."] }
```

Validation failures are aggregated, so one response can list several problems at once. On
a batch create, failures are aggregated across the whole batch.

### Soft deletes

Projects, components, tasks and task groups are all **soft-deleted** — a `deletedAt`
timestamp is stamped and the row stays. They're excluded from reads by default; pass
`?includeDeleted=true` to see them.

---

## 8. Adding a task: the workflow to follow

1. **Pick the component** from the table in §3 — no lookup call; that table is the
   authoritative list. Use **General (11)** if nothing fits. If you're unsure which component is
   right, **ask** — a task in the wrong component gets the wrong code, and codes are never
   reissued.
2. **Write the task.** A short `title` (≤ 200 chars) and a `description` carrying the real
   content. Existing tasks use Markdown-ish headed sections, and matching that is worth
   doing:

   ```
   # Overview
   One or two sentences on what this is and why.

   # Detail
   * the specifics
   * bullet by bullet
   ```

   Some older tasks instead use `Current Functionality` / `Proposed Functionality`
   headings for changes to existing behaviour — either is fine.
3. **Set `priority` deliberately** if you have an opinion; otherwise omit it and let it
   default to Medium.
4. **Only if the task belongs in a group**, check §3's table for one that plainly covers the
   work and confirm it with `GET /components/{componentId}/task-groups`; the single create then
   drops the task straight into it with `taskGroupId`. A loose task needs neither. Don't create
   a new group without asking.
5. **`POST /components/{componentId}/tasks`** for one, **`POST /tasks`** with a JSON array for
   several. After a batch, one `PATCH /tasks/{id}` per task to group them, because the batch
   ignores `taskGroupId`.
6. **Report the returned `taskCode`** (e.g. `G-133`) back to the user — that's the handle
   they'll use to refer to the task.

### Things not to do

- Don't put a parent id in the query string. The owning project or component goes in the path;
  query parameters are filters only.
- Don't invent or send `taskNumber` / `taskCode` — the server assigns them.
- Don't use `PUT /tasks/{id}` to change one field; `PATCH /tasks/{id}` can't accidentally blank
  the rest of the task.
- Don't create a new component to hold a task without asking. An abbreviation is unique
  within the project, can never be reused once taken (even after the component is deleted),
  and prefixes every task code in the component — that's not a reversible decision to take
  unilaterally.
- Don't create a new task group without asking either. Putting tasks into an *existing* group
  that clearly fits is fine and reversible; inventing the organising scheme is not your call.
- Don't send `taskGroupId` to the batch create and assume it took. It is accepted and ignored.
- Don't re-create a task that failed validation without fixing the reported error; the
  `errors` array says exactly what was wrong.
