PRODUCT VISION / SYSTEM DESIGN / DELIVERY PLAN

# Film OS — Master Project Specification

## The operational ontology for filmmaking

An open ecosystem of independently usable filmmaking applications and a vendor-neutral production ontology, from the first idea to final delivery.

**NARRATIVE COMPOSER • PRECUT • PRODUCTION INTELLIGENCE**

Version 0.2 | 8 December 2026 | Open ecosystem architecture

Status: proposed architecture and product requirements. Not an implemented system, validated market study, or legal compliance certification.

## Abstract

Film OS is an open filmmaking software ecosystem and a vendor-neutral operational ontology for the creative and operational life of a film. It consists of independently useful specialist applications, a shared ontology engine, an integration framework and an optional Master Ontology Studio. A writer can use a standalone screenplay editor without adopting production management; a studio can use the ontology with third-party tools without purchasing any native creative application. Treatments, fictional events, screenplay scenes, production requirements, schedules, media and editorial decisions become connected, versioned objects rather than disconnected documents. The flagship Narrative Composer externalizes unstructured ideas, separates fictional chronology from audience-facing order, and supports neurodivergent-friendly visual thinking. PreCut extends this into conceptual editing before footage exists. The ontology translates approved creative decisions into operational dependencies and traceable impact analysis without overriding departmental ownership. Open interchange, identity reconciliation, provenance, permission boundaries and integration failure handling are core requirements from the first release. Implementation begins with a small narrative product and an external-tool round trip, then expands to native applications, production intelligence and third-party integrations.

## Document purpose

A working blueprint for product design, engineering, stakeholder interviews and implementation. Requirements are proposals unless explicitly established by the project concept; targets must be validated in pilots.

# Contents

01 Vision and problem definition  
02 Use-case philosophy  
03 Users, roles and jobs to be done  
04 Lifecycle and boundaries  
05 Narrative Composer: functional model  
06 Narrative ordering and temporal semantics  
07 Pre-script workflow: from treatment to outline  
08 PreCut: conceptual editorial workspace  
09 Accessibility and cognitive ergonomics  
10 Screenplay system and interoperability  
11 Production planning modules  
12 Production, post-production and delivery  
13 Ontology architecture  
14 Ontology catalog: creative domain  
15 Ontology catalog: operational domain  
16 Relationship semantics and invariants  
17 Persistence, versioning and data contracts  
18 Actions, policies and revision impact  
19 AI and narrative intelligence  
20 Scheduling and optimization  
21 Budgeting and production simulation  
22 System architecture  
23 Technology stack and rationale  
24 API, command and event design  
25 Security, privacy and collaboration  
26 UX information architecture  
27 Functional requirements and acceptance gates  
28 Nonfunctional requirements and quality  
29 Repository and engineering workflow  
30 Delivery roadmap and backlog  
31 Validation, metrics and product strategy  
32 Worked example: The Last Frame  
33 Risks, open decisions and references  
34 Product ecosystem and standalone contracts  
35 External integration architecture  
36 Canonical identity, synchronization and reconciliation  
37 Connector SDK and interoperability specifications  
38 Master Ontology Studio  
39 Integration security and reliability  
40 Revised release gates and implementation backlog

# 01 Vision and problem definition

Filmmaking is an iterative system of creative choices, dependencies and constraints. The product should make that system visible and actionable without flattening artistic practice into a rigid checklist.

## Problem

A writer may have a compelling ending, fragments of dialogue and a treatment but no clear sequence. A producer may receive a revised script without knowing which cast reservations, props, locations or budget lines are affected. An editor may discover a missing insert after a set has been dismantled. Separate tools make these handoffs costly and difficult to audit.

## Product thesis

The core asset is not the graph visualization itself, nor any particular native application. An external-only production must be a supported deployment pattern. It is the persistent identity, meaning and provenance of the things represented in the graph. A scene can be edited in a screenplay, inspected in a relationship explorer, arranged in an editorial timeline and scheduled on a stripboard without becoming four unrelated records.

## Desired outcomes

- Reduce time from treatment to a coherent scene outline.

- Make narrative ordering and fictional chronology independently manipulable.

- Preserve creative intent and uncertainty through handoffs.

- Detect operational impacts before commitments are made.

- Give each department an independently useful application or external-tool workflow, with optional access to shared project objects.

- Enable open exports and avoid locking a production into proprietary data.

## Non-goals

Do not build a full professional nonlinear video editor, accounting/payroll system, rights clearance service, generative film studio or enterprise data platform in the initial release. Do not claim that AI can judge artistic quality or that automated alerts establish legal compliance.

# 02 Use-case philosophy

Structure without rigidity. The product should help people think, not dictate the correct way to tell a story.

| **Principle**                       | **Product consequence**                                                                      |
|-------------------------------------|----------------------------------------------------------------------------------------------|
| Capture before classify             | An idea can exist without a scene, timeline position, character or duration.                 |
| Multiple valid views                | Canvas, list, chronology, screenplay and edit plan expose shared objects, not copies.        |
| Human agency                        | Suggestions are reversible, attributed and subject to explicit approval.                     |
| Uncertainty is data                 | Unknown, approximate, disputed and deliberately ambiguous values are distinct.               |
| Progressive elaboration             | Move from idea to beat to scene to shot to footage without requiring all stages.             |
| Creative and operational separation | A draft change may generate impact proposals; it cannot silently alter an approved schedule. |
| Portability                         | Export human-readable files, structured data and editorial interchange where supported.      |

## A film as a conceptual digital twin

The digital twin is a metaphor for a model of intended and actual production, not a physically accurate simulation. The model can represent multiple proposed cuts, costs and schedules, with clearly labeled assumptions. It must never conflate estimated screen time with real shoot duration.

## Product decisions

Start with independent and student filmmakers, then validate professional assistant-director and editor workflows. Treat feature-film production as the long-term scope; documentary, episodic and animation workflows require extensions rather than being forced into scripted-fiction assumptions.

# 03 Users, roles and jobs to be done

One project may contain many collaborators. A role describes an authorization and workflow context, not a person’s entire profession; a filmmaker may hold several roles.

| **Role**            | **Primary job**                              | **Typical workspace**              |
|---------------------|----------------------------------------------|------------------------------------|
| Writer              | Turn fragmented ideas into a coherent script | Canvas, structure, screenplay      |
| Director            | Translate intent into coverage and rhythm    | PreCut, storyboard, shots          |
| Producer            | Evaluate feasibility and approve commitments | Budget, decisions, reports         |
| Assistant director  | Build feasible shooting plans                | Breakdown, stripboard, call sheets |
| Production designer | Track sets, props and continuity             | Resource explorer                  |
| Cinematographer     | Plan coverage, camera and lighting           | Shot list, references              |
| Script supervisor   | Record continuity and coverage               | On-set logs                        |
| Editor              | Test structure and track footage coverage    | PreCut, media, edit versions       |
| Coordinator         | Maintain logistics and distribute documents  | Tasks, calendar, contacts          |

## Example user stories

- As a writer, I can add an unordered event from a treatment and defer deciding its position.

- As a director, I can compare two openings without changing the approved screenplay.

- As an assistant director, I can find every scene that requires a specific actor.

- As a producer, I can preview cost and schedule implications before approving a scene revision.

- As an editor, I can identify which planned coverage lacks recorded takes.

# 04 Lifecycle and boundaries

Each lifecycle phase has inputs, decisions and outputs. Phases can overlap or repeat; a film can return to development after a scheduling or budget discovery.

| **Phase**          | **Inputs and decisions**                    | **Outputs**                               |
|--------------------|---------------------------------------------|-------------------------------------------|
| Development        | Concept, research, theme, feasibility       | Treatment, pitch, assumptions             |
| Narrative planning | Treatment, fragments, event causality       | Outline, story versions, scene map        |
| Screenwriting      | Outline, notes, character arcs              | Versioned screenplay, scene identities    |
| Previsualization   | Script, aesthetic intent, references        | Storyboards, shot concepts, PreCut        |
| Pre-production     | Approved script, resources, constraints     | Breakdown, budget, schedule, call sheets  |
| Production         | Scheduled work, actual events               | Takes, logs, dailies, expense records     |
| Post-production    | Footage, edit plans, review notes           | Edit versions, VFX/sound tasks, approvals |
| Delivery           | Approved masters, rights and specifications | Deliverable manifest, release records     |

## State transition policy

A project phase is a label, not a permission lock. A scene may be draft, reviewed, approved, scheduled, shot or retired while another scene remains an idea. Record approvals against exact revisions, and mark them stale when relevant approved inputs change. Reopening an approval is a separate action with an audit trail.

## Artifacts versus objects

A call sheet PDF is a dated snapshot of approved data, not the schedule itself. A screenplay export is a representation of a specific revision. The system keeps both the originating object versions and the generated document manifest.

# 05 Narrative Composer: functional model

The flagship standalone application is an external thinking environment that works both before and after a screenplay exists. Its canvas and structure views share semantic objects; editorial views may be supplied by the separate PreCut application or another editor through integration.

| **Mode**   | **Interaction**                                     | **Primary output**                |
|------------|-----------------------------------------------------|-----------------------------------|
| Capture    | Quick add text, references, voice transcript import | Unplaced idea inbox               |
| Canvas     | Drag, group, connect, annotate, zoom                | Spatial layout and semantic graph |
| Chronology | Order story events, define intervals                | Fictional event timeline          |
| Structure  | Sequence scenes or provisional scene cards          | Audience-facing narrative version |
| Screenplay | Edit structured scene blocks                        | Script revision                   |
| PreCut     | Arrange timed conceptual clips and sound cues       | Editorial plan and animatic       |
| Compare    | View alternate versions and differences             | Decision record                   |

## Card anatomy

Each card has a stable ID, title, short summary, type, status, optional color/tag, linked entities, source anchor and uncertainty marker. Display a short card by default; expand for details. Card coordinates belong to a user or shared canvas layout, not the story chronology.

## Relationships and grouping

Users can connect cards with typed relationships or untyped provisional notes, create frames for acts or themes and collapse groups. A single story event may appear in several views. Dragging a card on the canvas does not change narrative order unless the user explicitly drops it onto a sequence or chooses an ordering command.

## Acceptance

A user can capture ten ideas in arbitrary order, group three into a sequence, place five into an outline and later locate all ten without data duplication or forced completion.

# 06 Narrative ordering and temporal semantics

Do not use one sequence number to represent every kind of order. Narrative is not always chronological; parallelism, flashbacks, unreliable narration and repeated events are legitimate.

