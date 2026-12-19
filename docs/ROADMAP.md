# Film OS — Implementation Roadmap

Derived from `Film_OS_Master_Specification_v0.2.md` (chapters 30 and 40; chapter 40 takes precedence).
Phases are ordered **gates**, not dates. A phase is complete only when its exit gate is demonstrated
with tests, permission behaviour, error states and an accessible alternative (spec §27 release policy).

Legend: ✅ done · 🟡 in progress · ⬜ not started

---

## Phase 0 — Foundation and vocabulary
| Item | Status |
|---|---|
| Monorepo layout (`backend/`, `apps/`, `packages/`, `fixtures/`, `docs/`, `infra/`, `scripts/`) | ✅ |
| ADRs: PostgreSQL-first, stable IDs, object registry for cross-project integrity, versioning, dev auth, source authority | ✅ |
| Ontology glossary (`docs/ontology-glossary.md`) | ✅ |
| Synthetic fixtures: *The Last Frame* (spec §32) plus a nonlinear example | ✅ |
| Docker Compose: PostgreSQL + API (+ MinIO for later object storage) | ✅ |
| CI workflow: backend build + tests, frontend type check + build | ✅ |
| User interviews (8–12 filmmakers) | ⬜ *(human task)* |

**Exit gate:** you can walk through the external-only target workflow on paper; the dev stack starts with one command.

## Phase 1 — Ontology engine plus Narrative Composer core ✅ *(exit gate met by automated test; UX polish remaining)*
**Open platform track (backend)**
| Item | Spec | Status |
|---|---|---|
| Project, membership, roles (Owner/Editor/Viewer); 404 for non-members | FR-01, INT-09 | ✅ |
| Object registry (`ontology_objects`) and composite FKs, so links cannot cross projects at the DB level | §16 | ✅ |
| Idea (private/project visibility), StoryEvent (fuzzy interval), Scene, Character, Sequence | §14, FR-02 | ✅ |
| Typed relation registry with endpoint validation (DEPICTS, FEATURES, PRECEDES, CAUSES, …) | §16, FR-03 | ✅ |
| PRECEDES acyclicity (reverse-path check, non-strict escape hatch) | §6 | ✅ |
| NarrativeVersion and NarrativeItem with fractional order keys; branch copies placements | §6, FR-04/05 | ✅ |
| Optimistic concurrency (`expectedVersion` → 409), idempotency keys | §17, §24 | ✅ |
| Audit log plus transactional outbox in the same transaction; background outbox dispatcher | §18 | ✅ |
| Fountain parser and writer (supported subset documented) | §10, §37 | ✅ |
| Import pipeline: SourceArtifact vault → normalize → identity reconciliation → commit | §35–36 | ✅ |
| Duplicate-safe reimport (same hash → no-op; same content → no events) | INT-05 | ✅ |
| Portable identity manifest plus inline `[[filmos:…]]` markers | §36 | ✅ |
| Ambiguous matches → ReconciliationCase, never silent merge | INT-10 | ✅ |
| Provenance endpoint (hash, source revision, mapping/parser version) | INT-04 | ✅ |
| Bounded BFS impact analysis (kernel plus preview endpoint) | §18, FR-13 | ✅ *(engine)* |
| Project JSON export (portable narrative JSON) | §34 | ✅ |

**Native product track (frontend)**
| Item | Status |
|---|---|
| Narrative Composer: inbox / quick capture (shortcut) | ✅ |
| Structure view: keyboard-accessible reorder (list-equivalent of every drag) | ✅ |
| Chronology view (story events, precedes) separate from audience order | ✅ |
| Canvas view (React Flow; shared/personal layout; typed links via a registry-filtered picker) | ✅ *(basic)* |
| Inspector pane (fields, links, provenance, history, inline edit) | ✅ |
| Branch / compare narrative versions | ✅ |
| Fountain import / export UI with reconciliation review | ✅ |
| Undo for draft edits; command palette | ⬜ |
| Screen-reader announcements for reorder; WCAG audit | 🟡 *(announcements done; audit not run)* |
| Frontend component and e2e tests (Playwright) | ⬜ |

**Exit gate (spec §40 stage 1):** import an external Fountain script, rearrange the narrative, export it,
reimport it, and lose no supported meaning (scene IDs retained, no duplicates).

## Phase 2 — Screenwriter plus revision reconciliation; minimal Ontology Studio ✅ *(first cut)*
| Item | Status |
|---|---|
| **Screenwriter** (port 3002): typed-block editor (Enter/Tab block flow), private-by-default drafts with autosave and conflict detection, share toggle, read view, Fountain download with identity markers | ✅ |
| Publish a draft as an immutable screenplay revision with colour label and change summary (new / modified / moved / retired); scene IDs survive edits and reordering | ✅ |
| Published revisions feed revision-impact preview, breakdown page counts and every downstream product | ✅ |
| **Master Ontology Studio**: overview, object explorer (now including Shot, Requirement, Resource, Take, MediaAsset), relationship explorer, impact laboratory with a *production impact* table, integration center, audit | ✅ |
| Rich-text (ProseMirror) editing, inline comments, revision page locking (A-pages) | ⬜ |
| Publication entity for connected productions (INT-06 full) | ⬜ |

