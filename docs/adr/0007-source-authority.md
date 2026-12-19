# ADR-0007: Source authority per domain, standalone versus connected projects
**Status:** accepted · **Context:** spec §34, §36.
**Decision:** A project is standalone by default. Imported values carry provenance (`object_provenance`) linking the import run, artifact hash, parser and mapping version. For a scene in Phase 1, the most recent accepted import or native edit wins; a per-field authority registry arrives in Phase 4. Ideas marked `private` are visible only to their author and are excluded from exports and the Studio.