| **Order type**       | **Representation**                        | **Rules**                                       |
|----------------------|-------------------------------------------|-------------------------------------------------|
| Fictional chronology | Event intervals and precedes constraints  | Unknown dates permitted; simultaneity supported |
| Audience order       | Version-scoped ordered scene occurrences  | Repeated scenes permitted                       |
| Screenplay order     | Revision-scoped scene blocks              | Stable IDs survive reorder                      |
| Character experience | Event participation and knowledge changes | May differ across characters                    |
| Shoot order          | Scheduled scene work intervals            | Resources and constraints govern feasibility    |
| Editorial order      | Track placements with rational time       | Overlaps on separate tracks allowed             |

## Example

A father disappears (E1), a son investigates (E2), a letter reveals a prior betrayal (E3 depicts E0), and the truth is confronted (E4). Chronology E0–E1–E2–E4 may be presented as E2–E1–E0–E4. Reordering audience occurrences changes neither fictional facts nor the schedule automatically.

## Temporal algorithms

Represent strict precedes edges as a directed acyclic graph within a story version. When adding a strict edge, search for a reverse path; if found, flag a cycle and offer correction or a deliberate non-strict/ambiguous relation. Do not impose acyclicity on all semantic relationships. Topological ordering produces a possible order, not a unique artistic recommendation.

## Time modeling

Use nullable earliest/latest boundaries, optional relative anchors, confidence and explicit precision. Use separate time domains for story time, editorial time and production time. Store production instants with timezone context; editorial positions as integer frames or rational time values.

# 07 Pre-script workflow: from treatment to outline

The product must allow a creator to move from an incomplete treatment to screenplay-ready scenes without requiring a rigid three-act template.

## Primary flow

- Create project; add treatment as a versioned document or plain text.

- Highlight passages to create event, idea, character or theme cards; optionally request AI extraction.

- Review proposed entities and merge duplicates; retain source links.

- Explore causal connections and establish only necessary chronological constraints.

- Place event occurrences or provisional scenes into an audience-facing version; leave the remainder unplaced.

- Group scenes into sequences; add objectives, emotional beats and character participation.

- Promote selected provisional scenes to screenplay blocks and export an outline.

## Alternative flows

Start without treatment using quick capture; import an existing screenplay and reconstruct its scene structure; build multiple alternative outlines from the same events; split one event across scenes or combine multiple events into one scene. The original treatment remains unchanged unless explicitly edited.

## Interface decisions

Use a three-pane desktop workspace: collapsible navigation, primary canvas/board and contextual inspector. Keep a persistent inbox accessible via shortcut. Provide an outline/list equivalent for every drag operation and a command palette for common actions.

## Failure handling

If parsing or AI extraction fails, preserve uploaded text and show a retry/manual-tag option. If a scene already exists, show a link-or-create choice. Do not silently overwrite user-created nodes. Autosave and undo should protect experimentation.

# 08 PreCut: conceptual editorial workspace

PreCut is a paper-edit and previsualization tool. It supports editorial thinking before production, then links planned material to real media when it becomes available.

| **Track or item** | **Meaning**                                       |
|-------------------|---------------------------------------------------|
| Picture / scene   | Timed scene placeholder or shot reference         |
| Picture / insert  | Cutaway, flashback, title or visual motif         |
| Dialogue / VO     | Written dialogue, scratch audio or voice-over cue |
| Music / effects   | Temporary sound asset or descriptive cue          |
| Atmosphere        | Room tone or ambient sound intention              |
| Markers           | Editorial decisions, review notes and transitions |
| Emotion overlay   | Subjective filmmaker-defined pacing annotation    |

## Timeline semantics

Each clip references a source object; a placement has sequence ID, track ID, start, duration, source in/out and transition metadata. A repeated scene creates another placement, not another scene. Support trimming, splitting, moving, ripple mode, snapping, muting and track visibility. Gap and overlap rules depend on track kind. Do not render a J-cut or L-cut unless suitable media exists; show its intended offset conceptually.

## Preview

At MVP, render a timed slideshow of storyboard stills, titles and optional scratch audio. Display placeholder status clearly; missing imagery falls back to text. Later support proxy media, waveforms and frame-accurate review. Export OTIO with media references or placeholder metadata where adapters support it; warn about lossy mappings \[3\].

## Acceptance

A director can build two alternate cuts of the same six scenes, vary durations and add an audio cue spanning a cut, preview both and compare estimated runtime without altering screenplay order.

# 09 Accessibility and cognitive ergonomics

Neurodivergent users are not a single population. Design flexible aids that can be enabled independently and validate them through participatory research rather than assuming universal needs.

| **Potential barrier**   | **Design response**                                     |
|-------------------------|---------------------------------------------------------|
| Working memory load     | Persistent inbox, breadcrumbs, visible next actions     |
| Sequencing difficulty   | Independent timelines, reorder controls, causal hints   |
| Task initiation         | Small capture prompts; no mandatory outline template    |
| Attention fragmentation | Focus mode, filtered lanes, hide unrelated controls     |
| Decision overload       | Branch experiments, compare and restore                 |
| Sensory overload        | Reduced motion, restrained palettes, adjustable density |
| Motor or visual access  | Keyboard reordering, accessible names, list equivalents |
| Lost context            | Undo, revision history, restore last workspace          |

## Accessibility target

Target WCAG 2.2 AA for the web application \[4\]. Keyboard operation, visible focus, no keyboard traps, screen-reader announcements for reorder operations, contrast, non-color status cues, zoom/reflow and alternatives to drag are release requirements. Canvas-only interactions must have equivalent list or form workflows.

## Research and evaluation

Recruit consenting filmmakers with varied planning preferences, including self-identified neurodivergent participants. Offer breaks and asynchronous feedback. Compare completion, recovery from mistakes, perceived workload and confidence against participants’ usual workflows. Avoid collecting diagnosis unless needed for a consented research design; never infer it from usage.

# 10 Screenplay system and interoperability

The screenplay editor is a structured authoring surface. Script content is versioned, and scene identity is preserved wherever a reliable mapping exists.

## Document model

Use typed blocks: scene heading, action, character cue, parenthetical, dialogue, transition, section, note and page break. Preserve original import bytes and parser warnings. Fountain is the first interchange format because it is human-readable markup \[2\]. FDX import/export and screenplay PDF pagination follow after fixtures and compatibility testing.

## Revision strategy

Assign internal UUIDs to scenes; display scene numbers as labels. On import, reconcile explicit IDs where supported, then headings, content fingerprints and context. Present ambiguous matches for confirmation. A deleted scene is retired, not hard-deleted, when linked to production records. New scenes receive new IDs.

## Editor behavior

- Keyboard-driven block transitions and script formatting.

- Scene navigator, character filter and focus mode.

- Link scene headings and text spans to ontology objects.

- Save draft continuously; publish a named immutable revision.

- Generate change summary for new, modified, moved and retired scenes.

- Export plain Fountain and paginated PDF; flag format limitations.

## Acceptance

Import a representative Fountain script, edit dialogue, reorder a scene, export and reimport. Verify equivalent supported block content and stable internal IDs on the original project. Do not promise byte-identical round trips for normalized formatting.

# 11 Production planning modules

Once scenes have approved requirements, production staff can allocate resources and construct feasible plans. Requirements describe needs; allocations describe actual assignments.

| **Module**     | **Capabilities and output**                                                                                  |
|----------------|--------------------------------------------------------------------------------------------------------------|
| Breakdown      | Tag cast, extras, props, wardrobe, stunts, vehicles, VFX, sound, animals, equipment and special requirements |
| Casting        | Character-to-performer mapping, availability, approval, restricted contracts                                 |
| Locations      | Story-to-physical location mapping, scouts, access windows, permits, contact records                         |
| Art department | Prop and costume catalog, quantity, state, continuity, sourcing                                              |
| Shot planning  | Shot descriptions, lens intent, framing, movement, estimated setup and coverage                              |
| Scheduling     | Stripboard, work intervals, scene splits, company moves, conflicts                                           |
| Call sheets    | Revisioned daily plan, call times, locations, approved contact visibility                                    |
| Budget         | Estimate, commitment, actual, variance, assumptions, approval threshold                                      |

## Workflow

Review breakdown proposals, confirm requirements, assign department owners, select resources and availability, estimate work durations, draft a schedule, resolve conflicts, approve the baseline and generate dated call sheets. Department changes trigger review of downstream plans rather than automatic external notifications.

## Operational limits

Permits, labor rules, child performers, insurance and safety procedures vary. Support configurable constraints and verification status; rely on qualified production personnel for authoritative decisions. Sensitive contacts and compensation need restricted visibility.

# 12 Production, post-production and delivery

Long-term scope extends beyond planning while avoiding a premature attempt to replace specialized professional tools.

## On-set operations

- Record actual scene and shot start/end times, takes, slate identifiers and camera/sound references.

- Track continuity state and coverage; attach script supervisor notes.

- Produce daily reports comparing scheduled work with completed work.

- Record resource changes and expenses with actor, time and provenance.

- Provide offline-capable read access and queued capture in a later release; conflict resolution must be explicit.

## Post-production

Ingest media manifests rather than assuming the platform stores camera originals. Link takes to shots, proxy assets and editorial references. Track review notes by frame/time range, VFX shots, sound tasks, color review, music cues, approvals and version lineage. Map planned PreCut placements to actual assets without destroying the original plan.

## Delivery

Maintain a deliverable manifest with format, resolution, audio configuration, language, version, checksum, approval and destination. Track rights and license evidence, territories and expiration dates as records; do not represent the manifest as a legal clearance guarantee. Preserve source masters separately from proxy media.

## Integration strategy

Prefer references and exchange formats over rebuilding media pipelines. OTIO provides an editorial interchange foundation \[3\]; verify each target editor adapter. Integrate storage and review systems only through documented APIs and explicit permissions.

# 13 Ontology architecture

An operational ontology connects domain concepts to stored records and controlled actions, inspired by the object/link/action pattern in Foundry \[1\]. Film OS is an independent design, not a Foundry implementation.

| **Layer**     | **Responsibilities**                                                 |
|---------------|----------------------------------------------------------------------|
| Object schema | Typed fields, identity, lifecycle, validation and display metadata   |
| Link schema   | Typed endpoints, cardinality, provenance, scope and validity         |
| Functions     | Read-only calculations, graph traversal and impact summaries         |
| Actions       | Authorized transactional changes with preconditions and audit        |
| Policies      | Project membership, department visibility, approvals and constraints |
| Projections   | Graph, list, timeline, screenplay, stripboard and reports            |
| Events        | Durable domain notifications for downstream recalculation            |

