# Film OS

An open film-production ontology platform: one canonical model of a production (ideas, story events, scenes, versions,
and later shots, schedules and budgets) that native apps and external tools both read and write.
See `Film_OS_Master_Specification_v0.2.md` for the full spec and `docs/ROADMAP.md` for phases.

## Layout
- `backend/`: .NET 9 modular monolith (`FilmOS.Ontology` kernel, `Narrative`, `Integrations` (Fountain), `Infrastructure` (EF Core + PostgreSQL), `Application`, `Api`) plus tests
- `backend/src/FilmOS.Production`: production entities (drafts, shots, cuts, resources, schedules, budgets, takes, media, post)
- `apps/`: nine Vite + React apps sharing one dark design system and one API

| App | Port | Dev script |
|---|---|---|
| Narrative Composer (flagship) | 3000 | `npm run dev:composer` |
| Ontology Studio | 3001 | `npm run dev:studio` |
| Screenwriter | 3002 | `npm run dev:writer` |
| PreCut | 3003 | `npm run dev:precut` |
| Director's Studio | 3004 | `npm run dev:director` |
| Production Planner | 3005 | `npm run dev:planner` |
| Budget Manager | 3006 | `npm run dev:budget` |
| Set Operations | 3007 | `npm run dev:set` |
| Post Studio | 3008 | `npm run dev:post` |

- `packages/ontology-sdk`: typed TS client; `packages/design-system`: shared UI
- `fixtures/`: synthetic Fountain scripts; `docs/`: ADRs, glossary, Fountain support; `infra/`: Docker Compose

## Run locally
Prerequisites: .NET SDK 9, Node 22+, Docker.

```sh
npm install
npm run dev              # everything: PostgreSQL (Docker), API and all nine apps in one terminal; Ctrl+C stops it all
                         #   npm run dev -- planner budget   only some apps (plus database and API)
                         #   npm run dev -- --no-api         apps only
```

Or start the pieces one at a time:

```sh
npm run db:up            # PostgreSQL 17 in Docker
npm run api              # http://localhost:5080 (auto-migrates in Development; OpenAPI at /openapi/v1.json)
npm run dev:composer     # http://localhost:3000
npm run dev:studio       # http://localhost:3001 (other apps: see the table above)
npm run seed:demo        # optional: "The Last Frame" narrative demo; sign in as "Demo Director"
npm run seed:production  # optional: "Salt and Static", a full fictional production across every app
                         # sign in as "Priya Raman" (owner) or "Demo Director" (editor); add --force for another copy
```

Authentication is a development stand-in (`X-FilmOS-User` header, ADR-0005). Do not expose it publicly.

## Tests
```sh
npm run test:backend     # unit + property tests, then API acceptance tests on Testcontainers PostgreSQL (needs Docker)
npm run typecheck && npm run build
```
