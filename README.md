# Film OS

An open film-production ontology platform: one canonical model of a production (ideas, story events, scenes, versions,
and later shots, schedules and budgets) that native apps and external tools both read and write.
See `Film_OS_Master_Specification_v0.2.md` for the full spec and `docs/ROADMAP.md` for phases.

## Layout
- `backend/`: .NET 9 modular monolith (`FilmOS.Ontology` kernel, `Narrative`, `Integrations` (Fountain), `Infrastructure` (EF Core + PostgreSQL), `Application`, `Api`) plus tests
- `apps/narrative-composer`: flagship authoring app (Vite + React), port 3000
- `apps/ontology-studio`: minimal Master Ontology Studio (read-mostly), port 3001
- `packages/ontology-sdk`: typed TS client; `packages/design-system`: shared UI
- `fixtures/`: synthetic Fountain scripts; `docs/`: ADRs, glossary, Fountain support; `infra/`: Docker Compose

## Run locally
Prerequisites: .NET SDK 9, Node 22+, Docker.

```sh
npm install
npm run db:up            # PostgreSQL 17 in Docker
npm run api              # http://localhost:5080 (auto-migrates in Development; OpenAPI at /openapi/v1.json)
npm run dev:composer     # http://localhost:3000
npm run dev:studio       # http://localhost:3001
npm run seed:demo        # optional: "The Last Frame" demo project; sign in as "Demo Director"
```

Authentication is a development stand-in (`X-FilmOS-User` header, ADR-0005). Do not expose it publicly.

## Tests
```sh
npm run test:backend     # unit + property tests, then API acceptance tests on Testcontainers PostgreSQL (needs Docker)
npm run typecheck && npm run build
```