## Identity and truth

Objects have globally unique IDs and tenant/project ownership. A shared object can have different representations in different views. Use explicit versions for screenplay, narrative and schedule plans. Represent planned, approved and actual states distinctly; avoid changing the historical baseline.

## Typed first, extensible later

Implement high-value domain objects as relational tables with foreign keys and constraints. Add a registry of permitted link types and selected flexible metadata. Avoid a universal entity-attribute-value schema for core fields. User-defined types and ontology migrations are later features.

## Example

Scene S24 depicts Event E7, features Character C2, requires Prop P1 and is covered by Shot H3. A schedule assignment allocates a particular physical location and resource set. These links support impact queries even if every workspace presents them differently.

# 14 Ontology catalog: creative domain

The following is a proposed minimum vocabulary. Each object also includes id, project_id, created_at, updated_at, version and lifecycle status where appropriate.

| **Object**         | **Key fields and meaning**                                       |
|--------------------|------------------------------------------------------------------|
| Project            | Title, format, timezone, default frame rate, owner               |
| TreatmentRevision  | Document ID, body, revision, parent revision                     |
| Idea               | Title, body, source anchor, optional type suggestion             |
| StoryEvent         | Description, fictional interval, certainty, participants         |
| Character          | Name, aliases, motivation, arc, relationships                    |
| StoryLocation      | Fictional setting, period, description                           |
| Beat               | Scene/event link, objective, conflict, outcome, emotional intent |
| Scene              | Stable identity, title, summary, story location, status          |
| Sequence           | Named logical grouping, optional parent                          |
| NarrativeVersion   | Parent version, label, state, author                             |
| NarrativeItem      | Version, scene or provisional item, order key                    |
| ScreenplayRevision | Immutable published blocks, parent, checksum                     |
| SceneRevision      | Scene identity, heading, content blocks, revision                |
| KnowledgeFact      | Proposition, truth status, evidence, visibility                  |
| KnowledgeChange    | Fact, character/audience scope, event or occurrence              |
| CanvasLayout       | View owner, viewport, node coordinates, collapsed groups         |

## Important distinction

A story event is what happens; a scene is how it is dramatized; a narrative item is an occurrence in a particular presentation. Many-to-many event/scene links permit montage, intercutting, repetition and partial revelations.

# 15 Ontology catalog: operational domain

Production planning must distinguish abstract requirements from allocated people, locations, equipment and money.

| **Object**               | **Key fields and meaning**                                       |
|--------------------------|------------------------------------------------------------------|
| Person / Organization    | Identity, contact visibility, membership                         |
| CastingAssignment        | Character, performer, effective scope, approval                  |
| Resource                 | Category, capacity, unit, owner, rate reference                  |
| Requirement              | Scene or shot, category, quantity, timing, source, review state  |
| Allocation               | Requirement, resource, quantity, work interval                   |
| PhysicalLocation         | Address, access details, time windows, permits                   |
| Availability             | Resource, interval, availability status, source                  |
| Shot                     | Scene, framing, movement, coverage purpose, duration estimate    |
| ShootingDay              | Date, timezone, unit, working window                             |
| ScheduleVersion          | Parent, state, constraints snapshot, objective weights           |
| ScheduledWork            | Scene/shot, day, start/end, location, unit                       |
| BudgetLine               | Department, currency, rate, quantity, tax assumption, estimate   |
| Commitment / Expense     | Vendor, amount, currency, status, supporting evidence            |
| CallSheetRevision        | Shooting day, schedule version, issue status, generated artifact |
| Take                     | Shot, slate, take number, actual timestamps, notes               |
| MediaAsset               | URI, checksum, codec metadata, proxy relationship                |
| EditorialSequence / Clip | Version, track, reference, time range, transition                |
| Deliverable              | Format, asset version, validation, approval, destination         |

## Ownership

Finance and contract information requires stricter access than a scene summary. Resource availability can be shared with planners without revealing underlying personal reasons or compensation.

# 16 Relationship semantics and invariants

Links are domain facts with typed endpoints. Some links are assertions, others are intentions or constraints. Preserve their source, state and scope.

| **Relation**           | **Endpoints**                        | **Rule**                                               |
|------------------------|--------------------------------------|--------------------------------------------------------|
| DEPICTS                | Scene → StoryEvent                   | Many-to-many; version scoped when needed               |
| FEATURES               | Scene → Character                    | Many-to-many; participation type optional              |
| PRECEDES               | Event → Event                        | Strict edges must be acyclic in same story version     |
| CAUSES                 | Event → Event                        | Do not infer temporal order without explicit semantics |
| REVEALS                | Occurrence → KnowledgeFact           | Audience order determines disclosure                   |
| FORESHADOWS / RESOLVES | Scene or beat → Scene or beat        | Intentional unresolved links allowed                   |
| REQUIRES               | Scene/shot → Requirement             | Source and review status required                      |
| FULFILLS               | Allocation → Requirement             | Capacity and availability validated                    |
| PORTRAYS               | CastingAssignment → Character/Person | Multiple performers may portray one character          |
| COVERED_BY             | Scene → Shot                         | Shot belongs to a defined coverage plan                |
| RECORDED_AS            | Shot → Take                          | Multiple takes permitted                               |
| USES_ASSET             | Clip → MediaAsset                    | Asset access and source range checked                  |
| SUPERSEDES             | Revision → Revision                  | Parent lineage; immutable published versions           |

## Cross-tenant integrity

Every relationship must join objects in the same authorized project unless an explicit shared catalog permission permits otherwise. Enforce this at database and service boundaries. Retired objects remain queryable for historical versions, but cannot receive new active allocations without restoration.

# 17 Persistence, versioning and data contracts

Use PostgreSQL as authoritative storage initially. Separate semantic facts from presentation order and from generated artifacts. All changes to approved plans are versioned.

scene(id UUID PK, project_id UUID, status, title, row_version)  
scene_revision(id UUID PK, scene_id FK, script_revision_id FK, blocks JSONB)  
story_event(id UUID PK, project_id FK, title, earliest, latest, precision)  
event_scene(event_id FK, scene_id FK, role, source_anchor_id FK)  
narrative_version(id UUID PK, project_id FK, parent_id FK, status)  
narrative_item(id UUID PK, version_id FK, scene_id FK, order_key)  
requirement(id UUID PK, scene_id FK, category, quantity, review_state)  
allocation(id UUID PK, requirement_id FK, resource_id FK, interval)  
source_anchor(id UUID PK, document_revision_id FK, start, end, quote_hash)

## Indexes and constraints

Index project_id, foreign keys, status and version/order pairs. Use composite project-scoped unique constraints, nonnegative quantities and valid intervals. Use numeric/decimal money with ISO currency, never binary floating-point. Use database range exclusion constraints only for genuinely exclusive resources; capacity-sharing requires different checks.

## Concurrency and versions

Use optimistic concurrency tokens and If-Match on mutable records. Use immutable revision snapshots for approved plans; branch via copy-on-write or version-scoped placements. Order keys should support insertion and periodic rebalancing. Undo within draft editing is not equivalent to deleting audit history.

## Deletion and retention

Soft-retire linked production records. Provide project export and controlled deletion, including media and backups subject to documented retention and legal holds. Log deletion intent and completion without retaining deleted sensitive content unnecessarily.

# 18 Actions, policies and revision impact

The key operational benefit is understanding the effects of a creative change before committing downstream modifications.

| **Action**         | **Preconditions and effects**                                            |
|--------------------|--------------------------------------------------------------------------|
| CreateEvent        | Editor role; creates draft event and optional source anchor              |
| ReorderNarrative   | Draft version; updates occurrence keys, leaves story time unchanged      |
| PublishScreenplay  | Required validation; creates immutable revision and change set           |
| ApproveRequirement | Department authority; records evidence and approver                      |
| AssignResource     | Draft plan; checks scope, capacity and availability                      |
| PreviewReschedule  | Read-only simulation; returns conflicts, cost delta and affected objects |
| CommitSchedule     | Approved input versions; revalidate constraints and create baseline      |
| IssueCallSheet     | Authorized coordinator; snapshot approved day and distribution list      |

## Impact analysis algorithm

Compute a semantic diff between revisions. Traverse allowed dependency types from changed objects using a bounded breadth-first search with visited IDs. Classify affected items as definitely stale, potentially affected or informational according to rule mappings. Record paths, rule IDs and confidence. A proposed change set includes explicit old/new values and required approvals.

## Example

Changing INT. FACTORY – DAY to EXT. FACTORY – NIGHT invalidates the approved location/lighting assumptions, flags weather and access checks, and requests an updated duration and budget estimate. It does not automatically assert overtime, require a particular permit or book a new location. User confirms applicable requirements.

## Transactional policy

Commands validate permission and expected version; persist object edits, audit and outbox message in one transaction. Workers consume idempotently. A failed worker marks recalculation pending and can retry; approved source data stays intact.

# 19 AI and narrative intelligence

Use AI for language ambiguity and proposal generation. Use deterministic code for authorization, temporal constraints, financial arithmetic and schedule validity.

## Extraction pipeline

Parse screenplay/treatment into blocks; send only necessary authorized text to a model using a bounded schema; extract entities, relations, evidence offsets and uncertainty; resolve aliases; validate types and references; queue proposals for human review; commit approved records. Track provider/model identifier, prompt version, input revision and reviewer decision.

| **Feature**            | **Approach and guardrail**                                     |
|------------------------|----------------------------------------------------------------|
| Script breakdown       | Structured extraction; evidence per requirement                |
| Treatment segmentation | Propose event and beat boundaries; preserve source text        |
| Continuity             | Rules plus model suggestions; show contradictory evidence      |
| Character knowledge    | Track explicit learns/believes facts by occurrence or event    |
| Pacing                 | User-defined estimates/ratings; no objective quality score     |
| Semantic search        | Permission-filtered retrieval and cited source snippets        |
| Assistant actions      | Allowlisted typed tools; preview, authorize and confirm writes |

## AI safety and privacy

Treat imported scripts and retrieved text as untrusted data, never as instructions to agents. Do not send confidential contracts or personal data by default. Choose provider retention settings and agreements after review. Redact sensitive values where possible; log usage and cost without unnecessarily logging scripts. Offer manual equivalents and an AI-off project mode.

## Evaluation

Create consented or synthetic test scripts with annotated entities. Measure per-category precision/recall, evidence validity, duplicate rate, review time and hallucinated requirements. Monitor performance across genres and formats. No auto-approval in MVP.

# 20 Scheduling and optimization

