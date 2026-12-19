# ADR-0001: PostgreSQL is the only source of truth
**Status:** accepted · **Context:** spec §17, §22–23.
**Decision:** PostgreSQL (EF Core + Npgsql) holds all canonical records, audit and outbox. Graph and search are disposable read models built from it later.
**Alternatives:** Neo4j as the primary store; event sourcing. **Trade-off:** relational traversal is less ergonomic, but we get transactions, FKs and one backup target.
**Revisit when:** bounded traversals (depth ≤ 4, 5k links) miss the p95 target of 500 ms.
