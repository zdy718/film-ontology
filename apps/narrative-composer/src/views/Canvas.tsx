import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  Background, Controls, Handle, MiniMap, Position, ReactFlow, ReactFlowProvider, applyNodeChanges,
  type Connection, type Edge, type Node, type NodeChange, type NodeProps,
} from "@xyflow/react";
import "@xyflow/react/dist/style.css";
import { ApiError, client, type Canvas, type ObjectType, type RelationType } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, PageHeader, Select, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

interface CardData extends Record<string, unknown> { title: string; kind: string; type: ObjectType; subtitle?: string | null }

const COLUMN: Record<string, number> = { Idea: 0, StoryEvent: 1, Scene: 2, Character: 3 };
const KIND: Record<string, string> = { Idea: "idea", StoryEvent: "event", Scene: "scene", Character: "character" };

/**
 * Spatial thinking surface (spec §5 Canvas mode). Coordinates are presentation only: moving a card never changes
 * narrative order or chronology. Every operation here also has a list equivalent (Inbox, Structure, Chronology, Inspector).
 */
export function CanvasView() {
  return <ReactFlowProvider><CanvasInner /></ReactFlowProvider>;
}

function CanvasInner() {
  const { pid, canEdit, revision, changed, select } = useComposer();
  const announce = useAnnounce();
  const [personal, setPersonal] = useState(false);
  const data = useAsync(async () => {
    const [ideas, events, scenes, characters, relations, canvas, types] = await Promise.all([
      client.ideas(pid), client.events(pid), client.scenes(pid), client.characters(pid), client.relations(pid), client.canvas(pid, personal), client.relationTypes(),
    ]);
    return { ideas: ideas.filter((i) => i.status !== "Archived"), events, scenes, characters, relations, canvas, types };
  }, [pid, revision, personal]);
  const [nodes, setNodes] = useState<Node<CardData>[]>([]);
  const [error, setError] = useState<unknown>(null);
  const [pending, setPending] = useState<Connection | null>(null);
  const canvasRef = useRef<Canvas | null>(null);
  const saveTimer = useRef<number | undefined>(undefined);

  useEffect(() => {
    if (!data.data) return;
    canvasRef.current = data.data.canvas;
    const saved = data.data.canvas.nodes;
    const rowCount: Record<string, number> = {};
    const mk = (id: string, type: ObjectType, title: string, subtitle?: string | null): Node<CardData> => {
      const col = COLUMN[type] ?? 0;
      const row = (rowCount[type] = (rowCount[type] ?? 0) + 1) - 1;
      const pos = saved[id] ?? { x: col * 280, y: row * 110 };
      return { id, position: { x: pos.x, y: pos.y }, data: { title, kind: KIND[type] ?? "idea", type, subtitle }, type: "card", deletable: false };
    };
    setNodes([
      ...data.data.ideas.map((i) => mk(i.id, "Idea", i.title, i.visibility === "Private" ? "🔒 private" : i.kindSuggestion)),
      ...data.data.events.map((e) => mk(e.id, "StoryEvent", e.title, e.earliestLabel)),
      ...data.data.scenes.map((s) => mk(s.id, "Scene", s.title, s.heading)),
      ...data.data.characters.map((c) => mk(c.id, "Character", c.name)),
    ]);
  }, [data.data]);

  const ids = useMemo(() => new Set(nodes.map((n) => n.id)), [nodes]);
  const edges: Edge[] = useMemo(() => (data.data?.relations ?? [])
    .filter((r) => ids.has(r.sourceId) && ids.has(r.targetId))
    .map((r) => ({
      id: r.id, source: r.sourceId, target: r.targetId, label: r.type.toLowerCase().replace(/_/g, " "),
      animated: r.status === "Proposed", style: r.strength !== "Strict" ? { strokeDasharray: "5 4" } : undefined,
      data: { version: r.version },
    })), [data.data, ids]);

  const persist = useCallback((next: Node<CardData>[]) => {
    window.clearTimeout(saveTimer.current);
    saveTimer.current = window.setTimeout(async () => {
      const c = canvasRef.current;
      if (!c) return;
      const positions = Object.fromEntries(next.map((n) => [n.id, { x: Math.round(n.position.x), y: Math.round(n.position.y) }]));
      try {
        canvasRef.current = await client.saveCanvas(pid, { nodes: positions, expectedVersion: c.version }, personal);
      } catch (e) {
        if (e instanceof ApiError && e.status === 409) { announce("Canvas changed elsewhere; reloaded."); data.reload(); }
        else setError(e);
      }
    }, 600);
  }, [pid, personal, announce, data]);

  const onNodesChange = (changes: NodeChange<Node<CardData>>[]) => {
    setNodes((ns) => {
      const next = applyNodeChanges(changes, ns);
      if (changes.some((c) => c.type === "position" && c.dragging === false) && (canEdit || personal)) persist(next);
      return next;
    });
  };

  const typeOf = (id: string) => nodes.find((n) => n.id === id)?.data.type;
  const allowed: RelationType[] = pending && data.data
    ? data.data.types.filter((t) => t.sourceTypes.includes(typeOf(pending.source!)!) && t.targetTypes.includes(typeOf(pending.target!)!))
    : [];

  const createLink = async (type: string) => {
    if (!pending?.source || !pending.target) return;
    try {
      await client.createRelation(pid, { type, sourceId: pending.source, targetId: pending.target });
      announce(`Linked with ${type}`);
      changed();
    } catch (e) { setError(e); }
    setPending(null);
  };

  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title="Canvas"
        description="Drag cards to think spatially and connect them with typed links. Moving a card never changes narrative order."
        actions={
          <>
            <Select aria-label="Layout" className="!w-48" value={personal ? "personal" : "shared"} onChange={(e) => setPersonal(e.target.value === "personal")}>
              <option value="shared">Shared layout</option>
              <option value="personal">My personal layout</option>
            </Select>
            <Button variant="ghost" onClick={() => data.reload()}>Refresh</Button>
          </>
        }
      />
      <div className="px-6 pt-3"><ErrorBanner error={error ?? data.error} onDismiss={() => setError(null)} /></div>
      {pending && (
        <div role="dialog" aria-label="Choose link type" className="mx-6 mt-3 flex flex-wrap items-center gap-2 rounded-lg border border-accent bg-accent-soft p-3 text-sm">
          <span>Link <strong>{nodes.find((n) => n.id === pending.source)?.data.title}</strong> → <strong>{nodes.find((n) => n.id === pending.target)?.data.title}</strong> as:</span>
          {allowed.length === 0 ? <span className="text-danger">No registered relation type accepts these endpoints.</span> :
            allowed.map((t) => <Button key={t.name} size="sm" title={t.description} onClick={() => createLink(t.name)}>{t.name.toLowerCase().replace(/_/g, " ")}</Button>)}
          <Button size="sm" variant="ghost" onClick={() => setPending(null)}>Cancel</Button>
        </div>
      )}
      <div className="m-6 mt-3 min-h-[480px] flex-1 overflow-hidden rounded-lg border border-line bg-surface" aria-label="Canvas. A list equivalent is available in the Inbox, Structure and Chronology views.">
        <ReactFlow
          colorMode="dark"
          nodes={nodes}
          edges={edges}
          nodeTypes={nodeTypes}
          onNodesChange={onNodesChange}
          onConnect={(c) => canEdit && setPending(c)}
          onNodeClick={(_, n) => select({ id: n.id, type: n.data.type })}
          onEdgesDelete={(es) => es.forEach((e) => void client.retireRelation(pid, e.id, (e.data as { version: number }).version).then(changed, setError))}
          nodesConnectable={canEdit}
          edgesFocusable
          fitView
          minZoom={0.2}
          deleteKeyCode={canEdit ? ["Delete", "Backspace"] : null}
        >
          <Background gap={24} />
          <MiniMap pannable zoomable />
          <Controls />
        </ReactFlow>
      </div>
      <p className="px-6 pb-4 text-xs text-ink-muted">
        Drag from a card's right edge to another card to link them. Select a link and press Delete to retire it. <Badge>dashed</Badge> = non-strict, animated = proposed.
      </p>
    </div>
  );
}

function Card({ data, selected }: NodeProps<Node<CardData>>) {
  return (
    <div className={`w-56 border bg-canvas px-3 py-2 ${selected ? "border-ink" : "border-line-strong hover:border-ink-faint"}`}
      style={{ borderLeft: `2px solid var(--color-kind-${data.kind})` }}>
      <Handle type="target" position={Position.Left} />
      <p className="text-[10px] lowercase tracking-wide" style={{ color: `var(--color-kind-${data.kind})` }}>{data.kind}</p>
      <p className="truncate text-[13px] text-ink">{data.title}</p>
      {data.subtitle && <p className="truncate font-mono text-[11px] text-ink-muted">{data.subtitle}</p>}
      <Handle type="source" position={Position.Right} />
    </div>
  );
}
const nodeTypes = { card: Card };