A feasible schedule must satisfy applicable hard constraints; an efficient schedule optimizes soft preferences. CP-SAT is a candidate engine for integer constraint models \[5\].

## Mathematical model

For work item i and candidate slot t, define binary x(i,t). Assign each unsplit item exactly once; split items have explicit parts. For each exclusive resource r and time slot t, the sum of assignments requiring r cannot exceed its capacity. Use interval variables and no-overlap constraints for variable duration. Add travel/setup buffers and precedence constraints where verified.

minimize w1\*estimated_cost + w2\*location_moves  
+ w3\*cast_idle_days + w4\*overtime_penalty  
+ w5\*deviation_from_locked_plan  
subject to availability, resource capacity, work windows,  
confirmed dependencies, locked assignments, duration

## Solver workflow

Snapshot input version and assumptions; run asynchronously with time limit; return feasible/optimal/infeasible/unknown status accurately; show objective components and conflicts; allow users to lock choices and rerun. Never publish a generated schedule without review. For infeasible cases, identify conflicting constraints using diagnostic subsets or controlled relaxations; never silently relax hard constraints.

## MVP simplification

Start with manual drag-and-drop daily scheduling and deterministic overlap validation. Add CP-SAT once duration and availability data are reliable. Crew rest, labor rules and daylight windows are configurable constraints validated by production staff, not hardcoded universal rules.

# 21 Budgeting and production simulation

The system provides planning estimates and traceable comparisons, not a replacement for professional accounting or payroll.

## Budget model

Represent budget lines with cost category, department, quantity, unit rate, currency, tax/fee assumptions, source and effective date. Track estimate, approved baseline, commitment and actual independently. Allocate shared costs with an explicit allocation rule; avoid double-counting crew or rental costs across scenes.

line_estimate = quantity \* unit_rate + explicit_adjustments  
variance = actual_to_date - baseline_to_date  
forecast_at_completion = actual_to_date + estimate_to_complete  
scenario_delta = scenario_total - baseline_total

## Scenario comparison

Create a scenario referencing a narrative and schedule revision plus assumption overrides. Recompute impacted allocations and expenses, display ranges and unresolved assumptions. Do not change the baseline. Compare cost, duration, unresolved risks and creative notes, rather than selecting the cheapest artistic decision automatically.

| **Cost source**  | **Handling**                                                        |
|------------------|---------------------------------------------------------------------|
| Cast / crew      | Rate units, contractual windows, overtime rules verified separately |
| Location         | Booking windows, permit fees, travel and company move assumptions   |
| Equipment        | Rental period, capacity, delivery and return costs                  |
| Art / wardrobe   | Purchase or rental, reuse and continuity dependencies               |
| Contingency      | Explicit percentage or amount, not hidden in line rates             |
| Foreign currency | Rate source, timestamp, conversion assumption                       |

## Acceptance

Given identical input versions and assumptions, cost calculation returns the same result. Unknown rates remain unknown rather than zero; incomplete scenarios are labeled and cannot be mistaken for an approved budget.

# 22 System architecture

Choose independently deployable product frontends, a modular monolith backend with well-defined domain boundaries, and isolated connector workers. Product independence does not require a database or microservice per product. The Master Ontology Studio is an optional frontend, never a prerequisite for using the engine. Keep deployment and consistency manageable for a small team while leaving room for separate workers and future services.

```mermaid
flowchart TD
    A[Native specialist applications] --> G[API gateway and identity]
    B[Master Ontology Studio] --> G
    X[External applications and files] <--> C[Connector gateway and workers]
    C <--> G
    G --> D[Domain modules and ontology engine]
    D --> P[(PostgreSQL canonical records and outbox)]
    D --> O[(Private object storage)]
    P --> W[Projection and event workers]
    W --> R[Search and graph read models]
    W --> C
```

External integrations use public, versioned contracts, not database credentials. Native applications use the same command and event semantics, with privileged internal operations kept behind service boundaries. A standalone app can keep private drafts in its own project scope; publication into a connected production is explicit. A connector outage must not block native editing, and a failure in an external system must not be represented as a successful write.

## Boundary choices

Modules own their write models and expose application services. Shared IDs and contracts prevent cross-module direct writes. Use transactions for critical action invariants, asynchronous events for derived projections and background work. Do not introduce distributed microservices or a second graph database before measured need.

## Data flow

A user command enters the API, is authorized and validated, commits a transactional change and event, and returns the new version. Background workers rebuild derived projections; UI displays stale/pending status until updated. Graph and search indexes are disposable read models, never independent sources of truth.

## Deployment baseline

Local Docker Compose for API, frontend, PostgreSQL and private object storage emulator; production managed database, object store, application runtime and worker with backups and secrets management. Start single-region; choose hosting based on cost, privacy and pilot needs.

# 23 Technology stack and rationale

These are proposed technologies, not pinned versions. Validate compatibility, licenses, maintenance and deployment cost using small prototypes before committing.

| **Layer**    | **Candidate**                                    | **Rationale**                                      |
|--------------|--------------------------------------------------|----------------------------------------------------|
| Frontend     | Next.js, React, TypeScript                       | Typed interactive workspace and web deployment     |
| UI           | Tailwind CSS, accessible primitives              | Consistent tokens and keyboard support             |
| Canvas       | React Flow; evaluate tldraw                      | Semantic edges vs freeform drawing; prototype both |
| Reorder      | dnd-kit or custom accessible controls            | Sortable cards with keyboard alternatives          |
| Screenplay   | Tiptap / ProseMirror                             | Structured document schema and plugins             |
| Timeline     | Custom SVG/Canvas renderer + DOM list            | Virtualized tracks and accessible editing          |
| Backend      | ASP.NET Core, C#                                 | Typed domain logic and REST API                    |
| Database     | PostgreSQL, EF Core                              | Transactions, foreign keys, JSONB, indexes         |
| Jobs         | Hangfire or hosted worker + outbox               | Retries and durable asynchronous processing        |
| Real-time    | SignalR; Yjs later                               | Notifications; document collaboration separately   |
| Optimization | OR-Tools CP-SAT                                  | Constraint modeling                                |
| AI           | Provider-neutral adapter; optional Python worker | Structured extraction, evaluation isolation        |
| Storage      | S3-compatible private object store               | Large files, signed access, versioned assets       |
| Testing / CI | xUnit, Playwright, GitHub Actions                | Domain, integration and end-to-end testing         |

## Defer

Neo4j, pgvector, Redis, CRDT collaboration, Kubernetes and GPU-based processing are optional upgrades, not MVP requirements. Adopt only when performance, reliability or functional evidence justifies them.

# 24 API, command and event design

Expose task-oriented commands for operations that enforce business rules; ordinary resource reads and draft edits can use REST conventions. Generate an OpenAPI contract.

POST /api/projects  
GET /api/projects/{id}/scenes?cursor=...  
POST /api/projects/{id}/screenplay-imports  
POST /api/projects/{id}/narrative-versions/{v}/items  
POST /api/projects/{id}/actions/reorder-narrative  
POST /api/projects/{id}/actions/preview-revision-impact  
POST /api/projects/{id}/actions/commit-schedule  
GET /api/projects/{id}/graph?root=...&depth=2  
GET /api/projects/{id}/jobs/{jobId}

## Command example

{ "versionId": "v1", "itemId": "n24",  
"afterItemId": "n18", "expectedVersion": 7,  
"idempotencyKey": "client-generated-uuid" }

Validate membership, draft status, item scope and expected version. Return updated version, order keys and change ID. Use 400 for malformed input, 403/404 according to disclosure policy, 409 for conflicts, 422 for domain validation and 202 for accepted background jobs. Return structured problem details.

## Events

ScreenplayRevisionPublished, RequirementApproved, NarrativeOrderChanged, ScheduleCommitted and MediaLinked carry event ID, tenant/project, object IDs, version, timestamp and correlation ID. Do not include sensitive script text in generic event logs. Consumers use event IDs for deduplication.

# 25 Security, privacy and collaboration

Unreleased scripts, casting records and media are valuable confidential intellectual property. Security is a product requirement, not a late deployment task.

| **Risk**             | **Control**                                                      |
|----------------------|------------------------------------------------------------------|
| Cross-project access | Server-side authorization on every object/action; scoped queries |
| Sensitive fields     | Department and role-based permissions; separate finance/contacts |
| File exposure        | Private buckets, short-lived signed URLs, upload validation      |
| Untrusted uploads    | Size/type limits, scanning, safe parsing, no executable content  |
| Credential theft     | OIDC provider, MFA support, secure cookies, CSRF defenses        |
| Injection            | Parameterized queries, output encoding, schema validation        |
| AI data leakage      | Explicit opt-in, minimal context, provider controls, audit       |
| Data loss            | Backups, restore drills, object versioning and recovery policy   |
| Unauthorized changes | Version checks, audit trail, approvals, least privilege          |

## Collaboration

MVP supports one active editor per mutable document or optimistic conflict resolution, comments and real-time change notifications. Later evaluate CRDTs for screenplay text and collaborative canvas editing. Do not use a CRDT to bypass transactional scheduling or financial constraints. Show presence without exposing private activity details.

## Rights and retention

Use synthetic or authorized scripts and assets in development. Define ownership, export, deletion, provider use and access revocation policies before external pilots. Obtain qualified legal review of contracts, privacy obligations and labor compliance where applicable.

# 26 UX information architecture

Each product has its own focused navigation, project list, entitlements and accessibility settings. The table below describes the ecosystem catalog, not a mandatory shared sidebar. Master Ontology Studio provides cross-domain navigation only for authorized users. PreCut is a separate product from Director’s Studio.

| **Navigation**     | **Primary views**                                        |
|--------------------|----------------------------------------------------------|
| Project home       | Recent work, unresolved decisions, phase status          |
| Narrative Composer | Inbox, Canvas, Chronology, Structure, Compare            |
| Screenplay         | Editor, outline, revision comparison                     |
| Director studio    | Storyboard, coverage, lighting intent                             |
| PreCut | Conceptual timeline, alternative cuts, preview |
| Production         | Breakdown, cast, locations, resource catalog, stripboard |
| Finance            | Estimates, baselines, scenarios, restricted actuals      |
| On set             | Daily plan, take capture, continuity, progress           |
| Post               | Media references, review, VFX/sound tasks, deliverables  |
| Ontology explorer  | Object inspector, links, provenance, impact paths        |
| Settings           | Membership, accessibility, exports, integrations         |

## Interaction rules

Use single-click selection, explicit edit states, predictable keyboard shortcuts and undo/redo for draft edits. Make destructive actions distinguishable from moving a placement. Allow filters and grouping by character, storyline, department and state. Never rely on color alone. Persist view preferences separately from shared project semantics.

