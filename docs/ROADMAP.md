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

## Phase 1 — Ontology engine plus Narrative Composer core ← *current (exit gate met by automated test; UX polish remaining)*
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

## Phase 2 — Screenwriter plus revision reconciliation; minimal Ontology Studio
- Standalone Screenwriter (Tiptap/ProseMirror typed blocks, publish immutable revisions, change summary).
- Publication entity: explicit, revision-specific publish into a connected production (INT-06 full).
- Minimal **Master Ontology Studio** (read-only): object explorer, relationship explorer (table-first), provenance, import runs, reconciliation inbox. **Status: ✅ first cut shipped**: overview, object explorer, relationship explorer (radial SVG plus table), impact laboratory, integration center and reconciliation inbox, audit.
- Script revision comparison (new / modified / moved / retired scenes).
- **Gate:** native and external scripts both participate with stable scene IDs; private drafts stay private.

## Phase 3 — PreCut plus Director's Studio
- Timeline engine package (rational time, tracks, placements, ripple/snap); slideshow preview.
- Shot entity and COVERED_BY; storyboard references.
- OTIO export proof of concept with a fidelity report.
- **Gate:** two alternate cuts of the same scenes with distinct runtimes; an external editor consumes the timeline or receives a fidelity report.

## Phase 4 — Production Planner plus Budget Manager
- Requirement / Resource / Allocation / Availability; breakdown review (AI proposals, never auto-approved).
- Manual stripboard plus deterministic overlap validation; CSV mapping wizard; authority registry.
- Budget lines (decimal money with ISO currency, where an unknown rate stays unknown), scenarios.
- **Gate:** external-only pilot (script + schedule + budget) with no native authoring licence; revision impact flags schedule requirements (INT-11).

## Phase 5 — Master Studio governance plus connector SDK
- Scoped outbound writes, conformance suite, published TS/C# SDKs, workflow builder, field-level permissions.
- CP-SAT scheduling once the duration and availability data are reliable.
- **Gate:** an approved cross-system action with a verified outcome and recovery from partial failure.

## Phase 6 — Set Operations plus Post Studio
- Takes, continuity, daily reports; media manifests, review notes, deliverables.
- **Gate:** production records trace script → shot → take → editorial source.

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
- **Vite + React SPAs** instead of Next.js: there's no SSR need for authenticated tool UIs, and dev loops are faster. Revisit if public pages are needed.
