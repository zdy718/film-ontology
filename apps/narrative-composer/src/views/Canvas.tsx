import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  Background, Controls, Handle, MiniMap, Position, ReactFlow, ReactFlowProvider, applyNodeChanges, useReactFlow,
  type Connection, type Edge, type Node, type NodeChange, type NodeProps, type Viewport,
} from "@xyflow/react";
import "@xyflow/react/dist/style.css";
import { ApiError, client, type Canvas, type CanvasFrame, type ObjectType, type RelationStrength, type RelationType } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, TextInput, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

interface CardData extends Record<string, unknown> { title: string; kind: string; type: ObjectType; subtitle?: string | null }
interface FrameData extends Record<string, unknown> { frame: CanvasFrame; onToggleCollapse: (id: string) => void; onDelete: (id: string) => void; editable: boolean }
type FlowNode = Node<CardData, "card"> | Node<FrameData, "frame">;

const COLUMN: Record<string, number> = { Idea: 0, StoryEvent: 1, Scene: 2, Character: 3 };
const KIND: Record<string, string> = { Idea: "idea", StoryEvent: "event", Scene: "scene", Character: "character" };

/**
 * Spatial thinking surface (spec §5 Canvas mode) with persisted CanvasFrames, viewport persistence,
 * and keyboard/form link creation equivalent (WCAG 2.2 AA).
 */
export function CanvasView() {
  return <ReactFlowProvider><CanvasInner /></ReactFlowProvider>;
}