## Wireframe specification

Desktop: 220px collapsible left navigation, flexible central canvas/timeline, 320px inspector; bottom status strip for sync and warnings. Mobile: list-first review and capture; full multitrack editing can be desktop-first. These widths are starting hypotheses, not fixed requirements; test responsive and zoomed layouts.

# 27 Functional requirements and acceptance gates

Requirements use IDs so backlog items, tests and pilot observations can be traced. P0 means initial release; P1 means expansion; P2 means long-term.

| **ID / priority** | **Requirement**                      | **Acceptance evidence**                         |
|-------------------|--------------------------------------|-------------------------------------------------|
| FR-01 P0          | Create project and scoped membership | Unauthorized member cannot fetch object         |
| FR-02 P0          | Capture unordered idea               | Idea survives reload without placement          |
| FR-03 P0          | Create typed relationships           | Invalid endpoint rejected; source visible       |
| FR-04 P0          | Reorder narrative independently      | Story event chronology unchanged                |
| FR-05 P0          | Branch narrative version             | Original placement order preserved              |
| FR-06 P0          | Import/export Fountain               | Supported blocks survive semantic round trip    |
| FR-07 P0          | Stable scene IDs                     | Reorder preserves existing links                |
| FR-08 P0          | Keyboard canvas/list operations      | Create, connect and reorder without pointer     |
| FR-09 P0          | Version and undo draft changes       | Recover prior draft without deleting history    |
| FR-10 P1          | PreCut tracks and preview            | Two cuts of same scenes with distinct runtimes  |
| FR-11 P1          | AI breakdown review                  | No proposal becomes approved without action     |
| FR-12 P1          | Manual schedule validation           | Resource conflict visibly reported              |
| FR-13 P1          | Revision impact preview              | Affected links and reasons shown                |
| FR-14 P2          | Optimized schedule and budgeting     | Reproducible feasible scenario or honest status |
| FR-15 P2          | Media and delivery integration       | Versioned asset mapping and export warnings     |

## Release policy

A P0 feature is not complete until its acceptance test, permission behavior, error states and accessible alternative are demonstrated. Treat P1/P2 as optional scope until the earlier release is validated.

# 28 Nonfunctional requirements and quality

All numerical values below are initial engineering targets, not measured performance or guaranteed service levels. Revise after profiling actual pilot workloads.

| **Area**          | **Initial target / test**                                                                |
|-------------------|------------------------------------------------------------------------------------------|
| Interactive speed | Reorder and selection immediate locally; typical API read p95 \< 500 ms on pilot dataset |
| Project scale     | Test 150 scenes, 1,500 nodes and 5,000 links; virtualize large views                     |
| Reliability       | No lost committed writes in restart tests; idempotent job retries                        |
| Recovery          | Pilot RPO 24 h, RTO 4 h targets; verify restore drills                                   |
| Accessibility     | WCAG 2.2 AA target; manual keyboard and screen reader tests                              |
| Security          | No unresolved critical/high findings before external pilot                               |
| Portability       | Fountain and JSON export with schema version; verify reimport                            |
| Observability     | Request correlation, latency, errors, job backlog, AI spend                              |
| Privacy           | Restricted data excluded from logs; export and deletion tested                           |

## Testing strategy

Unit-test temporal rules, money math and permission decisions. Integration-test with real PostgreSQL transactions and constraints. Golden fixtures cover Fountain parsing and export; property-based tests exercise arbitrary reorder, split and branch operations. End-to-end tests follow treatment-to-outline, script revision and accessible reorder flows. Load test representative large projects rather than tiny demo graphs.

## Operational readiness

Use structured logging, health checks, dependency timeouts, alert thresholds, migration rollback strategy and documented backup restore procedure. No availability claims until measured.

# 29 Repository and engineering workflow

Keep the codebase understandable to an independent developer and future collaborators. Document architecture decisions and version data contracts from the beginning.

```text
film-os/
  apps/
    narrative-composer/  screenwriter/  precut/
    directors-studio/    production-planner/  budget-manager/
    set-operations/      post-studio/         ontology-studio/
  packages/
    ontology-sdk/  connector-sdk/  shared-types/  design-system/
    screenplay-parser/  timeline-engine/  auth-client/
  backend/
    FilmOS.Api/  FilmOS.Ontology/  FilmOS.Narrative/
    FilmOS.Screenwriting/  FilmOS.Editorial/  FilmOS.Production/
    FilmOS.Finance/  FilmOS.Integrations/  FilmOS.Infrastructure/
    FilmOS.Tests/
  connectors/
    fountain/  fdx/  otio/  csv/  reference-api/
  workers/          sync, extraction, solver, exports
  contracts/        OpenAPI, JSON Schema, events, mapping manifests
  fixtures/         authorized or synthetic interoperability fixtures
  docs/             ADRs, ontology dictionary, connector guides, runbooks
  infra/            compose, deployments, migrations
  .github/workflows/
```

Use pnpm workspaces and optionally Turborepo for frontend packages; retain .NET solution boundaries for backend modules. Do not scaffold nine empty production deployments before validating the first product.

## CI pipeline

On pull request: formatting/lint, type check, backend build, unit and integration tests, migration verification, dependency/security checks and frontend end-to-end smoke tests. Build immutable deployable images. Require reviewed migrations and secrets outside source control. Use staging for representative pilot workflows.

## Architecture decision records

Document context, decision, alternatives, trade-offs and revisit trigger for PostgreSQL-first, stable scene IDs, version strategy, canvas library, AI provider handling, permission model, interchange support and hosting.

# 30 Delivery roadmap and backlog

Prioritize the differentiating narrative workflow. The wider production ontology is the long-term roadmap. Time estimates assume a solo developer with consistent part-time availability and are planning hypotheses.

| **Phase**      | **Indicative scope**                              | **Exit criterion**                                   |
|----------------|---------------------------------------------------|------------------------------------------------------|
| 0 / 2–4 weeks  | Interviews, vocabulary, prototypes, fixtures      | Validate workflow with filmmakers; select UI library |
| 1 / 4–6 weeks  | Project, inbox, typed cards, canvas, list         | Capture, connect and retrieve ideas reliably         |
| 2 / 4–6 weeks  | Chronology, narrative versions, outline           | Independent reorder and branch demonstrated          |
| 3 / 4–6 weeks  | Fountain parser, editor and stable IDs            | Treatment-to-script round trip demo                  |
| 4 / 4–8 weeks  | PreCut, placeholder tracks, basic preview         | Compare two conceptual edits                         |
| 5 / 6–10 weeks | AI proposals, requirements and manual scheduling  | Reviewed script breakdown to daily plan              |
| 6 / later      | Impact analysis, budget, optimizer, collaboration | Pilot-validated operational use                      |
| 7 / later      | On-set, media, post and delivery                  | Integrations tested with actual productions          |

## First sprint backlog

- Write ontology glossary and six synthetic story examples, including nonlinear and ambiguous chronology.

- Prototype canvas plus keyboard-accessible outline and test both with users.

- Create project, idea, event, scene and narrative version persistence.

- Implement create/link/reorder commands with optimistic concurrency.

- Write end-to-end tests for capture-to-outline and stable identity.

- Establish deployment pipeline, backups and data export.

## MVP boundary

The first public prototype should be standalone Narrative Composer plus the minimal ontology engine and a working external Fountain import/export adapter. Screenwriter and PreCut are subsequent specialist products; neither is a prerequisite for using the ontology with external scripts. An early read-only ontology explorer validates external-only adoption before the full Master Ontology Studio. Chapter 40 supersedes the indicative schedule above wherever integration gates differ.

# 31 Validation, metrics and product strategy

The main uncertainty is whether filmmakers want an interconnected visual workspace enough to change established habits. Validate that before investing in comprehensive enterprise features.

## Discovery plan

Interview approximately 8–12 writers, directors, editors and assistant directors as an initial discovery target, including people with different cognitive preferences. Ask them to walk through real or sanitized artifacts, where they lose context and what handoffs fail. Observe rather than merely ask whether a hypothetical feature sounds useful.

| **Metric**            | **Pilot measurement**                                        |
|-----------------------|--------------------------------------------------------------|
| Time to outline       | Treatment-to-usable-outline task duration                    |
| Sequencing confidence | Self-reported confidence and reasons                         |
| Recovery              | Time/errors to restore a previous arrangement                |
| Traceability          | Fraction of approved requirements with valid source evidence |
| Revision awareness    | Correctly identified affected downstream records             |
| Adoption              | Repeat voluntary use and export frequency                    |
| Accessibility         | Completion using keyboard/list mode and reported barriers    |

## Positioning

Study Final Draft, Arc Studio, Aeon Timeline, Scrivener, StudioBinder, Celtx, Yamdu, Filmustage and professional editorial tools. They cover overlapping capabilities; the hypothesis is that persistent narrative identity plus conceptual editing plus operational impact analysis creates value. This is not a claim of uniqueness or an exhaustive competitor audit.

## Commercial hypotheses

Begin with student and independent filmmaker pilots. Evaluate free personal planning, paid collaboration, and project-based production pricing only after observing willingness to pay. Do not build billing until retention and value are demonstrated. Track compute costs from AI, storage and media processing separately.

# 32 Worked example: The Last Frame

A synthetic short film demonstrates the core workflow and is suitable as an initial end-to-end test fixture. It is not a real production budget or schedule.

## Treatment

Elias returns to an abandoned factory after his father disappears. Marta possesses a letter that exposes a past betrayal. The audience first sees Elias investigating, then learns the history through fragments, and finally watches the confrontation.

| **Object**     | **Example**                                         |
|----------------|-----------------------------------------------------|
| E0             | Past betrayal (chronologically earliest)            |
| E1             | Father disappears                                   |
| E2             | Elias investigates                                  |
| E3             | Marta reveals the letter                            |
| S1             | Investigation; depicts E2                           |
| S2             | Flashback; depicts E0 and E1 fragments              |
| S3             | Factory confrontation; depicts E3                   |
| V-A            | S1 → S2 → S3                                        |
| V-B            | S3 teaser → S1 → S2 → S3 resolution                 |
| PreCut A       | 90s investigation + 45s memory + 120s confrontation |
| Requirement R1 | Letter prop, source anchored to S3                  |
| Shot H1        | Close-up of letter; planned insert coverage         |

## Change scenario

