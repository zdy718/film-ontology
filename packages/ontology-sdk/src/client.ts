import type * as T from "./types";

export class ApiError extends Error {
  constructor(public readonly status: number, public readonly problem: T.ProblemDetails) {
    super(problem.detail ?? problem.title ?? `HTTP ${status}`);
  }
  get code(): string | undefined {
    return this.problem.code;
  }
}

export interface ClientOptions {
  baseUrl?: string;
  getUserId: () => string | null;
}

type Query = Record<string, string | number | boolean | null | undefined>;

/** Thin typed client for the ontology engine. Commands carry expectedVersion; reads are plain REST. */
export class CoreClient {
  constructor(private readonly opts: ClientOptions) {}

  protected async request<R>(method: string, path: string, body?: unknown, query?: Query, headers?: Record<string, string>): Promise<R> {
    const qs = query
      ? "?" + Object.entries(query).filter(([, v]) => v !== undefined && v !== null).map(([k, v]) => `${k}=${encodeURIComponent(String(v))}`).join("&")
      : "";
    const h: Record<string, string> = { Accept: "application/json", ...headers };
    const user = this.opts.getUserId();
    if (user) h["X-FilmOS-User"] = user;
    let payload: BodyInit | undefined;
    if (body instanceof FormData) payload = body;
    else if (body !== undefined) {
      h["Content-Type"] = "application/json";
      payload = JSON.stringify(body);
    }
    const res = await fetch(`${this.opts.baseUrl ?? ""}${path}${qs}`, { method, headers: h, body: payload });
    if (res.status === 204) return undefined as R;
    const text = await res.text();
    let data: unknown = undefined;
    if (text) {
      try {
        data = JSON.parse(text);
      } catch {
        if (!res.ok) {
          throw new ApiError(res.status, {
            status: res.status,
            title: res.statusText || `HTTP ${res.status}`,
            detail: text.slice(0, 300),
          });
        }
        throw new ApiError(res.status, {
          status: res.status,
          title: "Invalid JSON response",
          detail: text.slice(0, 300),
        });
      }
    }
    if (!res.ok) throw new ApiError(res.status, (data as T.ProblemDetails) ?? { status: res.status, title: res.statusText });
    return data as R;
  }

  protected async parseError(res: Response): Promise<ApiError> {
    const text = await res.text().catch(() => "");
    if (text) {
      try {
        const parsed = JSON.parse(text);
        if (parsed && typeof parsed === "object") return new ApiError(res.status, parsed as T.ProblemDetails);
      } catch {
        // Non-JSON error body from proxy or server.
      }
    }
    return new ApiError(res.status, { status: res.status, title: res.statusText || `HTTP ${res.status}`, detail: text.slice(0, 300) || undefined });
  }

  protected authHeaders(): Record<string, string> {
    const user = this.opts.getUserId();
    return user ? { "X-FilmOS-User": user } : {};
  }

  protected url(path: string) {
    return `${this.opts.baseUrl ?? ""}${path}`;
  }

  protected p(projectId: string) {
    return `/api/projects/${projectId}`;
  }

  // ---- identity (dev) ----
  createDevUser = (displayName: string, email?: string) => this.request<T.User>("POST", "/api/dev/users", { displayName, email });
  listDevUsers = () => this.request<T.User[]>("GET", "/api/dev/users");
  me = () => this.request<T.User>("GET", "/api/me");

  // ---- metadata ----
  relationTypes = () => this.request<T.RelationType[]>("GET", "/api/relation-types");
  connectorTypes = () => this.request<T.ConnectorManifest[]>("GET", "/api/connector-types");

  // ---- projects ----
  listProjects = () => this.request<T.Project[]>("GET", "/api/projects");
  createProject = (body: { title: string; format?: string; logline?: string; timeZone?: string }) => this.request<T.Project>("POST", "/api/projects", body);
  getProject = (id: string) => this.request<T.Project>("GET", `/api/projects/${id}`);
  members = (id: string) => this.request<T.Member[]>("GET", `/api/projects/${id}/members`);
  addMember = (id: string, body: { userId?: string; email?: string; role: T.ProjectRole }) => this.request<T.Member>("POST", `/api/projects/${id}/members`, body);

  // ---- ideas ----
  ideas = (pid: string, q?: { status?: string; unplaced?: boolean }) => this.request<T.Idea[]>("GET", `${this.p(pid)}/ideas`, undefined, q);
  createIdea = (pid: string, body: Partial<Pick<T.Idea, "body" | "kindSuggestion" | "visibility" | "certainty" | "color" | "tags" | "sourceQuote">> & { title: string }) =>
    this.request<T.Idea>("POST", `${this.p(pid)}/ideas`, body);
  updateIdea = (pid: string, id: string, body: Record<string, unknown>) => this.request<T.Idea>("PATCH", `${this.p(pid)}/ideas/${id}`, body);
  promoteIdea = (pid: string, id: string, targetType: T.ObjectType, expectedVersion?: number) =>
    this.request<{ idea: T.Idea; targetId: string; targetType: T.ObjectType; relationId: string }>("POST", `${this.p(pid)}/ideas/${id}/promote`, { targetType, expectedVersion });

