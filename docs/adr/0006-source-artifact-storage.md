# ADR-0006: Raw source artifacts in PostgreSQL for MVP
**Status:** accepted (temporary) · **Context:** spec §35 data fidelity.
**Decision:** Imported files (≤ 5 MB) are stored immutably in `source_artifacts.content` (bytea), deduplicated by `(project_id, sha256)`. The storage access goes through `IArtifactStore`, so an S3-compatible backend (MinIO in compose) can replace it.
**Revisit when:** media manifests or files over 5 MB are needed.