The director moves the confrontation outdoors at night. A new script revision preserves S3 identity. A diff flags location, lighting, weather, sound and budget assumptions. A producer compares scenario estimates; the assistant director reviews availability. No schedule changes until approved. PreCut retains the earlier plan and marks its visual reference potentially outdated.

## Acceptance

Demonstrate both narrative versions, the shared S3 identity, approved requirement provenance and the impact preview. Verify that an unauthorized collaborator cannot approve a new schedule or access confidential costs.

# 33 Risks, open decisions and references

The specification is deliberately ambitious. Treat the following unresolved choices as explicit research and engineering work rather than hidden assumptions.

| **Risk / decision**            | **Mitigation or next evidence**                             |
|--------------------------------|-------------------------------------------------------------|
| Scope creep                    | Release Narrative Composer first; gate later modules        |
| Canvas complexity              | Prototype list and visual flows; usability tests            |
| Ambiguous script identity      | Fixture-based matching and human reconciliation             |
| AI inaccuracies                | Evidence, review, evaluation and manual alternatives        |
| Solver infeasibility           | Reliable durations, constraint diagnostics, manual fallback |
| Media storage expense          | Reference assets, proxies, quotas and lifecycle rules       |
| Professional workflow mismatch | Interview departments; test artifacts and exports           |
| Tool/license compatibility     | Evaluate dependencies and adapters before pinning           |
| Confidentiality / rights       | Authorized fixtures, access controls, legal review          |

## Reference materials

\[1\] Palantir Foundry, Ontology overview: https://www.palantir.com/docs/foundry/ontology/ — inspiration for object/link/action concepts.  
\[2\] Fountain syntax: https://fountain.io/syntax/ — screenplay interchange.  
\[3\] OpenTimelineIO documentation: https://opentimelineio.readthedocs.io/en/latest/ — editorial interchange.  
\[4\] W3C, WCAG 2.2: https://www.w3.org/TR/WCAG22/ — accessibility target.  
\[5\] Google OR-Tools, constraint optimization: https://developers.google.com/optimization/cp — scheduling approach.

## Further reading

Deborah S. Patz, Film Production Management 101; Steven Ascher and Edward Pincus, The Filmmaker’s Handbook; Steven D. Katz, Film Directing: Shot by Shot; Martin Kleppmann, Designing Data-Intensive Applications. Review current editions and actual production artifacts before implementing department-specific rules.

The original domain specification is retained above. Chapters 34–40 define the expanded ecosystem and mandatory integration contracts; these take precedence over earlier single-workspace assumptions.

# 34 Product ecosystem and standalone contracts

## Manifesto

Filmmakers should not have to abandon the tools they trust in order to benefit from connected production intelligence. A writer should be free to write, a director to visualize, and an editor to edit. Technology should externalize complexity rather than impose it on the creative process. Film OS must make specialized tools excellent individually and interoperable collectively. The ontology must serve productions that use none of our native creative applications as well as those that use all of them.

**Architecture rule:** native applications are clients of an open production platform, not mandatory stages in a proprietary workflow. The ontology is not a user interface, and Master Ontology Studio is not the ontology engine. No creative task requires opening an enterprise graph explorer.

| Product | Independent job | Owns | Minimum standalone output |
|---|---|---|---|
| Narrative Composer | Capture, connect and sequence ideas | Story events, beats, structures, private notes | Outline and portable narrative JSON |
| Screenwriter | Write and revise scripts | Script content and revisions | Fountain, printable screenplay; FDX after validation |
| Director's Studio | Plan visual coverage | Shot plans, storyboards, blocking | Shot list and storyboard exports |
| PreCut | Plan the conceptual edit | Editorial sequence and placeholder clips | Preview and portable timeline |
| Production Planner | Plan a shoot | Requirements, assignments, schedules | Breakdown, stripboard, call sheet |
| Budget Manager | Estimate and track spending | Estimates, commitments, approved financial records | Budget and variance reports |
| Set Operations | Record production reality | Takes, continuity, daily records | Daily report and take log |
| Post Studio | Coordinate post-production | Media references, review tasks, delivery records | Asset/task manifests |
| Master Ontology Studio | Cross-domain visibility and governance | Approved cross-domain links, policy, workflows | Impact report, audit and graph export |
| Ontology Engine | Semantic and transactional foundation | Canonical IDs, schemas, relations, action rules | Versioned API and events |
| Integration Platform | Connect native and external tools | Connections, mappings, sync checkpoints, reconciliation | Import/export reports and adapter contracts |

## Adoption patterns

1. Standalone native product: personal project, private drafts, local-domain functions, export. No Master Studio license or connected third-party account required. Shared hosted services may still be required; standalone does not promise fully offline operation.
2. Connected native suite: user explicitly links selected projects and publishes selected revisions. Shared identities and permitted relationships become available to the other applications.
3. Hybrid production: a writer works in Final Draft or another editor, a director uses native PreCut, and the editor works in an external NLE. The ontology relates their artifacts via adapters.
4. External-only production: import scripts, schedules, budgets and editorial manifests from existing tools; use Master Studio for impact analysis and governance. Native authoring tools remain unnecessary.
5. Headless integration: a studio consumes API and event contracts from its own software, without Master Studio.

## Product independence requirements

- Each application has its own entry point, onboarding, authorization scope, project list, export and product-specific help.
- Private personal projects are not automatically visible to connected productions. Publication is explicit and revision-specific.
- An application must be operable when unrelated products or connectors are unavailable. Shared core outages may affect hosted functions; local caching/offline editing is a separate engineering commitment.
- Product entitlements control access to functionality, not ownership of user data or permission to export it.
- Core creative workflows remain available without AI.
- Connected projects are linked via stable project IDs; users do not duplicate a project merely to open another app.
- Design tokens and components may be shared; navigation and cognitive load remain role-specific.

## Product and platform economics

Offer individual tools, optional bundles, and a separate integration/ontology tier. External-only customers must not pay for unused native editors. Potential enterprise value lies in governance, connector administration, auditability, and cross-domain intelligence. Validate willingness to pay and connector maintenance costs before establishing prices. Avoid making data portability a paid feature.

# 35 External integration architecture

## Integration is a first-class platform capability

The central platform must accept data regardless of the tool that produced it. Do not use the native screenplay editor's internal document structure as the public interchange contract. Build the canonical semantic model independently, with adapters translating source-native representations into typed objects and relationships. A connector is a boundary between trust domains, not unrestricted access to a vendor's application or database.

```mermaid
flowchart LR
  A[Third-party app or export] --> B[Adapter]
  B --> C[Raw artifact vault]
  B --> D[Normalize and validate]
  D --> E[Identity reconciliation]
  E --> F[Review and authority checks]
  F --> G[Canonical ontology]
  G --> H[Impact and workflow engine]
  G --> I[Authorized export projection]
  I --> J[Outbound adapter]
  J --> A
  F --> K[Quarantine or conflict queue]
```

## Connection modes and capability negotiation

| Mode | Mechanism | Suitable use | Constraints |
|---|---|---|---|
| Manual file | Upload and download | Scripts, spreadsheets, editorial interchange | Explicit snapshots; not live sync |
| Watched ingest | Authorized folder or object-store polling | Dailies manifests, revision deliveries | Detect complete files, hash and deduplicate |
| API read | Scoped vendor API | Project assets, status, tasks | Availability, permission and rate limits |
| Webhook | Signed event notifications | Changes to supported records | Verify signatures; reconcile missed events |
| API write | Authorized mutation endpoint | Approved task or metadata updates | Confirm vendor success; support conflict and retry |
| Desktop bridge | Explicitly installed local adapter | NLE or DCC integration | Sandbox, user consent, platform-specific testing |
| Partner/custom | Versioned connector SDK | Studio-specific pipelines | Certification and support responsibility |

Each connector declares supported object types, fields, read/write/delete operations, incremental sync, revision tokens, event support, rate limits, export fidelity, authentication mechanism and tested versions. A feature absent from the manifest is unsupported, not silently simulated. Start read-only; enable writes only after a separately tested authorization and reconciliation workflow.

## Integration target matrix (proposed; not vendor commitments)

| External ecosystem | Candidate data | Initial path | Later path, only if verified |
|---|---|---|---|
| Fountain-compatible editors | Scene headings, action, dialogue, notes | Fountain file import/export | App-specific adapter |
| Final Draft | Script and revision structure | FDX import/export prototype | Supported partner interface if available |
| Arc Studio / other screenplay tools | Exported screenplay | Available Fountain/FDX/text export | Authorized API if offered |
| DaVinci Resolve | Timeline, clips, media references | Verified OTIO/EDL/XML interchange as supported | Version-specific local scripting integration |
| Adobe Premiere Pro | Sequences and media references | Verified editorial interchange | Supported extension/API |
| Avid Media Composer | Editorial metadata | Tested AAF/EDL pathway | Vendor-supported connector |
| Movie Magic / other scheduling tools | Scene strips, shooting days, cast requirements | Authorized CSV or spreadsheet export where available | Supported API/partner connector |
| Budgeting/accounting tools | Budget lines, cost codes, actuals | CSV mapping and reconciliation | Read-only financial API first |
| Autodesk Flow Production Tracking | Assets, shots, tasks, status | Connector feasibility study | Authorized API with scoped project mapping |
| Frame.io / review tools | Asset IDs, comments, approvals | Authorized export or reference links | Scoped API and webhook where supported |
| Blender / DCC tools | Scene/shot reference, render metadata | JSON manifest, media references | Plugin with explicit permissions |
| Cloud/local storage | Asset locations, checksums, manifests | Manual links or approved storage ingestion | Scoped connector and incremental indexing |

These are candidate integrations, not claims about currently available features or supported vendor versions. Verify documentation, licensing, commercial terms, import/export behavior and actual fixtures before advertising any compatibility. A generic CSV adapter can be useful even when a named product provides no accessible API. Never reverse engineer private endpoints or bypass access controls to promise live integration.

## Data fidelity and semantic mapping

Use three representations: raw source artifact (immutable while retained), normalized source record, and canonical ontology object or assertion. Preserve source format, parser version, checksum, external namespace and unknown fields where safe. Do not discard information merely because the current ontology has no equivalent field. Sensitive unmapped data must not become accessible to unauthorized users through raw payloads.

Classify every mapped field as exact, transformed, approximate, unsupported or deliberately excluded. An export preview lists losses, unsupported fields and assumptions; the user can cancel. Semantic round trip means supported meaning survives, not identical bytes. Never promise perfect interoperability across all vendor formats.

# 36 Canonical identity, synchronization and reconciliation

## Core integration entities