function CanvasInner() {
  const { pid, canEdit, revision, changed, select } = useComposer();
  const announce = useAnnounce();
  const rf = useReactFlow();
  const [personal, setPersonal] = useState(false);
  const [flowMode, setFlowMode] = useState<"light" | "dark">(() =>
    document.documentElement.dataset.theme === "dark" || document.documentElement.dataset.theme === "high-contrast" ? "dark" : "light",
  );
  useEffect(() => {
    const sync = () => {
      const t = document.documentElement.dataset.theme;
      setFlowMode(t === "dark" || t === "high-contrast" ? "dark" : "light");
    };
    const obs = new MutationObserver(sync);
    obs.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
    return () => obs.disconnect();
  }, []);
  const data = useAsync(async () => {
    const [ideas, events, scenes, characters, relations, canvas, types] = await Promise.all([
      client.ideas(pid), client.events(pid), client.scenes(pid), client.characters(pid), client.relations(pid), client.canvas(pid, personal), client.relationTypes(),
    ]);
    return { ideas: ideas.filter((i) => i.status !== "Archived"), events, scenes, characters, relations, canvas, types };
  }, [pid, revision, personal]);

  const [nodes, setNodes] = useState<FlowNode[]>([]);
  const [frames, setFrames] = useState<CanvasFrame[]>([]);
  const [viewport, setViewport] = useState<Viewport>({ x: 0, y: 0, zoom: 1 });
  const [error, setError] = useState<unknown>(null);
  const [pending, setPending] = useState<Connection | null>(null);
  const [frameDrawer, setFrameDrawer] = useState(false);
  const [linkDrawer, setLinkDrawer] = useState(false);
  const canvasRef = useRef<Canvas | null>(null);
  const saveTimer = useRef<number | undefined>(undefined);
  const framesRef = useRef<CanvasFrame[]>([]);
  const viewportRef = useRef<Viewport>({ x: 0, y: 0, zoom: 1 });
  const rfRef = useRef(rf);
  framesRef.current = frames;
  viewportRef.current = viewport;
  rfRef.current = rf;
  const reload = data.reload;

  useEffect(() => () => window.clearTimeout(saveTimer.current), []);

  const persist = useCallback((nextNodes: FlowNode[], nextFrames = framesRef.current, nextViewport = viewportRef.current) => {
    window.clearTimeout(saveTimer.current);
    saveTimer.current = window.setTimeout(async () => {
      const c = canvasRef.current;
      if (!c) return;
      const cardNodes = nextNodes.filter((n): n is Node<CardData, "card"> => n.type === "card");
      const positions = Object.fromEntries(cardNodes.map((n) => [n.id, { x: Math.round(n.position.x), y: Math.round(n.position.y) }]));
      const framePosMap = new Map(nextNodes.filter((n) => n.type === "frame").map((n) => [n.id.replace(/^frame:/, ""), n.position]));
      const syncedFrames = nextFrames.map((fr) => {
        const pos = framePosMap.get(fr.id);
        return pos ? { ...fr, x: Math.round(pos.x), y: Math.round(pos.y) } : fr;
      });
      try {
        canvasRef.current = await client.saveCanvas(pid, {
          nodes: positions,
          frames: syncedFrames,
          viewport: { x: Math.round(nextViewport.x), y: Math.round(nextViewport.y), zoom: Number(nextViewport.zoom.toFixed(2)) },
          expectedVersion: c.version,
        }, personal);
      } catch (e) {
        if (e instanceof ApiError && e.status === 409) { announce("Canvas changed elsewhere; reloaded."); reload(); }
        else setError(e);
      }
    }, 600);
  }, [pid, personal, announce, reload]);

  const toggleFrameCollapse = useCallback((frameId: string) => {
    setFrames((prev) => {
      const nextFrames = prev.map((f) => (f.id === frameId ? { ...f, collapsed: !f.collapsed } : f));
      setNodes((ns) => {
        const updated = ns.map((n) => (n.type === "frame" && n.id === `frame:${frameId}` ? { ...n, data: { ...n.data, frame: nextFrames.find((x) => x.id === frameId)! } } : n));
        persist(updated, nextFrames);
        return updated;
      });
      return nextFrames;
    });
  }, [persist]);

  const deleteFrame = useCallback((frameId: string) => {
    setFrames((prev) => {
      const nextFrames = prev.filter((f) => f.id !== frameId);
      setNodes((ns) => {
        const updated = ns.filter((n) => n.id !== `frame:${frameId}`);
        persist(updated, nextFrames);
        return updated;
      });
      return nextFrames;
    });
    announce("Frame removed");
  }, [persist, announce]);

  const toggleRef = useRef(toggleFrameCollapse);
  const deleteRef = useRef(deleteFrame);
  toggleRef.current = toggleFrameCollapse;
  deleteRef.current = deleteFrame;

  useEffect(() => {
    if (!data.data) return;
    canvasRef.current = data.data.canvas;
    const saved = data.data.canvas.nodes ?? {};
    const loadedFrames = data.data.canvas.frames ?? [];
    setFrames(loadedFrames);
    const vp = data.data.canvas.viewport;
    if (vp && vp.zoom > 0 && (vp.x !== 0 || vp.y !== 0 || vp.zoom !== 1)) {
      setViewport(vp);
      try { rfRef.current.setViewport(vp); } catch { /* ignore if flow not mounted yet */ }
    }
    const rowCount: Record<string, number> = {};
    const mk = (id: string, type: ObjectType, title: string, subtitle?: string | null): Node<CardData, "card"> => {
      const col = COLUMN[type] ?? 0;
      const row = (rowCount[type] = (rowCount[type] ?? 0) + 1) - 1;
      const pos = saved[id] ?? { x: col * 280, y: row * 110 };
      return { id, position: { x: pos.x, y: pos.y }, data: { title, kind: KIND[type] ?? "idea", type, subtitle }, type: "card", deletable: false, zIndex: 10 };
    };
    const frameNodes: Node<FrameData, "frame">[] = loadedFrames.map((fr) => ({
      id: `frame:${fr.id}`,
      type: "frame",
      position: { x: fr.x, y: fr.y },
      data: {
        frame: fr,
        onToggleCollapse: (id: string) => toggleRef.current(id),
        onDelete: (id: string) => deleteRef.current(id),
        editable: canEdit || personal,
      },
      zIndex: 0,
      deletable: false,
    }));
    setNodes([
      ...frameNodes,
      ...data.data.ideas.map((i) => mk(i.id, "Idea", i.title, i.visibility === "Private" ? "🔒 private" : i.kindSuggestion)),
      ...data.data.events.map((e) => mk(e.id, "StoryEvent", e.title, e.earliestLabel)),
      ...data.data.scenes.map((s) => mk(s.id, "Scene", s.title, s.heading)),
      ...data.data.characters.map((c) => mk(c.id, "Character", c.name)),
    ]);
  }, [data.data, canEdit, personal]);

  const cardNodes = useMemo(() => nodes.filter((n): n is Node<CardData, "card"> => n.type === "card"), [nodes]);
  const ids = useMemo(() => new Set(cardNodes.map((n) => n.id)), [cardNodes]);
  const edges: Edge[] = useMemo(() => (data.data?.relations ?? [])
    .filter((r) => ids.has(r.sourceId) && ids.has(r.targetId))
    .map((r) => ({
      id: r.id, source: r.sourceId, target: r.targetId, label: r.type.toLowerCase().replace(/_/g, " "),
      animated: r.status === "Proposed", style: r.strength !== "Strict" ? { strokeDasharray: "5 4" } : undefined,
      data: { version: r.version },
    })), [data.data, ids]);

  const onNodesChange = (changes: NodeChange<FlowNode>[]) => {
    setNodes((ns) => {
      const next = applyNodeChanges(changes, ns);
      if (changes.some((c) => c.type === "position" && c.dragging === false) && (canEdit || personal)) persist(next);
      return next;
    });
  };

  const typeOf = (id: string) => cardNodes.find((n) => n.id === id)?.data.type;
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

  const addFrame = (title: string, width: number, height: number) => {
    const fr: CanvasFrame = { id: crypto.randomUUID(), title, x: 40, y: 40, width, height, collapsed: false };
    const nextFrames = [...frames, fr];
    setFrames(nextFrames);
    const fNode: Node<FrameData, "frame"> = {
      id: `frame:${fr.id}`,
      type: "frame",
      position: { x: fr.x, y: fr.y },
      data: {
        frame: fr,
        onToggleCollapse: (id: string) => toggleRef.current(id),
        onDelete: (id: string) => deleteRef.current(id),
        editable: canEdit || personal,
      },
      zIndex: 0,
      deletable: false,
    };
    setNodes((ns) => {
      const next = [fNode, ...ns];
      persist(next, nextFrames);
      return next;
    });
    setFrameDrawer(false);
    announce(`Frame “${title}” added`);
  };

  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title="Canvas"
        description="Drag cards and frames to think spatially and connect them with typed links. Moving a card never changes narrative order."
        actions={
          <>
            <Select aria-label="Layout" className="!w-44" value={personal ? "personal" : "shared"} onChange={(e) => setPersonal(e.target.value === "personal")}>
              <option value="shared">Shared layout</option>
              <option value="personal">My personal layout</option>
            </Select>
            {(canEdit || personal) && <Button size="sm" onClick={() => setFrameDrawer(true)}>+ Frame</Button>}
            {canEdit && <Button size="sm" onClick={() => setLinkDrawer(true)}>+ Link objects</Button>}
            <Button size="sm" variant="ghost" onClick={() => data.reload()}>Refresh</Button>
          </>
        }
      />
      <div className="px-6 pt-3"><ErrorBanner error={error ?? data.error} onDismiss={() => setError(null)} /></div>
      {pending && (
        <div role="dialog" aria-label="Choose link type" className="mx-6 mt-3 flex flex-wrap items-center gap-2 border border-accent bg-accent-soft p-3 text-sm">
          <span>Link <strong>{cardNodes.find((n) => n.id === pending.source)?.data.title}</strong> → <strong>{cardNodes.find((n) => n.id === pending.target)?.data.title}</strong> as:</span>
          {allowed.length === 0 ? <span className="text-danger">No registered relation type accepts these endpoints.</span> :
            allowed.map((t) => <Button key={t.name} size="sm" title={t.description} onClick={() => createLink(t.name)}>{t.name.toLowerCase().replace(/_/g, " ")}</Button>)}
          <Button size="sm" variant="ghost" onClick={() => setPending(null)}>Cancel</Button>
        </div>
      )}
      <div className="m-6 mt-3 min-h-[480px] flex-1 overflow-hidden border border-line bg-surface" aria-label="Canvas. A keyboard equivalent for links is available via Link objects and Inspector.">
        <ReactFlow
          colorMode={flowMode}
          nodes={nodes}
          edges={edges}
          nodeTypes={nodeTypes}
          onNodesChange={onNodesChange}
          onConnect={(c) => canEdit && !c.source?.startsWith("frame:") && !c.target?.startsWith("frame:") && setPending(c)}
          onNodeClick={(_, n) => n.type === "card" && select({ id: n.id, type: n.data.type })}
          onMoveEnd={(_, vp) => { setViewport(vp); if (canEdit || personal) persist(nodes, framesRef.current, vp); }}
          onEdgesDelete={(es) => es.forEach((e) => void client.retireRelation(pid, e.id, (e.data as { version: number }).version).then(changed, setError))}
          nodesConnectable={canEdit}
          edgesFocusable
          fitView={!(data.data?.canvas.viewport && (data.data.canvas.viewport.x !== 0 || data.data.canvas.viewport.y !== 0 || data.data.canvas.viewport.zoom !== 1))}
          minZoom={0.2}
          deleteKeyCode={canEdit ? ["Delete", "Backspace"] : null}
        >
          <Background gap={24} />
          <MiniMap pannable zoomable />
          <Controls />
        </ReactFlow>
      </div>
      <p className="px-6 pb-4 text-xs text-ink-muted">
        Drag from a card's right edge to link, or use <strong>+ Link objects</strong> for keyboard linking. Select a link and press Delete to retire it. <Badge>dashed</Badge> = non-strict, animated = proposed.
      </p>

      {frameDrawer && <AddFrameDrawer onAdd={addFrame} onClose={() => setFrameDrawer(false)} />}
      {linkDrawer && data.data && (
        <KeyboardLinkDrawer
          pid={pid}
          cards={cardNodes}
          types={data.data.types}
          onLinked={() => { setLinkDrawer(false); announce("Relation created"); changed(); }}
          onClose={() => setLinkDrawer(false)}
        />
      )}
    </div>
  );
}

