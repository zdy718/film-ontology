# Film OS

**An ontology-backed operational platform for film production.**

Film productions break down in the gaps between disconnected tools: a writer cuts a night exterior scene in a screenplay file, the 1st AD is still scheduling a wave tank on Day 7, an issued call sheet goes stale silently, and the line producer's spreadsheet still carries a `$9,500` stage rental. **Film OS** models a production as one canonical, relational ontology in PostgreSQL—connecting creative development, external screenplay files, shot planning, stripboard scheduling, budgeting, set operations, and post-production without forcing tool lock-in.

- **Stack:** `.NET 9` modular monolith · `PostgreSQL 17` + EF Core (`Npgsql`) · `9` React 19 / TypeScript apps sharing one typed SDK & accessible design system
- **Core engineering invariants:** Database-enforced cross-project isolation via composite FKs ([ADR-0002](docs/adr/0002-stable-ids-and-object-registry.md)), conservative identity reconciliation that never auto-merges on fuzzy evidence ([ADR-0008](docs/adr/0008-fountain-identity.md)), immutable baselines with copy-on-write branching ([ADR-0003](docs/adr/0003-versioning-and-concurrency.md)), and explicit unknowns (missing rates and absent data are never coerced to zero)
- **Verification:** `36` unit & FsCheck property tests + `25` Testcontainers PostgreSQL 17 integration & scale tests (including a 150-scene / 1,500-node / 5,000-relation benchmark), strict `-warnaserror` Release build, EF Core model-drift check, and 11-workspace frontend build

---

## Architecture at a Glance

```mermaid
flowchart LR
    subgraph Clients["9 Role-Specific Web Apps + External Tools"]
        SW["Screenwriter :3002"]
        NC["Narrative Composer :3000"]
        PP["Production Planner :3005"]
        BM["Budget Manager :3006"]
        OS["Ontology Studio :3001"]
        EXT["External Fountain / OTIO Tools"]
    end

    subgraph API[".NET 9 Modular Monolith (FilmOS.Api + Application)"]
        AUTH["IProjectAuthorizer & RequestContext"]
        MATCH["SceneMatcher (4-pass identity)"]
        IMPACT["ImpactAnalyzer (bounded BFS)"]
        PROD["ScheduleService · BudgetService · ScriptService"]
        WRITER["OntologyWriter (tx + audit + outbox)"]
    end

    subgraph DB["PostgreSQL 17 (Single Source of Truth)"]
        REG["ontology_objects(project_id, id, type)"]
        TYPED["Typed Tables (scenes, shots, resources, …)"]
        RELS["relations (composite FKs to registry)"]
        OUTBOX["audit_log + outbox_messages"]
    end

    SW & NC & PP & BM & OS --> AUTH
    EXT --> MATCH
    AUTH --> MATCH & IMPACT & PROD
    MATCH & PROD --> WRITER
    IMPACT -. read-only .-> DB
    WRITER --> REG & TYPED & RELS & OUTBOX
    TYPED --> REG
    RELS --> REG
```

---

## End-to-End Operational Walkthrough

> **The Scenario:** *A writer cuts a night exterior scene (`Scene 22: EXT. OPEN WATER - NIGHT - FLASHBACK (1999)`) in the seeded production **Salt and Static** → identity reconciliation tracks the diff without breaking downstream references → `ImpactAnalyzer` surfaces the affected Day 7 strip and issued call sheet → `Production Planner` flags the locked stripboard and branches cleanly → `Budget Manager` derives the updated resource days and quantifies the exact `$10,450` delta against the approved baseline.*

You can run this entire loop live in under five minutes against real seeded production data:

```sh
npm install
npm run dev                  # starts PostgreSQL 17 (Docker), .NET API (:5080), and all 9 apps
npm run seed:production      # seeds "Salt and Static" through the public HTTP API
```

Sign in as **Priya Raman** (Owner) in any app and open **Salt and Static**.

