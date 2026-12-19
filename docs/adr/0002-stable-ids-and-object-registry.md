# ADR-0002: Opaque UUID identity plus an object registry
**Status:** accepted · **Context:** spec §13, §16, §36.
**Decision:** Every ontology object gets an immutable UUIDv7 and a row in `ontology_objects(project_id, id, object_type)`. Typed tables reference it via a composite FK `(project_id, id)`. `relations` references both endpoints through `(project_id, source_id)` and `(project_id, target_id)`, so **the database itself rejects cross-project links**. Scene numbers, headings and filenames are labels, never identity.
**Trade-off:** one extra insert per object. **Revisit when:** shared catalogs that cross projects are introduced (explicit permission table).