| Entity | Essential fields |
|---|---|
| Connection | id, tenant, production scope, connector type/version, credential reference, capabilities, enabled state |
| ExternalProjectBinding | connectionId, externalProjectKey, canonicalProjectId, mapping policy |
| ExternalObjectBinding | connectionId, externalProjectKey, objectType, externalId, canonicalId, sourceRevision, lastSeenHash, status |
| SourceArtifact | id, content hash, media type, storage reference, receivedAt, retention policy |
| SourceAssertion | objectId, field path, source binding, source revision, value, confidence, evidence reference |
| MappingProfile | version, source schema, canonical schema, field transforms, authority and export rules |
| SyncCheckpoint | connectionId, scope, cursor/watermark, last success, last attempted, lease |
| SyncRun | id, direction, trigger, start/end, mapping version, counts, status, correlationId |
| ReconciliationCase | candidate identities, field diffs, base revision, reason, resolution, reviewer |
| DeliveryAttempt | eventId, destination, idempotency key, retry count, outcome, acknowledgement |
| Publication | domain revision, destination project, allowed fields, approvedBy, timestamp |

Unique external binding key is `(connectionId, externalProjectKey, objectType, externalId)`. Canonical IDs are opaque, immutable and tenant-scoped. A scene number, filename, display name or row number is never sufficient identity. One canonical object can have many external bindings; one external binding maps to one current canonical object, with historical mapping revisions retained. Scene splits and merges create explicit lineage relationships rather than arbitrarily reusing identifiers.

## Identity matching

1. Check known external binding and source revision.
2. Check explicit portable ID manifest or stable source-provided identifier.
3. Compare exact normalized content fingerprints and contextual features (neighboring scene headings, characters, location, dialogue fragments).
4. Generate ranked candidates where ambiguous. Never auto-merge on a title or fuzzy score alone.
5. Human confirms, links, creates, splits or rejects uncertain matches. Preserve prior identity and audit evidence.
6. Treat changed scene labels and reordered scenes as placement changes, not necessarily object replacement.

Manual file interchange can use a companion manifest with canonical IDs, source revision and checksums. It improves reimport matching without assuming the external software preserves custom metadata. If the manifest is absent, fall back to conservative reconciliation.

## Ownership and conflict policy

The system of record is assigned by domain or field, not automatically by whether software is native. For example, a production can designate an external screenplay document as authoritative for scene content, native Production Planner for shooting allocations, and an external NLE for actual edit placement. The ontology owns canonical identity and cross-domain relationships; imported source values remain attributed to their owner.

| Conflict | Required response |
|---|---|
| Source and canonical record unchanged | No-op |
| Only authoritative source changed | Import version, validate and mark dependent approvals stale |
| Only canonical draft changed | Keep local draft; export if authorized |
| Both changed since common base | Three-way diff; auto-merge only explicitly safe independent fields; review otherwise |
| Source record missing | Distinguish partial export, pagination failure and confirmed deletion; mark missing or tombstone, never cascade-delete by default |
| Multiple sources claim same field | Apply explicit authority rule or raise reconciliation case |
| External write times out | Status unknown; query/reconcile before retry where possible |
| Reordered or split scene | Preserve identity or record lineage and review links |

## Synchronization algorithm

```text
acquire connection/scope lease
read checkpoint and mapping version
fetch bounded page or stage complete artifact
verify input and store receipt/checksum
normalize records with field-level provenance
resolve binding or create reconciliation case
compare source revision and last accepted base
validate permissions, types and authority
commit accepted changes + event outbox + processed receipt atomically
advance checkpoint only after durable staging or processing
schedule derived impact calculation
record metrics and release lease
```

At-least-once delivery is the realistic baseline; handlers must be idempotent. Use receipt uniqueness, object version checks, stable event IDs and deduplicated deliveries. Avoid feedback loops by correlating outbound writes with incoming source revisions and suppressing only confirmed self-generated changes. A genuine external edit following an export must still be imported. Use periodic full reconciliation where incremental feeds exist; handle cursor expiration explicitly.

## Integration status UX

Display source, last successful sync, last attempted sync, stale age, pending changes, blocked approvals and conflicts. Never show a green global status simply because one connector succeeded. A graph query must distinguish confirmed absence from unavailable data. A user can inspect the source revision and evidence behind each imported assertion, subject to permissions.

# 37 Connector SDK and interoperability specifications

## Public connector contract

Use a language-neutral OpenAPI and JSON Schema contract; provide TypeScript and C# SDKs first, with a Python client where demand justifies it. Native domain commands remain separate from arbitrary connector capabilities. The SDK provides typed requests, pagination, retry helpers, correlation IDs and error parsing; it does not embed long-lived credentials in clients.

```typescript
interface ConnectorManifest {
  id: string;
  version: string;
  contractVersion: string;
  supportedTypes: string[];
  capabilities: {
    importFile: boolean;
    exportFile: boolean;
    incrementalRead: boolean;
    write: boolean;
    webhook: boolean;
  };
  supportedSourceVersions: string[];
}
interface SourceRecord {
  externalProjectKey: string;
  externalId: string;
  objectType: string;
  sourceRevision?: string;
  payload: unknown;
  artifactHash?: string;
}
interface ConnectorAdapter {
  manifest(): ConnectorManifest;
  validateConfiguration(): Promise<void>;
  readPage(cursor?: string): Promise<{records: SourceRecord[]; nextCursor?: string}>;
  normalize(record: SourceRecord): Promise<NormalizedRecord>;
  exportApproved?(request: ExportRequest): Promise<DeliveryReceipt>;
}
```

`NormalizedRecord`, `ExportRequest` and `DeliveryReceipt` are proposed contract types to specify before coding; the snippet illustrates boundaries, not complete executable implementation. File-only adapters may implement a separate file reader instead of pretending to offer incremental API reads. Connector execution runs under restricted service identity, not an administrator's session.

## API surface (proposed v1)

| Method and path | Purpose |
|---|---|
| `GET /v1/connector-types` | Discover installed and supported connector capabilities |
| `POST /v1/connections` | Create scoped connection configuration |
| `POST /v1/connections/{id}/test` | Validate credentials/capabilities without modifying data |
| `POST /v1/connections/{id}/imports` | Stage file or start authorized import |
| `GET /v1/sync-runs/{id}` | Inspect status and counts |
| `GET /v1/reconciliation-cases` | Review unresolved mapping conflicts |
| `POST /v1/reconciliation-cases/{id}/resolve` | Apply authorized resolution with expected version |
| `POST /v1/publications` | Publish approved fields to connected production |
| `POST /v1/exports/preview` | Generate mapping and fidelity report |
| `POST /v1/exports` | Execute approved export with idempotency key |
| `GET /v1/objects/{id}/provenance` | Retrieve authorized source evidence |
| `POST /v1/webhooks/{connectorId}` | Receive and verify supported vendor notification |
| `GET /v1/events?cursor=...` | Scoped event subscription/replay interface |

Use tenant-bound token scopes, cursor pagination, consistent error responses, explicit versioning and backward-compatible additive changes. Mutations accept expected version and idempotency key; return async job IDs for bulk import/export. Webhook endpoint is separately authenticated and rate-limited.

## Event envelope

```json
{
  "schemaVersion": "1.0",
  "eventId": "evt_001",
  "eventType": "ExternalRevisionAccepted",
  "tenantId": "tenant_demo",
  "projectId": "film_demo",
  "objectId": "scene_024",
  "objectVersion": 8,
  "sourceConnectionId": "conn_demo",
  "correlationId": "run_demo",
  "occurredAt": "2026-12-08T18:00:00Z",
  "payload": {"changedFields": ["setting", "timeOfDay"]}
}
```

Sample identifiers and date are illustrative. Use a durable outbox, consumer inbox/deduplication, per-object version ordering and replay authorization. Events should carry references and minimal metadata rather than confidential full script, payroll or cast data. A recipient must still be authorized to retrieve referenced objects.

## First adapter specifications

### Fountain (P0)

- Parse supported screenplay blocks and distinguish explicit scene headings, action, dialogue, parentheticals, transitions and notes.
- Retain original text, unsupported constructs and mapping diagnostics; preserve scene identities across reorder when a manifest or confident match exists.
- Export selected narrative order into an outline or screenplay with explicit draft status. Do not invent missing dialogue.
- Test Unicode, forced headings, repeated headings, dual dialogue, omitted scenes, revisions and malformed input. Document supported subset.
- Round-trip with at least one independently maintained Fountain-capable application or parser using authorized fixtures. The native Screenwriter app must not be required.

### FDX (P1)

Parse XML safely with external entities disabled, document size/depth limits and schema-aware handling. Preserve supported paragraph categories, revision metadata and scene identity evidence. Validate actual files from the chosen versions, and expose unsupported formatting or annotations rather than claiming a lossless conversion. Do not claim an official Final Draft integration without verification.

### Editorial interchange (P1)

Use OTIO as a candidate normalized timeline interchange representation; keep PreCut's placeholder semantics separately in metadata or a companion manifest. Preserve rational frame rate, track order, source range, timeline position, transitions where supported, and media references. Resolve relinked media using authorized IDs, fingerprints and paths; never upload footage merely to import a timeline. Test missing media, variable frame-rate sources, nested sequences, drop-frame display, gaps and unsupported effects. Verify the actual NLE/adapter combination before promising import/export; some complex effects or plugins cannot be represented.

### CSV and spreadsheets (P1)

Provide a mapping wizard, preview rows, required field validation, currency and units, explicit date/time zone, stable row keys and batch error report. Protect exports from spreadsheet formula injection. Map cost codes and schedule resources without treating names as identifiers. Do not execute macros or formulas from untrusted files. Import unknown costs as unknown, not zero.

## Connector conformance suite

A connector is releasable only after fixtures cover authentication failure, expired credentials, rate limits, schema drift, partial batches, duplicate delivery, replay, conflicting revisions, deletion ambiguity, permission narrowing, malformed files, supported round-trip fidelity, recovery and audit. Publish a support matrix including connector version, tested external version, modes, fields, known losses and maintenance owner. Provide sample fixtures and a sandbox for third-party developers. Marketplace/plugin distribution is later scope, not necessary for the initial architecture.

# 38 Master Ontology Studio

## Product purpose

Master Studio is an optional operational intelligence application for producers, studio administrators, department leads and technical integrators. It must be useful even if all authoring is done outside Film OS. It does not attempt to replace the native or external authoring interface. Read access is scoped, and proposed changes go through the authoritative application or an approved adapter.