  // ---- events ----
  events = (pid: string) => this.request<T.StoryEvent[]>("GET", `${this.p(pid)}/events`);
  createEvent = (pid: string, body: { title: string; description?: string; earliestLabel?: string; latestLabel?: string; earliest?: string | null; latest?: string | null; precision?: T.TimePrecision; certainty?: T.Certainty; afterEventId?: string | null }) =>
    this.request<T.StoryEvent>("POST", `${this.p(pid)}/events`, body);
  updateEvent = (pid: string, id: string, body: Record<string, unknown>) => this.request<T.StoryEvent>("PATCH", `${this.p(pid)}/events/${id}`, body);
  moveEvent = (pid: string, id: string, afterEventId: string | null, expectedVersion?: number, beforeEventId?: string | null) =>
    this.request<T.StoryEvent>("POST", `${this.p(pid)}/events/${id}/move`, { afterEventId, beforeEventId, expectedVersion });
  chronology = (pid: string) => this.request<T.Chronology>("GET", `${this.p(pid)}/chronology`);

  // ---- scenes, characters, sequences ----
  scenes = (pid: string, includeRetired = false) => this.request<T.Scene[]>("GET", `${this.p(pid)}/scenes`, undefined, { includeRetired });
  scene = (pid: string, id: string) => this.request<T.SceneDetail>("GET", `${this.p(pid)}/scenes/${id}`);
  createScene = (pid: string, body: { title: string; summary?: string; heading?: string; estimatedDurationSeconds?: number }) => this.request<T.Scene>("POST", `${this.p(pid)}/scenes`, body);
  updateScene = (pid: string, id: string, body: Record<string, unknown>) => this.request<T.Scene>("PATCH", `${this.p(pid)}/scenes/${id}`, body);
  characters = (pid: string) => this.request<T.Character[]>("GET", `${this.p(pid)}/characters`);
  createCharacter = (pid: string, body: { name: string; aliases?: string[]; description?: string; motivation?: string; arc?: string }) => this.request<T.Character>("POST", `${this.p(pid)}/characters`, body);
  updateCharacter = (pid: string, id: string, body: Record<string, unknown>) => this.request<T.Character>("PATCH", `${this.p(pid)}/characters/${id}`, body);
  sequences = (pid: string) => this.request<T.Sequence[]>("GET", `${this.p(pid)}/sequences`);
  createSequence = (pid: string, body: { title: string; description?: string; parentId?: string | null; color?: string }) => this.request<T.Sequence>("POST", `${this.p(pid)}/sequences`, body);
  updateSequence = (pid: string, id: string, body: { title?: string; description?: string; parentId?: string | null; color?: string; expectedVersion?: number }) =>
    this.request<T.Sequence>("PATCH", `${this.p(pid)}/sequences/${id}`, body);

  // ---- relations ----
  relations = (pid: string, q?: { objectId?: string; type?: string; includeInactive?: boolean }) => this.request<T.Relation[]>("GET", `${this.p(pid)}/relations`, undefined, q);
  createRelation = (pid: string, body: { type: string; sourceId: string; targetId: string; strength?: T.RelationStrength; note?: string }) =>
    this.request<T.Relation>("POST", `${this.p(pid)}/relations`, body);
  retireRelation = (pid: string, id: string, expectedVersion?: number) => this.request<void>("DELETE", `${this.p(pid)}/relations/${id}`, undefined, { expectedVersion });

  // ---- narrative versions ----
  versions = (pid: string) => this.request<T.NarrativeVersion[]>("GET", `${this.p(pid)}/narrative-versions`);
  version = (pid: string, vid: string) => this.request<T.NarrativeVersionDetail>("GET", `${this.p(pid)}/narrative-versions/${vid}`);
  createVersion = (pid: string, label: string) => this.request<T.NarrativeVersion>("POST", `${this.p(pid)}/narrative-versions`, { label });
  updateVersion = (pid: string, vid: string, body: Record<string, unknown>) => this.request<T.NarrativeVersion>("PATCH", `${this.p(pid)}/narrative-versions/${vid}`, body);
  branch = (pid: string, vid: string, label: string) => this.request<T.NarrativeVersion>("POST", `${this.p(pid)}/narrative-versions/${vid}/branch`, { label });
  addItem = (pid: string, vid: string, body: { sceneId?: string; eventId?: string; ideaId?: string; label?: string; afterItemId?: string; atStart?: boolean; sequenceId?: string; note?: string; estimatedDurationSeconds?: number; expectedVersion?: number }) =>
    this.request<T.NarrativeItem>("POST", `${this.p(pid)}/narrative-versions/${vid}/items`, body, undefined, { "Idempotency-Key": crypto.randomUUID() });
  updateItem = (pid: string, vid: string, itemId: string, body: Record<string, unknown>) =>
    this.request<T.NarrativeItem>("PATCH", `${this.p(pid)}/narrative-versions/${vid}/items/${itemId}`, body);
  removeItem = (pid: string, vid: string, itemId: string) => this.request<void>("DELETE", `${this.p(pid)}/narrative-versions/${vid}/items/${itemId}`);
  reorder = (pid: string, body: { versionId: string; itemId: string; afterItemId: string | null; expectedVersion?: number }) =>
    this.request<T.ReorderResult>("POST", `${this.p(pid)}/actions/reorder-narrative`, { ...body, idempotencyKey: crypto.randomUUID() });
  compare = (pid: string, a: string, b: string) => this.request<T.CompareResult>("GET", `${this.p(pid)}/narrative-versions/compare`, undefined, { a, b });

