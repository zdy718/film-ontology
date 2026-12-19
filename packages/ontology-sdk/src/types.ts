// Contract types mirroring the Film OS ontology engine API (backend/src/FilmOS.Application).
// Hand-written for v0.1; generate from /openapi/v1.json once the contract stabilises (spec §37).

export type Guid = string;
export type ObjectType =
  | "Idea" | "StoryEvent" | "Scene" | "Character" | "Sequence" | "StoryLocation" | "NarrativeVersion"
  | "NarrativeItem" | "Beat" | "KnowledgeFact" | "ScreenplayRevision" | "Requirement" | "Shot" | "Clip" | "Resource" | "Take" | "MediaAsset";
export type Certainty = "Known" | "Approximate" | "Unknown" | "Disputed" | "DeliberatelyAmbiguous";
export type Visibility = "Private" | "Project";
export type ProjectRole = "Viewer" | "Editor" | "Owner";
export type RelationStrength = "Strict" | "NonStrict" | "Ambiguous";
export type RelationStatus = "Proposed" | "Asserted" | "Rejected" | "Retired";
export type TimePrecision = "Unknown" | "Era" | "Year" | "Month" | "Day" | "PartOfDay" | "Hour" | "Minute" | "Exact" | "Relative";

export interface User { id: Guid; displayName: string; email: string | null }

export interface Project {
  id: Guid; title: string; format: string; timeZone: string; frameRate: string; logline: string | null;
  mode: string; aiEnabled: boolean; ownerId: Guid; myRole: ProjectRole; version: number;
  createdAt: string; updatedAt: string; defaultNarrativeVersionId: Guid | null;
}

export interface Member { userId: Guid; displayName: string; email: string | null; role: ProjectRole }

export interface Idea {
  id: Guid; title: string; body: string | null; kindSuggestion: string | null; status: "Inbox" | "Promoted" | "Archived";
  visibility: Visibility; certainty: Certainty; color: string | null; tags: string[]; authorId: Guid; sourceQuote: string | null;
  version: number; createdAt: string; updatedAt: string; placementCount: number;
}

export interface StoryEvent {
  id: Guid; title: string; description: string | null; earliestLabel: string | null; latestLabel: string | null;
  earliest: string | null; latest: string | null; precision: TimePrecision; relativeAnchorEventId: Guid | null;
  certainty: Certainty; chronologyKey: string | null; status: string; color: string | null; version: number;
  createdAt: string; updatedAt: string;
}

export interface Scene {
  id: Guid; title: string; summary: string | null; heading: string | null; setting: string | null; locationName: string | null;
  timeOfDay: string | null; sceneNumber: string | null; status: "Provisional" | "Draft" | "Approved" | "Retired";
  latestRevisionId: Guid | null; contentFingerprint: string | null; estimatedDurationSeconds: number | null; color: string | null;
  version: number; createdAt: string; updatedAt: string;
}

export interface ScriptBlock { type: string; text: string; dual: boolean }
export interface SceneDetail { scene: Scene; blocks: ScriptBlock[]; characters: string[]; revisionCount: number }

export interface Character { id: Guid; name: string; aliases: string[]; description: string | null; motivation: string | null; arc: string | null; status: string; version: number }
export interface Sequence { id: Guid; title: string; description: string | null; parentId: Guid | null; color: string | null; version: number }

export interface Relation {
  id: Guid; type: string; sourceId: Guid; sourceType: ObjectType; targetId: Guid; targetType: ObjectType;
  strength: RelationStrength; status: RelationStatus; origin: string; confidence: number | null; note: string | null;
  narrativeVersionId: Guid | null; version: number; createdAt: string;
}

export interface RelationType { name: string; description: string; sourceTypes: ObjectType[]; targetTypes: ObjectType[]; acyclic: boolean; inverseLabel: string | null }

export interface Chronology { events: StoryEvent[]; possibleOrder: Guid[]; inCycle: Guid[]; precedes: Relation[] }

export interface NarrativeVersion {
  id: Guid; label: string; description: string | null; parentId: Guid | null; state: "Draft" | "Locked" | "Archived";
  visibility: Visibility; authorId: Guid; itemCount: number; version: number; createdAt: string; updatedAt: string;
}

export interface NarrativeItem {
  id: Guid; orderKey: string; position: number; sceneId: Guid | null; eventId: Guid | null; ideaId: Guid | null;
  label: string | null; displayTitle: string; kind: "scene" | "event" | "idea" | "provisional"; sequenceId: Guid | null;
  note: string | null; estimatedDurationSeconds: number | null; sceneHeading: string | null; sceneStatus: string | null; version: number;
}

export interface NarrativeVersionDetail { version: NarrativeVersion; items: NarrativeItem[]; estimatedRuntimeSeconds: number | null; itemsWithoutDuration: number }

export interface ReorderResult { versionId: Guid; version: number; itemId: Guid; orderKey: string; position: number; changeId: Guid }

export interface CompareEntry { key: string; title: string; positionA: number | null; positionB: number | null; change: "same" | "moved" | "only_in_a" | "only_in_b" }
export interface CompareResult { versionA: Guid; versionB: Guid; entries: CompareEntry[]; runtimeA: number | null; runtimeB: number | null }

export interface CanvasNode { x: number; y: number; collapsed?: boolean }
export interface CanvasFrame { id: string; title: string; x: number; y: number; width: number; height: number; collapsed?: boolean; color?: string | null }
export interface Canvas { id: Guid; name: string; personal: boolean; nodes: Record<string, CanvasNode>; frames: CanvasFrame[]; viewport: { x: number; y: number; zoom: number }; version: number }