```mermaid
sequenceDiagram
    actor Writer
    participant SW as Screenwriter / Fountain Import
    participant SM as SceneMatcher & ScriptService
    participant IA as ImpactAnalyzer (Ontology Studio)
    participant PP as Production Planner
    participant BM as Budget Manager

    Writer->>SW: Cut Scene 22 (EXT. OPEN WATER - NIGHT)
    SW->>SM: Publish draft or re-import .fountain
    SM-->>SW: Immutable ScreenplayRevision + Scene 22 marked Retired (never deleted)
    Writer->>IA: POST /actions/preview-revision-impact
    IA-->>Writer: Graph impact (Requirements, Shots, Clips) + Operational impact (Day 7, Call Sheet Rev 1)
    Writer->>PP: Open Stripboard (Locked baseline)
    PP-->>Writer: Error [retired_scene]: Day 7 still schedules Scene 22
    Writer->>PP: Branch locked schedule & remove Scene 22 strip
    Writer->>BM: Create Scenario linked to branched schedule → Derive from schedule
    BM-->>Writer: Line 3500 Bayside Marine Stage (wave tank): 1 day → 0 days (-$10,450 incl. 10% contingency)
```

### 1. Cut the Night Exterior Scene & Reconcile Identity
Film OS supports both native authoring and external tool round-tripping without forcing teams off their preferred screenwriting software:

- **Native path (`Screenwriter`, `http://localhost:3002`):** Open the draft, remove **Scene 22 (`EXT. OPEN WATER - NIGHT - FLASHBACK (1999)`)**, and click **Publish** (`POST /api/projects/{pid}/script-drafts/{id}/publish` with `expectedVersion`). `ScriptService.PublishAsync` ([ScriptService.cs](backend/src/FilmOS.Application/Production/ScriptService.cs)) creates an immutable `ScreenplayRevision` linked to its parent via `SUPERSEDES` and **retires** Scene 22 (`Status = Retired`, `ontology_objects.retired = true`) rather than cascade-deleting it—so every downstream shot, requirement, stripboard card, and VFX task retains a valid foreign key to its canonical UUIDv7.
- **External Fountain round-trip (`Ontology Studio` → Integration, `http://localhost:3001`):** Export the draft as `.fountain` (`GET /script-drafts/{id}/fountain`), delete Scene 22 in any external editor (and optionally rewrite a neighboring scene heading after stripping its `[[filmos:scene=...]]` marker), and re-import via `POST /api/projects/{pid}/screenplay-imports`. `FountainImportService` runs **`SceneMatcher.Match`** ([SceneMatcher.cs](backend/src/FilmOS.Integrations/Identity/SceneMatcher.cs)) through a strict 4-pass cascade:
  1. **Inline marker** `[[filmos:scene=<uuid>]]` → deterministic `Matched`
  2. **Companion manifest** `*.filmos.json` → deterministic `Matched`
  3. **Unique normalized SHA-256 content fingerprint** → deterministic `Matched`
  4. **Weighted contextual ranking** (`0.30` heading / `0.15` location + `0.15` character Jaccard + `0.05` prev/next neighbor headings + `0.45` token Jaccard, threshold `0.35`) → creates a human-reviewed **`ReconciliationCase`** (never auto-merges on fuzzy evidence)
  - For the cut scene absent from the incoming file, `FountainImportService` marks its `ExternalObjectBinding` as `Missing` and emits a `scene_missing_from_source` diagnostic instead of silently deleting production records.

### 2. Trace Graph & Operational Impact (`Ontology Studio` → Impact Lab, `http://localhost:3001`)
Select the newly published revision and click **Compare and preview** (`POST /api/projects/{pid}/actions/preview-revision-impact`), or simulate Scene 22's retirement directly via `POST /api/projects/{pid}/actions/preview-object-change`.