function AddFrameDrawer({ onAdd, onClose }: { onAdd: (title: string, width: number, height: number) => void; onClose: () => void }) {
  const [title, setTitle] = useState("Act I");
  const [w, setW] = useState(520);
  const [h, setH] = useState(320);
  return (
    <Drawer title="New canvas frame" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={!title.trim()} onClick={() => onAdd(title.trim(), Math.max(200, w), Math.max(120, h))}>Add frame</Button></>}>
      <Field label="Frame title"><TextInput value={title} onChange={(e) => setTitle(e.target.value)} /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Width (px)"><TextInput type="number" min={200} max={2000} value={w} onChange={(e) => setW(Number(e.target.value))} /></Field>
        <Field label="Height (px)"><TextInput type="number" min={120} max={2000} value={h} onChange={(e) => setH(Number(e.target.value))} /></Field>
      </div>
    </Drawer>
  );
}

function KeyboardLinkDrawer({ pid, cards, types, onLinked, onClose }: {
  pid: string; cards: Node<CardData, "card">[]; types: RelationType[]; onLinked: () => void; onClose: () => void;
}) {
  const [src, setSrc] = useState("");
  const [type, setType] = useState("");
  const [dst, setDst] = useState("");
  const [strength, setStrength] = useState<RelationStrength>("Strict");
  const [error, setError] = useState<unknown>(null);

  const srcType = cards.find((c) => c.id === src)?.data.type;
  const validTypes = srcType ? types.filter((t) => t.sourceTypes.includes(srcType)) : [];
  const def = validTypes.find((t) => t.name === type);
  const validTargets = cards.filter((c) => c.id !== src && (!def || def.targetTypes.includes(c.data.type)));

  const submit = async () => {
    try {
      await client.createRelation(pid, { type, sourceId: src, targetId: dst, strength });
      onLinked();
    } catch (e) { setError(e); }
  };

  return (
    <Drawer title="Link two objects" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={!src || !type || !dst} onClick={submit}>Create link</Button></>}>
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      <Field label="From object">
        <Select value={src} onChange={(e) => { setSrc(e.target.value); setType(""); setDst(""); }}>
          <option value="">Choose source…</option>
          {cards.map((c) => <option key={c.id} value={c.id}>[{c.data.type}] {c.data.title}</option>)}
        </Select>
      </Field>
      <Field label="Relation">
        <Select value={type} disabled={!src} onChange={(e) => { setType(e.target.value); setDst(""); }}>
          <option value="">Choose relation…</option>
          {validTypes.map((t) => <option key={t.name} value={t.name}>{t.name.toLowerCase().replace(/_/g, " ")}</option>)}
        </Select>
      </Field>
      <Field label="To object">
        <Select value={dst} disabled={!type} onChange={(e) => setDst(e.target.value)}>
          <option value="">Choose target…</option>
          {validTargets.map((c) => <option key={c.id} value={c.id}>[{c.data.type}] {c.data.title}</option>)}
        </Select>
      </Field>
      <Field label="Strength">
        <Select value={strength} onChange={(e) => setStrength(e.target.value as RelationStrength)}>
          <option value="Strict">Strict</option>
          <option value="NonStrict">Non-strict</option>
          <option value="Ambiguous">Ambiguous</option>
        </Select>
      </Field>
    </Drawer>
  );
}

