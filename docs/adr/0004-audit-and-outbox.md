# ADR-0004: Audit and transactional outbox in the same transaction
**Status:** accepted · **Context:** spec §18, §24, §39.
**Decision:** Each command writes its object changes, an `audit_log` row and `outbox_messages` rows in one DB transaction. A hosted background service dispatches outbox rows (at-least-once). Consumers deduplicate by event ID. Events carry IDs and minimal metadata, never script text.
**Revisit when:** throughput or fan-out needs a broker.