- **`ImpactAnalyzer.AnalyzeAsync`** ([ImpactAnalyzer.cs](backend/src/FilmOS.Ontology/Impact/ImpactAnalyzer.cs)) runs a read-only, bounded BFS (`maxDepth ≤ 4`, capped at `500` nodes) against `DefaultImpactRules.All` ([DefaultImpactRules.cs](backend/src/FilmOS.Ontology/Impact/DefaultImpactRules.cs)).
- Changed fields are tracked **per source object** (so a heading change on one scene never falsely escalates an unrelated scene's requirements in the same revision), and multiple paths reaching the same node at the same depth upgrade to the highest severity/confidence instead of being shadowed by first-visit order.
- The preview returns **explainable graph impact**—every impacted `Requirement` (stunt water work, rain towers, survival suits), `Shot`, `NarrativeItem`, and PreCut `Clip` (via synthetic `CLIP_USES` edges) with its `class`, `ruleId`, `confidence`, and full traversal `path`—alongside **operational impact**:
  - `schedule`: **Day 7 (`2026-12-21`)** in `"Shooting schedule" [Locked]`
  - `call_sheet`: **Day 7 call sheet rev 1** (`"Issued call sheet includes this scene; reissue may be needed."`)
  - `editorial`: PreCut clips referencing Scene 22

### 3. Resolve the Stripboard Conflict Without Mutating the Baseline (`Production Planner`, `http://localhost:3005`)
Open **Stripboard** on `"Shooting schedule"`.

- `ScheduleService.BoardAsync` ([ScheduleService.cs](backend/src/FilmOS.Application/Production/ScheduleService.cs)) evaluates deterministic schedule checks on read (retired scenes, cast unavailability, cross-unit resource double-booking, `< 10h` turnaround, night exteriors wrapping before sunset, day overloads) and immediately flags an `error`:
  > **`retired_scene`** — *Day 7: scene 22 was retired from the script but is still scheduled.*
- Because `"Shooting schedule"` is **`Locked`**, any attempt to remove the strip in place is rejected with **`409 Conflict`**.
- Click **Branch** (`POST /api/projects/{pid}/schedules/{sid}/branch`) to create a copy-on-write working schedule (e.g., `"Cut Scene 22 — No Tank"`), then remove Scene 22's strip from Day 7. The locked schedule remains intact for audit and comparison.

### 4. Derive the Budget Impact & Compare Against the Approved Baseline (`Budget Manager`, `http://localhost:3006`)
Open **Scenarios** in Budget Manager. Just like the schedule, `"Production budget"` is **`Approved`**—direct edits return `409 Conflict`.

1. Click **New scenario** (`POST /api/projects/{pid}/budgets/{bid}/scenarios`), link it to the branched schedule (`scheduleVersionId`), and run **Derive from schedule** (`POST /api/projects/{pid}/budgets/{scenarioId}/derive-from-schedule?apply=false` to inspect the proposal, then `apply=true`).
2. `BudgetService.DeriveFromScheduleAsync` ([BudgetService.cs](backend/src/FilmOS.Application/Production/BudgetService.cs)) queries `ScheduleService.ResourceDaysAsync` across the branched schedule and recalculates day-rate lines linked to a `ResourceId`:
   - **Account `3500` — `Bayside Marine Stage (wave tank)`:** drops from **`1 day` → `0 days`** (`-$9,500` subtotal, **`-$10,450`** including 10% contingency).
3. Open **Compare** (`GET /api/projects/{pid}/budgets/compare?a={baseline}&b={scenario}`) to view the exact line-by-line delta against the untouched approved baseline. Unknown rates stay `null` (never coerced to `0`), and cross-currency comparisons explicitly return `totalDelta: null` with `nonComparableReason: "currency_mismatch"`.

---

## Core Architectural Tradeoffs

Every major data-model choice is recorded in [`docs/adr/`](docs/adr/). Two decisions do the heaviest lifting in the scenario above:

### 1. Opaque UUIDv7 Identity + Composite-FK Object Registry ([ADR-0002](docs/adr/0002-stable-ids-and-object-registry.md))
- **The problem:** In film production, every human-readable identifier is unstable—scene numbers become `12A`/`12B`, headings flip from `INT.` to `EXT.`, and script files get renamed between drafts. Using natural keys corrupts every downstream link; using an untyped polymorphic `relations(source_id, target_id)` table allows dangling pointers and silent cross-project leaks.
- **The design:** Every ontology object receives an immutable **UUIDv7** and a registry row in `ontology_objects(project_id, id, object_type)`. Every typed entity table (`scenes`, `characters`, `requirements`, `shots`, `resources`, `takes`, `media_assets`, …) references it via a composite FK `(project_id, id)`, and `relations` references both endpoints via `(project_id, source_id)` and `(project_id, target_id)`.
- **What this buys:** **PostgreSQL itself rejects cross-project edges and orphaned links**—multi-tenant graph integrity does not depend solely on application-layer checks, and scenes can be retired without breaking historical takes, call sheets, or cost commitments.
- **Tradeoff & revisit trigger:** Costs one extra `INSERT` into `ontology_objects` per entity creation (handled atomically in `OntologyWriter`) and binds objects to a single project scope. Revisit when studio-wide shared catalogs (e.g., cross-project vendor or talent libraries) require an explicit sharing/permission table.

### 2. Optimistic Concurrency, Fractional Order Keys & Copy-on-Write Branches ([ADR-0003](docs/adr/0003-versioning-and-concurrency.md))
- **The problem:** Multiple departments edit concurrently, writers drag-and-drop 100+ scenes in an outline, and producers explore "what-if" cuts, schedules, and budgets while keeping approved baselines untouched. Pessimistic locks stall crews; integer sort ordinals cause `O(N)` row rewrites and lock contention on every reorder; mutating baselines in place destroys accountability.
- **The design:**
  1. **Optimistic concurrency (`version` + `expectedVersion`):** Mutable records carry a monotonically incremented `version` checked by EF Core as a concurrency token. Stale mutations return **`409 Conflict`** rather than silently overwriting a colleague's change (paired with `Idempotency-Key` deduplication on create/reorder retries and reload-vs-overwrite recovery in Screenwriter).
  2. **Base-62 fractional order keys (`OrderKeys.Between`):** Reordering a `NarrativeItem`, `StoryEvent`, or `Shot` between two neighbors updates **a single row** instead of renumbering the list. A transactional `rebalance` endpoint compacts keys only if key length grows under pathological insertions (verified via FsCheck property tests across 300 randomized insertion sequences).
  3. **Copy-on-write branching + immutable baselines:** `NarrativeVersion`, `ScheduleVersion`, and `Budget` branch by copying placements/strips/lines, while published `ScreenplayRevision` snapshots, `Locked` schedules, and `Approved` budgets remain immutable.
- **Tradeoff & revisit trigger:** Optimistic concurrency requires explicit conflict UX on the client, and copy-on-write duplicates child rows on branch (cheap at film scale: hundreds of scenes/lines, not millions). Revisit when real-time multi-cursor screenplay co-authoring requires a text CRDT.

### All Architecture Decision Records
| ADR | Decision | Key Tradeoff |
|---|---|---|
| [ADR-0001](docs/adr/0001-postgresql-first.md) | PostgreSQL as the single source of truth | Gives ACID transactions, FKs, and one backup target; revisit if bounded graph traversals (≤4 hops, 5k edges) exceed 500 ms p95 |
| [ADR-0002](docs/adr/0002-stable-ids-and-object-registry.md) | UUIDv7 + `ontology_objects` composite-FK registry | One extra insert per object in exchange for DB-enforced tenant & referential integrity |
| [ADR-0003](docs/adr/0003-versioning-and-concurrency.md) | Optimistic concurrency, base-62 order keys, CoW branches | Explicit `409` conflict handling & occasional rebalance vs. zero lock contention and immutable baselines |
| [ADR-0004](docs/adr/0004-audit-and-outbox.md) | Audit log & transactional outbox in the same DB transaction | At-least-once event dispatch (`FOR UPDATE SKIP LOCKED` + dead-letter replay) without dual-write drift; script text never enters audit/outbox |
| [ADR-0005](docs/adr/0005-dev-auth.md) | `IProjectAuthorizer` + dev header auth gated to `Development` | Cleanly separates authN from project RBAC; dev endpoints & `X-FilmOS-User` are disabled (`404`/`401`) outside `Development` |
| [ADR-0006](docs/adr/0006-source-artifact-storage.md) | Content-addressed `IArtifactStore` (Postgres or filesystem) | SHA-256 deduplication per project behind a storage abstraction ready for S3/MinIO |
| [ADR-0007](docs/adr/0007-source-authority.md) | Standalone-by-default projects with explicit provenance | Full `object_provenance` trail per import run; private ideas/versions never leak into exports, audit, or Studio |
| [ADR-0008](docs/adr/0008-fountain-identity.md) | 4-pass Fountain identity matcher (`SceneMatcher`) | Never auto-merges on fuzzy evidence; ambiguous matches become `ReconciliationCase` items |

---

## Applications & Repository Layout

| App | Port | Dev script | Operational Role |
|---|---|---|---|
| **Narrative Composer** | `3000` | `npm run dev:composer` | Ideas inbox, spatial Canvas (`@xyflow/react`), Chronology DAG, Outline Structure, Version Compare |
| **Ontology Studio** | `3001` | `npm run dev:studio` | Object Explorer (all 12 types), pan/zoom Relationship Graph, Impact Lab, Integration & Reconciliation Inbox, Audit Log |
| **Screenwriter** | `3002` | `npm run dev:writer` | Typed 11-block script editor (Courier Prime, undo/redo, dual dialogue), Read/Print view, Revision diff & publish |
| **PreCut** | `3003` | `npm run dev:precut` | Multi-track beat/animatic timeline, J/L-cut offsets, Scene/Shot/Media linking, Cut Compare, OpenTimelineIO (`.otio`) export |
| **Director's Studio** | `3004` | `npm run dev:director` | Shot list, interactive Storyboards, Coverage tracker, printable & CSV outputs |
| **Production Planner** | `3005` | `npm run dev:planner` | Script breakdown & resource allocation, Stripboard with deterministic conflict detection, revisioned Call Sheets |
| **Budget Manager** | `3006` | `npm run dev:budget` | Top sheet, traceable line items, commitments/actuals, schedule-derived Scenarios & baseline Compare |
| **Set Operations** | `3007` | `npm run dev:set` | Live shooting-day console, take logging, continuity notes with reference thumbnails, overnight-safe Daily Production Reports |
| **Post Studio** | `3008` | `npm run dev:post` | Media reference manifest ingest (never transfers camera originals), frame-accurate Review Notes, Kanban Post Tasks, Deliverables, Rights & end-to-end Scene Trace |

### Directory Structure
- `backend/`: `.NET 9` modular monolith (`FilmOS.Ontology`, `FilmOS.Narrative`, `FilmOS.Integrations`, `FilmOS.Production`, `FilmOS.Infrastructure`, `FilmOS.Application`, `FilmOS.Api`) + `FilmOS.Tests` and `FilmOS.IntegrationTests`
- `apps/`: the 9 Vite + React 19 + Tailwind v4 applications
- `packages/ontology-sdk`: typed TypeScript API client + RFC-4180 CSV/JSON export utilities
- `packages/design-system`: shared dark/light/high-contrast themes, `@media print` styles, WCAG 2.2 AA focus-trapped Drawers, arrow-key Tabs, `⌘K` Command Palette, and `Alt+1..9` navigation
- `fixtures/fountain/`: sample Fountain screenplays (including `salt-and-static.fountain`)
- `docs/`: [ADRs](docs/adr/), [Ontology Glossary](docs/ontology-glossary.md), [Fountain Support](docs/fountain-support.md), [Roadmap](docs/ROADMAP.md), and [`Film_OS_Master_Specification_v0.2.md`](Film_OS_Master_Specification_v0.2.md)
- `infra/`: `docker-compose.yml` for local PostgreSQL 17

---

## Running Locally

**Prerequisites:** `.NET SDK 9`, `Node 22+`, `Docker`.

```sh
npm install
npm run dev                         # PostgreSQL (Docker) + .NET API (:5080) + all 9 Vite apps
                                    #   npm run dev -- writer studio planner budget   (subset of apps + DB + API)
                                    #   npm run dev -- --no-api                       (frontend apps only)
```

Or run components individually:

```sh
npm run db:up                       # PostgreSQL 17 via infra/docker-compose.yml
npm run api                         # http://localhost:5080 (auto-migrates in Development; OpenAPI at /openapi/v1.json)
npm run dev:studio                  # http://localhost:3001 (see app table above)
npm run seed:production             # seeds "Salt and Static" across all 9 apps (sign in as "Priya Raman")
npm run seed:demo                   # seeds "The Last Frame" narrative demo (sign in as "Demo Director")
```

> **Security note:** `X-FilmOS-User` header auth and `/api/dev/users` exist strictly for local development and are hard-disabled when `ASPNETCORE_ENVIRONMENT != Development` (verified in integration tests; see [ADR-0005](docs/adr/0005-dev-auth.md)).

---

## Testing & Verification

```sh
npm run test:backend                # 36 unit & FsCheck property tests + 25 Testcontainers PostgreSQL 17 integration & scale tests
npm run typecheck && npm run build  # TypeScript check + Vite production build across all 11 workspaces
```

CI ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) enforces:
- Strict Release build with `-warnaserror`
- EF Core pending-model-changes verification (`dotnet ef migrations has-pending-model-changes`)
- Unit, property-based (`OrderKeys`, `TemporalGraph`, `ImpactAnalyzer`, `SceneMatcher`, Fountain parser/writer), and real-PostgreSQL integration + scale tests (`150` scenes, `1,500` ontology nodes, `5,000` relations)
- NuGet/npm vulnerability checks and backend Docker image build verification
