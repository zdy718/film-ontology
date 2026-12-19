# ADR-0008: Fountain identity strategy
**Status:** accepted · **Context:** spec §10, §36, §37.
**Decision:** Matching order on reimport: (1) inline note marker `[[filmos:scene=<uuid>]]` if the external tool preserved it; (2) companion manifest `*.filmos.json`; (3) exact normalized content fingerprint; (4) ranked candidates on heading plus neighbours plus characters → **ReconciliationCase** (never an auto-merge on fuzzy evidence); (5) no candidates → new scene. Re-uploading an identical artifact hash is a no-op that returns the prior run.
