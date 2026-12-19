import { useMemo, useRef, useState } from "react";
import { client, downloadJson, type Graph } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, PageHeader, Select, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const COLORS: Record<string, string> = {
  Idea: "var(--color-kind-idea)",
  StoryEvent: "var(--color-kind-event)",
  Scene: "var(--color-kind-scene)",
  Character: "var(--color-kind-character)",
  NarrativeItem: "var(--color-kind-provisional)",
  Shot: "var(--color-accent)",
  Requirement: "var(--color-warn)",
  Resource: "var(--color-ok)",
  Take: "var(--color-kind-scene)",
  MediaAsset: "var(--color-kind-event)",
};

/** Relationship explorer (spec §38): bounded traversal, pan/zoom radial view, table equivalent, and JSON export. */
export function RelationshipsView() {
  const { pid, focus, inspect, explore, revision } = useStudio();
  const [depth, setDepth] = useState(2);
  const [typeFilter, setTypeFilter] = useState("");
  const objects = useAsync(() => client.objects(pid, { limit: 300 }), [pid, revision]);
  const graph = useAsync(() => (focus ? client.graph(pid, focus, depth) : Promise.resolve(null)), [pid, focus, depth, revision]);
  const g = graph.data;
  const edges = useMemo(() => (g?.edges ?? []).filter((e) => !typeFilter || e.type === typeFilter), [g, typeFilter]);
  const title = (id: string) => g?.nodes.find((n) => n.id === id)?.title ?? id.slice(0, 8);
  const types = [...new Set((g?.edges ?? []).map((e) => e.type))];

  return (
    <div>
      <PageHeader title="Relationship explorer" description="Traverse dependency paths around one object. Depth is bounded to keep results meaningful." actions={
        <>
          <Select aria-label="Root object" className="!w-72" value={focus ?? ""} onChange={(e) => explore(e.target.value)}>
            <option value="">Choose a root object…</option>
            {(objects.data ?? []).map((o) => <option key={o.id} value={o.id}>{o.type}: {o.title}</option>)}
          </Select>
          <Select aria-label="Depth" className="!w-28" value={depth} onChange={(e) => setDepth(Number(e.target.value))}>
            {[1, 2, 3].map((d) => <option key={d} value={d}>Depth {d}</option>)}
          </Select>
          <Select aria-label="Relation type" className="!w-44" value={typeFilter} onChange={(e) => setTypeFilter(e.target.value)}>
            <option value="">All relation types</option>
            {types.map((t) => <option key={t}>{t}</option>)}
          </Select>
          {g && (
            <Button onClick={() => downloadJson(`graph-${g.root.slice(0, 8)}-d${depth}.json`, { ...g, edges })}>
              Export JSON
            </Button>
          )}
        </>
      } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={graph.error} />
        {!focus ? <EmptyState title="Pick a root object" /> : g && (
          <>
            <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-ink-muted">
              <span>{g.nodes.length} nodes · {edges.length} edges (depth {depth})</span>
              {g.truncated && <Badge tone="warn">Result truncated at the node limit</Badge>}
            </div>
            <RadialGraph graph={{ ...g, edges }} onPick={inspect} />
            <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
              <caption className="sr-only">Edges around {title(g.root)}</caption>
              <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Source</th><th className="px-3 py-2">Relation</th><th className="px-3 py-2">Target</th><th className="px-3 py-2">Strength</th></tr></thead>
              <tbody>
                {edges.map((e) => (
                  <tr key={e.id} className="border-t border-line">
                    <td className="px-3 py-1.5"><button className="hover:underline" onClick={() => explore(e.source)}>{title(e.source)}</button></td>
                    <td className="px-3 py-1.5 font-mono text-xs">{e.type}</td>
                    <td className="px-3 py-1.5"><button className="hover:underline" onClick={() => explore(e.target)}>{title(e.target)}</button></td>
                    <td className="px-3 py-1.5">{e.strength}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </>
        )}
      </div>
    </div>
  );
}

function RadialGraph({ graph, onPick }: { graph: Graph; onPick: (id: string) => void }) {
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState({ x: 0, y: 0 });
  const drag = useRef<{ x: number; y: number; px: number; py: number } | null>(null);

  const { size, pos, presentTypes } = useMemo(() => {
    const byDepth = new Map<number, typeof graph.nodes>();
    graph.nodes.forEach((n) => byDepth.set(n.depth, [...(byDepth.get(n.depth) ?? []), n]));

    // Collision-resistant ring radii: expand ring radius whenever a ring has many nodes.
    const ringRadius = new Map<number, number>();
    let prevR = 0;
    const depths = [...byDepth.keys()].sort((a, b) => a - b);
    for (const d of depths) {
      if (d === 0) {
        ringRadius.set(0, 0);
        continue;
      }
      const count = byDepth.get(d)?.length ?? 1;
      // Ensure at least ~96px arc spacing between adjacent nodes on a ring.
      const minForCircumference = (count * 96) / (Math.PI * 2);
      const r = Math.max(prevR + 115, minForCircumference);
      ringRadius.set(d, r);
      prevR = r;
    }

    const outerR = Math.max(prevR + 80, 280);
    const sz = outerR * 2;
    const cx = sz / 2;
    const cy = sz / 2;
    const map = new Map<string, { x: number; y: number }>();

    byDepth.forEach((nodes, depth) => {
      const r = ringRadius.get(depth) ?? depth * 120;
      nodes.forEach((n, i) => {
        const a = (i / Math.max(nodes.length, 1)) * Math.PI * 2 - Math.PI / 2 + depth * 0.35;
        map.set(n.id, { x: cx + r * Math.cos(a), y: cy + r * Math.sin(a) });
      });
    });

    return { size: sz, pos: map, presentTypes: [...new Set(graph.nodes.map((n) => n.type))] };
  }, [graph.nodes]);

  const vbSize = size / zoom;
  const vbX = (size - vbSize) / 2 - pan.x;
  const vbY = (size - vbSize) / 2 - pan.y;

  return (
    <figure className="rounded-lg border border-line bg-surface">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-line px-3 py-2 text-xs">
        <div className="flex flex-wrap items-center gap-3 text-ink-muted">
          {presentTypes.map((t) => (
            <span key={t} className="inline-flex items-center gap-1">
              <span className="inline-block h-2.5 w-2.5 rounded-full" style={{ background: COLORS[t] ?? "var(--color-ink-faint)" }} />
              {t}
            </span>
          ))}
        </div>
        <div className="flex items-center gap-1">
          <Button size="sm" variant="ghost" aria-label="Zoom out" onClick={() => setZoom((z) => Math.max(0.4, +(z - 0.2).toFixed(2)))}>−</Button>
          <span className="w-12 text-center font-mono text-[11px] tabular-nums">{Math.round(zoom * 100)}%</span>
          <Button size="sm" variant="ghost" aria-label="Zoom in" onClick={() => setZoom((z) => Math.min(3, +(z + 0.2).toFixed(2)))}>+</Button>
          <Button size="sm" variant="ghost" onClick={() => { setZoom(1); setPan({ x: 0, y: 0 }); }}>Reset</Button>
        </div>
      </div>
      <div
        className="overflow-hidden cursor-grab active:cursor-grabbing"
        onWheel={(e) => {
          e.preventDefault();
          const delta = e.deltaY > 0 ? -0.12 : 0.12;
          setZoom((z) => Math.min(3, Math.max(0.4, +(z + delta).toFixed(2))));
        }}
        onPointerDown={(e) => {
          if ((e.target as HTMLElement).closest("[data-node]")) return;
          drag.current = { x: e.clientX, y: e.clientY, px: pan.x, py: pan.y };
        }}
        onPointerMove={(e) => {
          if (!drag.current) return;
          const scale = vbSize / 560;
          setPan({ x: drag.current.px + (e.clientX - drag.current.x) * scale, y: drag.current.py + (e.clientY - drag.current.y) * scale });
        }}
        onPointerUp={() => { drag.current = null; }}
        onPointerLeave={() => { drag.current = null; }}
      >
        <svg viewBox={`${vbX} ${vbY} ${vbSize} ${vbSize}`} className="mx-auto block h-[520px] w-full" role="img" aria-label="Radial relationship graph; drag to pan, scroll to zoom, or use the table below">
          {graph.edges.map((e) => {
            const a = pos.get(e.source), b = pos.get(e.target);
            if (!a || !b) return null;
            return <line key={e.id} x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke="var(--color-line-strong)" strokeWidth={1.2} strokeDasharray={e.strength === "Strict" ? undefined : "4 3"} />;
          })}
          {graph.nodes.map((n) => {
            const p = pos.get(n.id)!;
            return (
              <g
                key={n.id}
                data-node
                tabIndex={0}
                role="button"
                aria-label={`${n.type}: ${n.title}`}
                transform={`translate(${p.x},${p.y})`}
                className="cursor-pointer focus:outline-none"
                onClick={() => onPick(n.id)}
                onKeyDown={(e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); onPick(n.id); } }}
              >
                <circle r={n.depth === 0 ? 13 : 8.5} fill={COLORS[n.type] ?? "var(--color-ink-faint)"} stroke="var(--color-canvas)" strokeWidth={3} />
                <text y={n.depth === 0 ? 27 : 21} textAnchor="middle" fontSize="11" fill="var(--color-ink)">{n.title.length > 24 ? n.title.slice(0, 23) + "…" : n.title}</text>
              </g>
            );
          })}
        </svg>
      </div>
    </figure>
  );
}