function FrameNode({ data }: NodeProps<Node<FrameData, "frame">>) {
  const { frame, onToggleCollapse, onDelete, editable } = data;
  return (
    <div
      className="rounded-sm border border-dashed border-line-strong bg-accent-soft/30"
      style={{ width: frame.width, height: frame.collapsed ? 34 : frame.height }}
    >
      <div className="flex items-center justify-between border-b border-line bg-surface/95 px-2.5 py-1 text-[11px]">
        <span className="section-label text-ink">{frame.title}</span>
        {editable && (
          <div className="flex items-center gap-2 text-ink-faint">
            <button type="button" onClick={() => onToggleCollapse(frame.id)} className="cursor-pointer hover:text-ink">{frame.collapsed ? "expand" : "collapse"}</button>
            <button type="button" onClick={() => onDelete(frame.id)} className="cursor-pointer hover:text-danger">×</button>
          </div>
        )}
      </div>
    </div>
  );
}

function Card({ data, selected }: NodeProps<Node<CardData, "card">>) {
  return (
    <div className={`w-56 rounded-sm border bg-surface px-3 py-2 shadow-xs transition-colors ${selected ? "border-accent ring-1 ring-accent/30" : "border-line-strong hover:border-ink"}`}
      style={{ borderLeft: `3px solid var(--color-kind-${data.kind})` }}>
      <Handle type="target" position={Position.Left} />
      <p className="font-mono text-[10px] font-medium lowercase tracking-wide" style={{ color: `var(--color-kind-${data.kind})` }}>{data.kind}</p>
      <p className="truncate text-[13px] font-medium text-ink">{data.title}</p>
      {data.subtitle && <p className="truncate font-mono text-[11px] text-ink-muted">{data.subtitle}</p>}
      <Handle type="source" position={Position.Right} />
    </div>
  );
}
const nodeTypes = { card: Card, frame: FrameNode };