  // ---- canvas ----
  canvas = (pid: string, personal = false) => this.request<T.Canvas>("GET", `${this.p(pid)}/canvas`, undefined, { personal });
  saveCanvas = (pid: string, body: { nodes?: Record<string, T.CanvasNode>; frames?: T.CanvasFrame[]; viewport?: T.Canvas["viewport"]; expectedVersion?: number }, personal = false) =>
    this.request<T.Canvas>("PUT", `${this.p(pid)}/canvas`, body, { personal });

  // ---- interchange ----
  importFountain = (pid: string, file: File | Blob, fileName: string, manifest?: File | string | null, createNarrativeVersion = true) => {
    const form = new FormData();
    form.append("file", file, fileName);
    if (manifest) form.append("manifest", manifest);
    form.append("createNarrativeVersion", String(createNarrativeVersion));
    return this.request<T.ImportResult>("POST", `${this.p(pid)}/screenplay-imports`, form, undefined, { "Idempotency-Key": crypto.randomUUID() });
  };
  importRuns = (pid: string) => this.request<T.ImportRun[]>("GET", `${this.p(pid)}/import-runs`);
  exportPreview = (pid: string, body: { narrativeVersionId?: string | null; mode?: "Screenplay" | "Outline"; includeIdMarkers?: boolean }) =>
    this.request<T.FountainExport>("POST", `${this.p(pid)}/exports/fountain/preview`, body);
  exportFountain = (pid: string, body: { narrativeVersionId?: string | null; mode?: "Screenplay" | "Outline"; includeIdMarkers?: boolean }) =>
    this.request<T.FountainExport>("POST", `${this.p(pid)}/exports/fountain`, body);
  exportProject = (pid: string) => this.request<unknown>("GET", `${this.p(pid)}/export`);
  reconciliationCases = (pid: string, status?: "Open" | "Resolved") => this.request<T.ReconciliationCase[]>("GET", `${this.p(pid)}/reconciliation-cases`, undefined, { status });
  resolveCase = (pid: string, id: string, body: { resolution: "LinkExisting" | "CreateNew" | "Reject"; sceneId?: string; expectedVersion?: number }) =>
    this.request<T.ReconciliationCase>("POST", `${this.p(pid)}/reconciliation-cases/${id}/resolve`, body);
  screenplayRevisions = (pid: string) => this.request<T.ScreenplayRevision[]>("GET", `${this.p(pid)}/screenplay-revisions`);
  screenplayRevision = (pid: string, revId: string) => this.request<T.ScreenplayRevisionDetail>("GET", `${this.p(pid)}/screenplay-revisions/${revId}`);
  connections = (pid: string) => this.request<T.ConnectionInfo[]>("GET", `${this.p(pid)}/connections`);

  // ---- explorer / studio ----
  overview = (pid: string) => this.request<T.Overview>("GET", `${this.p(pid)}/overview`);
  objects = (pid: string, q?: { q?: string; type?: string; limit?: number }) => this.request<T.ObjectSummary[]>("GET", `${this.p(pid)}/objects`, undefined, q);
  object = (pid: string, id: string) => this.request<T.ObjectDetail>("GET", `${this.p(pid)}/objects/${id}`);
  provenance = (pid: string, id: string) => this.request<T.ObjectProvenance>("GET", `${this.p(pid)}/objects/${id}/provenance`);
  graph = (pid: string, root: string, depth = 2) => this.request<T.Graph>("GET", `${this.p(pid)}/graph`, undefined, { root, depth });
  audit = (pid: string, objectIdOrQuery?: string | { objectId?: string; limit?: number; action?: string; objectType?: string; actorId?: string }, limit = 100) => {
    const query = typeof objectIdOrQuery === "object" && objectIdOrQuery !== null
      ? { limit, ...objectIdOrQuery }
      : { objectId: objectIdOrQuery, limit };
    return this.request<T.AuditEntry[]>("GET", `${this.p(pid)}/audit`, undefined, query);
  };
  previewSceneChange = (pid: string, body: { sceneId: string; proposedHeading?: string; changedFields?: string[]; maxDepth?: number }) =>
    this.request<T.ImpactPreview>("POST", `${this.p(pid)}/actions/preview-scene-change`, body);
  previewObjectChange = (pid: string, body: { objectId: string; changeKind?: string; changedFields?: string[]; maxDepth?: number }) =>
    this.request<T.ImpactPreview>("POST", `${this.p(pid)}/actions/preview-object-change`, body);
  previewRevisionImpact = (pid: string, revisionId: string) => this.request<T.ImpactPreview>("POST", `${this.p(pid)}/actions/preview-revision-impact`, { revisionId });
}