export interface ImportRun {
  id: Guid; status: "Pending" | "Running" | "Succeeded" | "Duplicate" | "Failed"; direction: string; fileName: string | null;
  artifactSha256: string | null; parserVersion: string; mappingVersion: string; counts: Record<string, number | boolean>;
  diagnostics: { line: number; severity: string; code: string; message: string }[]; duplicateOfRunId: Guid | null;
  screenplayRevisionId: Guid | null; narrativeVersionId: Guid | null; error: string | null; startedAt: string; finishedAt: string | null;
}

export interface ImportSceneOutcome { ordinal: number; heading: string; sceneId: Guid; outcome: "created" | "changed" | "unchanged" | "needs_review"; method: string; reconciliationCaseId: Guid | null; changedFields: string[] }
export interface ImportResult { run: ImportRun; scenes: ImportSceneOutcome[]; missingSceneIds: Guid[]; noSemanticChanges: boolean }

export interface FidelityItem { field: string; fidelity: string; note: string | null }
export interface FountainExport {
  fileName: string; fountain: string; manifestFileName: string; manifest: string; sha256: string;
  fidelity: { scenesExported: number; itemsSkipped: number; warnings: string[]; fieldMappings: FidelityItem[] };
}

export interface MatchCandidate { sceneId: Guid; score: number; evidence: string[] }
export interface ReconciliationCase {
  id: Guid; importRunId: Guid; sourceOrdinal: number; sourceLabel: string; reason: string; candidates: MatchCandidate[];
  incoming: { ordinal: number; heading: string; fingerprint: string; characters: string[]; line: number };
  provisionalSceneId: Guid | null; status: "Open" | "Resolved" | "Dismissed"; resolution: string | null; resolvedSceneId: Guid | null;
  resolvedBy: Guid | null; resolvedAt: string | null; version: number; createdAt: string;
}

export interface ProvenanceRecord {
  id: Guid; importRunId: Guid; fileName: string | null; artifactSha256: string | null; sourceRevision: string | null;
  parserVersion: string; mappingVersion: string; matchMethod: string; fieldPaths: string[]; evidence: Record<string, unknown>; recordedAt: string;
}
export interface ObjectProvenance { objectId: Guid; origin: "native" | "imported"; records: ProvenanceRecord[] }

export interface ObjectSummary { id: Guid; type: ObjectType; title: string; subtitle: string | null; status: string | null; retired: boolean; updatedAt: string }
export interface LinkView { relationId: Guid; type: string; direction: "outgoing" | "incoming"; label: string; other: ObjectSummary; strength: string; status: string; origin: string }
export interface AuditEntry { id: number; action: string; actorId: Guid | null; actorName: string | null; objectId: Guid | null; objectType: string | null; changes: unknown; correlationId: string | null; at: string }
export interface ObjectDetail { summary: ObjectSummary; fields: Record<string, unknown>; links: LinkView[]; provenanceCount: number; recentAudit: AuditEntry[] }
export interface GraphNode { id: Guid; type: ObjectType; title: string; status: string | null; depth: number }
export interface GraphEdge { id: Guid; type: string; source: Guid; target: Guid; strength: string; status: string }
export interface Graph { root: Guid; nodes: GraphNode[]; edges: GraphEdge[]; truncated: boolean }
export interface Overview {
  projectId: Guid; objectCounts: Record<string, number>; relationCount: number; unplacedIdeas: number; openReconciliationCases: number;
  narrativeVersions: number; screenplayRevisions: number; lastImport: { id: Guid; status: string; startedAt: string; fileName: string | null } | null;
  freshness: string[];
}

export interface ImpactStep { fromId: Guid; toId: Guid; relationType: string; relationId: Guid; ruleId: string }
export interface ImpactItem { objectId: Guid; objectType: string; title: string; class: "DefinitelyStale" | "PotentiallyAffected" | "Informational"; depth: number; confidence: number; reason: string; path: ImpactStep[] }
export interface SceneDiff { sceneId: Guid; title: string; change: string; changedFields: string[]; oldHeading: string | null; newHeading: string | null; oldOrdinal: number | null; newOrdinal: number | null }
export interface OperationalImpact { area: "schedule" | "call_sheet" | "budget" | "takes" | "editorial"; item: string; detail: string; sceneId: Guid | null }
export interface ImpactPreview { diff: SceneDiff[]; impacted: ImpactItem[]; truncated: boolean; maxDepth: number; unknowns: string[]; operational?: OperationalImpact[] | null }
export interface ScreenplayRevision { id: Guid; label: string; origin: string; sceneCount: number; parentId: Guid | null; checksum: string; createdAt: string }
export interface RevisionScene { sceneId: Guid; ordinal: number; heading: string; blocks: ScriptBlock[]; characters: string[]; fingerprint: string; pageEighths: number }
export interface ScreenplayRevisionDetail extends ScreenplayRevision { titlePage: Record<string, string>; scenes: RevisionScene[] }

export interface ConnectionInfo {
  id: Guid; connectorType: string; connectorVersion: string; name: string; status: string;
  runCount: number; lastRunAt: string | null; lastRunStatus: string | null; boundObjects: number; createdAt: string;
}

export interface ConnectorCapabilities {
  importFile: boolean;
  exportFile: boolean;
  incrementalRead: boolean;
  write: boolean;
  webhook: boolean;
}

export interface ConnectorManifest {
  id: string;
  version: string;
  contractVersion: string;
  supportedTypes: string[];
  capabilities: ConnectorCapabilities;
  supportedSourceVersions: string[];
  fieldMappings: FidelityItem[];
}

export interface ProblemDetails { status: number; title: string; detail?: string; code?: string; correlationId?: string; [k: string]: unknown }