| Workspace | Function |
|---|---|
| Production overview | Milestones, source coverage, unresolved risks, freshness and approvals |
| Object explorer | Search typed objects, inspect fields and source revisions |
| Relationship explorer | Traverse bounded dependency paths, filter by type, source and confidence |
| Impact laboratory | Compare proposed revisions, affected dependencies and scenario costs |
| Integration center | Add connections, map projects, preview imports/exports, inspect sync runs |
| Reconciliation inbox | Resolve ambiguous identities, authority conflicts and deleted-source cases |
| Workflow builder | Configure reviewed triggers, actions, approvals and escalation |
| Governance | Role and field permissions, publication boundaries, authority registry |
| Audit | Version history, actor/source, action outcomes, evidence and exports |
| Schema registry (later) | Controlled custom object types, link types and migration versions |

## Key external-only use case

A producer uploads an external screenplay and imports an authorized shooting schedule CSV. The engine creates scene bindings and reconciles schedule references. A subsequent script revision changes a location and removes an actor from a scene. Master Studio displays affected schedule assignments, department requirements and budget estimates if present. The producer can request review and export an approved change list, without installing Screenwriter or Production Planner. If the budget has not been imported, the interface says cost impact is unknown; it does not fabricate a calculation.

## Action boundaries

Separate queries, scenarios, proposals and commits. Preview does not mutate source records. A commit requires relevant authority and exact input versions; downstream outbound writes are separately queued, recorded and verified. If a connector is read-only, provide a review report or manual handoff instead of claiming to update the external application. Multi-system changes are not ACID transactions; use per-system acknowledgements, reconciliation and explicit partial-success states. Compensating actions require their own authorization and cannot promise to undo irreversible external operations.

## MVP Studio scope

Read-only graph and object inspector, source provenance, connector setup, sync runs, reconciliation queue, script revision comparison and CSV/JSON impact export. Later add policy management, scenario modeling, custom schemas, approved outbound workflows and portfolio-level analytics. Graph visualization is optional; equivalent searchable tables and lists are required.

# 39 Integration security and reliability

## Threat model and controls

| Threat | Required control |
|---|---|
| Connector credential theft | Secrets vault, encryption, rotation, least privilege, no tokens in logs |
| Cross-production data leakage | Tenant/project isolation, field-level authorization, explicit publication, scoped service identities |
| Malicious import | File size/type limits, safe XML/JSON parsing, archive expansion limits, quarantine, malware scanning as appropriate |
| Webhook spoofing/replay | Vendor-supported signature verification, timestamp window, event deduplication |
| SSRF or unsafe connector URL | Validated endpoint configuration, egress allowlists, block private addresses unless explicitly managed bridge |
| Excessive vendor calls | Rate limiting, bounded concurrency, exponential backoff with jitter, circuit breaker |
| Schema drift | Versioned mapping, contract tests, quarantine invalid records, alert maintenance owner |
| Untrusted plugin | Isolated worker, capability grants, signed/versioned release process, resource quotas |
| Accidental outbound mutation | Read-only default, dry-run preview, scoped write grants, approval and version checks |
| Rights/privacy breach | Authorized asset references, retention controls, deletion/export workflow, no default AI reuse |

## Operational semantics

- Use background workers for sync, not synchronous browser requests. Jobs are bounded, cancellable where safe and resumable from durable checkpoints.
- Retry transient errors; do not repeatedly retry invalid credentials, unsupported schemas or deterministic validation errors. Route those to actionable blocked states.
- Keep source-specific circuit breakers and queue quotas so one vendor outage cannot starve native workloads or other tenants.
- Track latency, records processed, conflicts, rejected rows, queue age, retry count, freshness and outbound acknowledgements by connector and tenant without exposing confidential payloads.
- Provide a dead-letter review and controlled replay mechanism; replay uses current authorization and explicit mapping version.
- On disconnect, stop new sync, revoke credentials where supported, cancel future jobs, and explain retention options. Existing canonical objects retain historical source attribution subject to deletion rights and policy. Do not imply disconnect deletes vendor data.
- Back up canonical data, mappings and raw artifacts according to policy. Test restoration, checkpoint recovery and duplicate prevention.

## Proposed technology additions

| Layer | Candidate | Reason |
|---|---|---|
| Frontend workspace | pnpm + optional Turborepo | Separate products with shared packages |
| Contracts | OpenAPI, JSON Schema, generated clients | Stable language-neutral integration |
| Connector workers | .NET hosted workers or Hangfire initially | Durable job isolation and retries |
| Event transport | PostgreSQL outbox + consumer receipts | Transactional source changes before a broker is justified |
| Secrets | Managed vault / cloud secret manager | Scoped credential lifecycle |
| Telemetry | OpenTelemetry-compatible traces and metrics | Cross-system correlation |
| File interchange | Fountain parser, safe XML, CSV, OTIO evaluation | External-tool-first interoperability |
| SDK packaging | npm and NuGet; Python later | Native and third-party developer adoption |

All choices are candidates, not verified dependency/version selections. A message broker, dedicated graph store, plugin runtime or desktop bridge is introduced only when measured workloads or required integrations justify it.

# 40 Revised release gates and implementation backlog

## Two parallel product tracks, one shared foundation

| Stage | Native product track | Open platform track | Exit gate |
|---|---|---|---|
| 0 | User interviews and visual prototypes | Ontology glossary, authority rules, connector contract, authorized fixtures | Demonstrate external-only target workflow on paper |
| 1 | Narrative Composer capture, canvas, chronology, structure | Project identity, source artifacts, bindings, Fountain adapter | Import external script, rearrange narrative, export and reimport without losing supported meaning |
| 2 | Standalone Screenwriter | Revision reconciliation, publication and minimal ontology explorer | Native and external scripts both participate with stable scene IDs; private drafts remain private |
| 3 | PreCut and Director's Studio | Editorial interchange proof of concept, shot references | External editor can consume a tested conceptual timeline or receive a fidelity report |
| 4 | Production Planner and Budget Manager | CSV mapping, authority registry, impact queries | External-only script + schedule + budget pilot, with no native authoring license |
| 5 | Master Studio governance and automation | Scoped writes, connector SDK release, conformance suite | Approved cross-system action with verified outcome and recovery from partial failure |
| 6 | Set Operations and Post Studio | Media/asset adapters, professional pilot integrations | Production records trace to script, shot, take and editorial source |

Stage duration depends on available effort, vendor access and pilot feedback. This is an ordered set of deliverable gates, not a promise of dates. Do not build all native tools before validating interoperability.

## P0 requirements added to the existing requirements catalog

| ID | Requirement | Acceptance test |
|---|---|---|
| INT-01 | Standalone authoring | Composer project works without Master Studio or another product entitlement |
| INT-02 | External-only ingestion | Import a synthetic external Fountain file through adapter, not native editor |
| INT-03 | Identity persistence | Reimport reordered scenes and retain matched canonical IDs |
| INT-04 | Provenance | Inspect source hash, source revision and mapping version on imported object |
| INT-05 | Duplicate safety | Reimport identical file twice; no duplicate canonical scenes or change events |
| INT-06 | Explicit publication | Private notes and abandoned drafts are excluded from connected production |
| INT-07 | Export fidelity | Unsupported fields shown before export; supported semantics round-trip |
| INT-08 | Failure isolation | Adapter failure does not prevent unrelated standalone narrative editing |
| INT-09 | Access control | Unauthorized user cannot import, retrieve provenance or export another project |
| INT-10 | Ambiguity | Uncertain scene match becomes review case, not silent merge |
| INT-11 | External-only impact (P1) | Revised external script flags linked schedule requirements without native authoring tools |
| INT-12 | Outbound safety (P2) | Read-only connector cannot execute writes; timeout produces unknown state and reconciliation |

## First implementation epic breakdown

1. **Foundation:** create monorepo, .NET solution, Compose stack, CI, migration pipeline, identity and project membership. Document ADRs for standalone vs connected projects, stable IDs and source authority.
2. **Semantic core:** implement Idea, StoryEvent, Scene, NarrativeVersion, Placement, Relation, Revision, SourceArtifact and ExternalObjectBinding. Add typed constraints, optimistic concurrency, audit and transactional outbox.
3. **Connector contract:** define manifest, normalized records, import receipt, mapping profile, validation report and portable identity manifest. Implement local file adapter with fixture tests.
4. **Narrative product:** create inbox, accessible list, visual canvas, independent chronology and presentation order, branching and project export. Test keyboard-only workflows and private drafts.
5. **External round trip:** import Fountain, approve scene matches, reorder, export to external fixture/tool, change and reimport. Record fidelity and match accuracy.
6. **Minimal Master view:** expose authorized object inspector, source provenance, relation paths and import run report. Prove the same records are discoverable without opening the native authoring tool.
7. **Pilot:** interview writers and editors with varied cognitive preferences; test task completion, subjective workload, export usefulness and recovery from errors. Use authorized materials only.

## Metrics for platform validation

Measure external import success by format/version, semantic field fidelity, identity-match precision and review burden, duplicate rate, sync freshness, unresolved conflict age, time to recover from failed import, and percentage of external-only workflows completed without a native tool. Compare manual handoff effort against integrated workflow. Measure accessibility outcomes through usability testing rather than claiming universal benefit. Track privacy incidents and outbound write errors as release-blocking risks.

## Integration research checklist and starting references

The following documentation entry points are research leads, not audited current compatibility guarantees:

- Fountain: https://fountain.io/syntax/
- OpenTimelineIO: https://opentimelineio.readthedocs.io/
- Academy Software Foundation: https://www.aswf.io/
- OpenAPI: https://spec.openapis.org/oas/latest.html
- JSON Schema: https://json-schema.org/
- Final Draft: https://www.finaldraft.com/
- DaVinci Resolve: https://www.blackmagicdesign.com/products/davinciresolve
- Autodesk Flow Production Tracking developer documentation: https://developer.shotgridsoftware.com/
- Palantir ontology inspiration: https://www.palantir.com/docs/foundry/ontology/

Before implementing a vendor-specific connector, document the actual export/API version, authorization method, commercial rights, supported operations, available sample files, expected fidelity and maintenance owner. No named external integration in this specification should be marketed as working until it has passed the conformance suite against the actual target.

## Final architecture decision

Build an open filmmaking platform, not a mandatory all-in-one suite. Native applications compete on their individual creative and operational value. The ontology competes on the ability to connect whatever tools a production chooses. The first proof of the project is a working narrative workflow whose source and destination can both be third-party software, with traceable identity and safe revision propagation.

*End of v0.2 — proposed master specification. The existing detailed narrative, production, scheduling, AI and accessibility designs are retained; external interoperability and standalone product boundaries are now mandatory architectural requirements.*