## Phase 3 — PreCut plus Director's Studio ✅ *(first cut)*
| Item | Status |
|---|---|
| **Director's Studio** (port 3004): shot lists per scene (size / angle / movement / lens / setup time), reorder, storyboard frames (caption, duration, optional image URL), coverage overview, shot-list CSV | ✅ |
| Shot entity with COVERED_BY from scene; shot status flows from planned → shot when takes are logged | ✅ |
| **PreCut** (port 3003): sequences built from a narrative version, 8 tracks (picture, inserts, dialogue, music, effects, atmosphere, markers, emotion), preview monitor with storyboard frames, drag/trim/split/ripple with keyboard equivalents | ✅ |
| Duplicate a cut, compare two cuts (order and runtime), lock a cut | ✅ |
| OTIO export with a fidelity report | ✅ |
| Rational-time timeline package shared with Post; audio preview | ⬜ |

## Phase 4 — Production Planner plus Budget Manager ✅ *(first cut)*
| Item | Status |
|---|---|
| **Production Planner** (port 3005): breakdown with system suggestions (cast, location) that are never auto-approved; department requirements; resources with restricted contact/rate fields; availability | ✅ |
| Stripboard (drag strips between days, unscheduled pool, cast index), deterministic validation: overload, long days, company moves, double-booking, unavailable/tentative resources, night exteriors before dark, retired scenes; overnight days supported | ✅ |
| Lock a baseline, branch alternatives; call sheets issued as immutable, contact-free revisions | ✅ |
| **Budget Manager** (port 3006): top sheet (ATL/BTL, contingency), detail lines (qty × rate × fringe + adjustments; unknown rates stay unknown), approval only when complete, commitments and actuals, forecast, scenarios with overrides and comparison, derive day-lines from the schedule, CSV export | ✅ |
| CSV mapping wizard for external schedules/budgets; authority registry; currency conversion | ⬜ |

## Phase 5 — Master Studio governance plus connector SDK
- Scoped outbound writes, conformance suite, published TS/C# SDKs, workflow builder, field-level permissions.
- CP-SAT scheduling once the duration and availability data are reliable.
- **Gate:** an approved cross-system action with a verified outcome and recovery from partial failure.

## Phase 6 — Set Operations plus Post Studio ✅ *(first cut)*
| Item | Status |
|---|---|
| **Set Operations** (port 3007): today's strips with status, take logging (auto-numbered per shot and camera, camera/sound rolls), take log, continuity notes by category, daily production report with variances (late call, overtime, partial scenes), progress against the locked schedule | ✅ |
| **Post Studio** (port 3008): media registry (references and checksums only), manifest ingest that links clips to takes by slate/take/camera, proxies, review notes on cuts and assets, post tasks board, deliverables, rights with expiry alerts, scene trace | ✅ |
| Gate: production records trace script → shot → take → media → editorial placement (`GET /scenes/{id}/trace`, Post Studio *trace*) | ✅ |
| Frame-accurate review player, ALE/EDL ingest, offline sync for set devices | ⬜ |

## Demo data
- `npm run seed:demo`: *The Last Frame* (spec §32), narrative objects only.
- `npm run seed:production`: ***Salt and Static***, a complete fictional short-film production that drives every product
  through the public API (about 1,300 calls): an original 22-scene Fountain screenplay (`fixtures/fountain/salt-and-static.fountain`, CC0) plus
  a Blue revision, chronology and two narrative versions, 75 shots with storyboards, 61 resources with availability conflicts, 123 requirements,
  a 7-day locked schedule with an alternative branch, issued and reissued call sheets, ~300 takes, continuity notes and daily reports,
  a ~$385K approved budget with commitments, actuals and two scenarios, three PreCut cuts, ~200 media assets, review notes, post tasks,
  deliverables and rights records. All people, companies and places are invented.

---

## Priority order of products
1. **Ontology Engine** (backend). Everything depends on it.
2. **Narrative Composer**, the flagship and the MVP boundary (§30).
3. **Fountain adapter**, the external round trip (the first proof of the platform).
4. **Minimal Master Ontology Studio**, which validates external-only adoption.
5. Screenwriter → PreCut → Director's Studio → Production Planner → Budget Manager → Set Ops → Post Studio.

## Deliberate deviations from the spec (revisit later)
- **npm workspaces** instead of pnpm: pnpm is not installed locally, and switching later costs little.
- **Dev header authentication** (`X-FilmOS-User`) stands in for OIDC until pilots (ADR-0005).
- Source artifacts are stored in PostgreSQL `bytea` (size-capped) until object storage is needed (ADR-0006).
- The story-world chronology is scoped per project, not per "story version", in Phase 1.
- **Typed-block textarea editor** in Screenwriter instead of Tiptap/ProseMirror for the first cut: fewer dependencies, same block model on the wire.
- **Vite + React SPAs** instead of Next.js: there's no SSR need for authenticated tool UIs, and dev loops are faster. Revisit if public pages are needed.
