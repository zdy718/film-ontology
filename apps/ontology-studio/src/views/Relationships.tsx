import { useMemo, useState } from "react";
import { client, type Graph } from "@filmos/ontology-sdk";
import { Badge, EmptyState, ErrorBanner, PageHeader, Select, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const COLORS: Record<string, string> = {
  Idea: "var(--color-kind-idea)", StoryEvent: "var(--color-kind-event)", Scene: "var(--color-kind-scene)",
  Character: "var(--color-kind-character)", NarrativeItem: "var(--color-kind-provisional)",
};

/** Relationship explorer (spec §38): bounded traversal, with a table equivalent of the picture. */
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
        </>
      } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={graph.error} />
        {!focus ? <EmptyState title="Pick a root object" /> : g && (
          <>
            {g.truncated && <Badge tone="warn">Result truncated at the node limit</Badge>}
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
  const size = 560, cx = size / 2, cy = size / 2;
  const pos = new Map<string, { x: number; y: number }>();
  const byDepth = new Map<number, typeof graph.nodes>();
  graph.nodes.forEach((n) => byDepth.set(n.depth, [...(byDepth.get(n.depth) ?? []), n]));
  byDepth.forEach((nodes, depth) => nodes.forEach((n, i) => {
    const r = depth * 110;
    const a = (i / Math.max(nodes.length, 1)) * Math.PI * 2 + depth * 0.4;
    pos.set(n.id, { x: cx + r * Math.cos(a), y: cy + r * Math.sin(a) });
  }));
  return (
    <figure className="overflow-auto rounded-lg border border-line bg-surface">
      <svg viewBox={`0 0 ${size} ${size}`} className="mx-auto block h-[560px] w-full max-w-[560px]" role="img" aria-label="Radial relationship graph; the table below lists the same edges">
        {graph.edges.map((e) => {
          const a = pos.get(e.source), b = pos.get(e.target);
          if (!a || !b) return null;
          return <line key={e.id} x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke="var(--color-line-strong)" strokeDasharray={e.strength === "Strict" ? undefined : "4 3"} />;
        })}
        {graph.nodes.map((n) => {
          const p = pos.get(n.id)!;
          return (
            <g key={n.id} transform={`translate(${p.x},${p.y})`} className="cursor-pointer" onClick={() => onPick(n.id)}>
              <circle r={n.depth === 0 ? 12 : 8} fill={COLORS[n.type] ?? "var(--color-ink-faint)"} stroke="var(--color-canvas)" strokeWidth={3} />
              <text y={n.depth === 0 ? 26 : 20} textAnchor="middle" fontSize="10" fill="var(--color-ink)">{n.title.length > 22 ? n.title.slice(0, 21) + "…" : n.title}</text>
            </g>
          );
        })}
      </svg>
    </figure>
  );
}
