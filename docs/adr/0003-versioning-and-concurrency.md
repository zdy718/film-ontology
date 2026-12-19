# ADR-0003: Optimistic concurrency, fractional order keys, copy-on-write branches
**Status:** accepted · **Context:** spec §17, §24.
**Decision:** Mutable records carry an integer `version` that EF checks as a concurrency token; commands send `expectedVersion`, and a mismatch returns 409. Narrative order uses base-62 fractional keys (insert between neighbours without renumbering; rebalance is a separate command). Branching a NarrativeVersion copies its placements (copy-on-write at the version level). Published screenplay revisions are immutable.
**Revisit when:** collaborative real-time editing (CRDT) arrives for screenplay text.
