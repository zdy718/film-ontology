# Ontology glossary

The canonical vocabulary of Film OS, as implemented in Phase 1. Spec references point to
`Film_OS_Master_Specification_v0.2.md`. These terms are the contract between products: an authoring app may present
them differently, but it stores them with these meanings.

## Identity and integrity
| Term | Meaning |
|---|---|
| **Project** | Tenancy boundary. Every object belongs to exactly one project; links never cross projects, and the database enforces this with composite foreign keys to `ontology_objects`. |
| **Object registry** (`ontology_objects`) | One row per canonical object `(project_id, id, object_type)`. Typed tables and relations reference it. |
| **Stable ID** | UUIDv7, assigned once, never reused. Headings, titles and order are labels; they are **not** identity. |
| **Version** | Per-object counter used for optimistic concurrency. Commands send `expectedVersion`; a mismatch returns 409. |
| **Retired** | Soft end-of-life. Retired objects stay resolvable for provenance and history. |

## Narrative objects
| Term | Meaning |
|---|---|
| **Idea** | Unstructured capture. `Private` ideas are visible only to their author: they are excluded from relations, exports and explorers. Promoting an idea creates a typed object linked by `ELABORATES_TO`. |
| **Story event** (`StoryEvent`) | Something that happens in the story world, with a fuzzy time interval (`earliest`/`latest` labels plus precision). Part of **chronology**. |
| **Scene** | A unit of screenplay presentation, with a heading (setting, location, time of day), revisions and an estimated duration. `Provisional` scenes come from cards or ambiguous imports. |
| **Character**, **Sequence** | People in the story; groupings of scenes. |
| **Narrative version** | One audience ordering (for example "V-B: open on the confrontation"). Branching copies placements; versions can be locked. |
| **Narrative item** | A placement of a scene, event, idea or provisional card in a version, ordered by a fractional **order key**. The same scene may be placed twice (teaser plus resolution). |
| **Chronology** vs **narrative order** | Story-world time (PRECEDES between events) versus audience order (narrative items). Changing one never changes the other. |
| **Canvas layout** | Presentation-only coordinates (shared or personal). Moving a card never changes order or chronology. |

## Relations
| Term | Meaning |
|---|---|
| **Relation** | A typed, directed edge with `strength` (Strict / NonStrict / Ambiguous), `status` (Proposed / Asserted / Rejected / Retired), certainty and origin. |
| **Relation type registry** | The allowed types and their endpoint types: DEPICTS, FEATURES, PRECEDES, CAUSES, REVEALS, FORESHADOWS, RESOLVES, PARTICIPATES_IN, SET_IN, ELABORATES_TO, RELATES_TO, BELONGS_TO, REQUIRES, COVERED_BY, SUPERSEDES, SPLIT_FROM, MERGED_INTO, FULFILLED_BY (requirement → resource), PLAYS (cast resource → character), CAPTURES (take → shot), RECORDS (media asset → take, proxy → original). |
| **Acyclic types** | PRECEDES and BELONGS_TO reject strict cycles (422 `relation_cycle` plus the offending path). NonStrict or Ambiguous edges are the escape hatch for deliberate paradoxes. |

## Interchange
| Term | Meaning |
|---|---|
| **Source artifact** | Immutable bytes of an imported file plus its SHA-256. |
| **Import run** | One attempt to import an artifact: status, counts, diagnostics, parser and mapping versions. Re-importing an identical hash records `Duplicate` and changes nothing. |
| **Screenplay revision** / **scene revision** | Immutable snapshots of a script and its scenes as typed blocks. |
| **Identity marker** | A Fountain note `[[filmos:scene=<uuid>]]` (or `repeat=`) that carries scene identity through external tools. |
| **Identity manifest** | A companion `.filmos.json` (`filmos.identity-manifest/1`) mapping ordinals and fingerprints to scene IDs, for tools that strip notes. |
| **Content fingerprint** | SHA-256 of normalised scene content (ignores markers, boneyard and whitespace). |
| **Matching order** | marker → manifest → repeat marker → unique fingerprint → ranked candidates → new. Candidates **never** auto-merge. |
| **Reconciliation case** | A human decision about an uncertain identity: LinkExisting (merge the provisional scene, adding MERGED_INTO), CreateNew, or Reject. |
| **Provenance** | Per-object evidence: artifact hash, file, match method, field paths, parser and mapping versions. |
| **Fidelity report** | The fields an export represents Exactly, Approximately, as Unsupported, or Excluded. |

## Change and impact
| Term | Meaning |
|---|---|
| **Audit entry** | Who, what, when and the correlation ID. It never contains script text. |
| **Outbox message** | A domain event written in the same transaction as the change and dispatched asynchronously. |
| **Impact preview** | A read-only bounded traversal (depth ≤ 3, ≤ 500 nodes) using rule data. Each impacted object is classified **DefinitelyStale**, **PotentiallyAffected** or **Informational**, with its path, rule IDs and confidence. Missing downstream data is reported as an *unknown*, never as "no impact". |

## Production objects
| Term | Meaning |
|---|---|
| **Script draft** | A writer's working copy of the screenplay as typed blocks. Private by default; publishing creates an immutable screenplay revision and keeps scene IDs. |
| **Shot** | A planned camera setup for a scene (`COVERED_BY`), numbered per scene (1A, 1B, …), with storyboard frames. Shots attach to scenes, not page numbers. |
| **Editorial sequence** (cut) | A PreCut timeline of clips on tracks, measured in frames at the project frame rate. Built from a narrative version; can be duplicated, compared, locked and exported to OTIO. |
| **Requirement** | Something a scene needs (cast, location, prop, wardrobe, vehicle, VFX, stunt, …). System suggestions arrive as *Proposed* and need a person to confirm them. |
| **Resource** / **allocation** | A real person, place or thing that can fulfil requirements (`FULFILLED_BY`). Contact, address and rate are restricted to editors. |
| **Availability** | A resource's unavailable or tentative dates. The schedule validator reports conflicts; it never blocks saving. |
| **Schedule version** / **shooting day** / **scheduled work** | One stripboard: dated days with call/wrap and sun times, and the scenes (strips) placed on them. A locked version is the baseline; alternatives are branches. |
| **Call sheet revision** | An immutable snapshot of a day's call sheet when issued. Reissuing supersedes the previous revision. Contains no personal contact details. |
| **Budget** / **line** / **cost** | A budget is a set of lines (estimate = quantity × rate × (1 + fringe) + adjustments); costs are commitments or actuals against lines. A scenario is a copy with overrides; the baseline is never changed by a scenario. |
| **Take** | One recorded attempt at a shot on a camera (`CAPTURES`), numbered per shot and camera across days. |
| **Daily report** | The production report for a shooting day: actual times, variances, take log, continuity. Submitting locks it. |
| **Media asset** | A reference (URI plus checksum) to media stored elsewhere: camera originals, proxies, audio, VFX, exports. Film OS never stores the media itself. |
| **Scene trace** | Script → shots → takes → media → schedule → cuts for one scene, with the gaps listed. |

