import { useEffect, useState } from "react";
import { client, downloadCsv, downloadJson, type ObjectType } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, KindTag, PageHeader, Select, TextInput, cx, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const TYPES: ObjectType[] = [
  "Idea",
  "StoryEvent",
  "Scene",
  "Character",
  "Sequence",
  "NarrativeVersion",
  "ScreenplayRevision",
  "Requirement",
  "Shot",
  "Resource",
  "Take",
  "MediaAsset",
];

/** Object explorer (spec §38): search typed objects, inspect fields, links and source revisions. */
export function ObjectsView() {
  const { pid, focus, inspect, explore, revision } = useStudio();
  const [q, setQ] = useState("");
  const [type, setType] = useState<string>("");
  const [debounced, setDebounced] = useState("");
  useEffect(() => { const t = setTimeout(() => setDebounced(q), 250); return () => clearTimeout(t); }, [q]);
  const list = useAsync(() => client.objects(pid, { q: debounced || undefined, type: type || undefined, limit: 300 }), [pid, debounced, type, revision]);
  const detail = useAsync(() => (focus ? client.object(pid, focus) : Promise.resolve(null)), [pid, focus, revision]);
  const prov = useAsync(() => (focus ? client.provenance(pid, focus) : Promise.resolve(null)), [pid, focus, revision]);

  const exportCsv = () => {
    const rows = (list.data ?? []).map((o) => [o.id, o.type, o.title, o.subtitle ?? "", o.status ?? "", o.retired ? "Yes" : "No", o.updatedAt]);
    downloadCsv("ontology-objects.csv", [["ID", "Type", "Title", "Subtitle", "Status", "Retired", "Updated At"], ...rows]);
  };

  return (
    <div className="flex h-full flex-col">
      <PageHeader title="Object explorer" description="Every canonical object, whichever tool authored it."
        actions={
          <>
            <Button onClick={exportCsv} disabled={!list.data?.length}>Export CSV</Button>
            <Button onClick={() => downloadJson("ontology-objects.json", list.data ?? [])} disabled={!list.data?.length}>Export JSON</Button>
          </>
        } />
      <div className="grid min-h-0 flex-1 gap-0 lg:grid-cols-[minmax(320px,420px)_1fr]">
        <div className="flex min-h-0 flex-col border-r border-line">
          <div className="flex gap-2 border-b border-line p-3">
            <TextInput aria-label="Search objects" placeholder="Search title, heading or id…" value={q} onChange={(e) => setQ(e.target.value)} />
            <Select aria-label="Type" className="!w-40" value={type} onChange={(e) => setType(e.target.value)}>
              <option value="">All types</option>
              {TYPES.map((t) => <option key={t}>{t}</option>)}
            </Select>
          </div>
          <ErrorBanner error={list.error} />
          <ul className="min-h-0 flex-1 overflow-y-auto" aria-label="Objects">
            {(list.data ?? []).map((o) => (
              <li key={o.id}>
                <button onClick={() => inspect(o.id)} aria-current={focus === o.id}
                  className={cx("w-full border-b border-line px-3 py-2 text-left hover:bg-sunken", focus === o.id && "bg-accent-soft")}>
                  <div className="flex items-center gap-2"><KindTag kind={o.type === "StoryEvent" ? "event" : o.type.toLowerCase()} />{o.retired && <Badge tone="danger">retired</Badge>}{o.status && <Badge>{o.status}</Badge>}</div>
                  <p className="truncate text-sm font-medium">{o.title}</p>
                  {o.subtitle && <p className="truncate font-mono text-xs text-ink-muted">{o.subtitle}</p>}
                </button>
              </li>
            ))}
            {list.data?.length === 0 && <li className="p-4 text-sm text-ink-muted">No matches.</li>}
          </ul>
        </div>
        <div className="min-h-0 overflow-y-auto p-6">
          {!focus ? <EmptyState title="Select an object">Its fields, links, provenance and history appear here.</EmptyState> : (
            <>
              <ErrorBanner error={detail.error} />
              {detail.data && (
                <div className="space-y-6">
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div>
                      <KindTag kind={detail.data.summary.type === "StoryEvent" ? "event" : detail.data.summary.type.toLowerCase()} />
                      <h2 className="text-[22px] font-medium tracking-[-0.02em]">{detail.data.summary.title}</h2>
                      <p className="font-mono text-xs text-ink-faint">{detail.data.summary.id}</p>
                    </div>
                    <div className="flex gap-2">
                      <Button onClick={() => downloadJson(`object-${detail.data!.summary.id.slice(0, 8)}.json`, { ...detail.data, provenance: prov.data })}>Export JSON</Button>
                      <Button onClick={() => explore(detail.data!.summary.id)}>Explore relationships →</Button>
                    </div>
                  </div>

                  <section>
                    <h3 className="section-label mb-3">Links ({detail.data.links.length})</h3>
                    <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
                      <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Relation</th><th className="px-3 py-2">Object</th><th className="px-3 py-2">Strength</th><th className="px-3 py-2">Status</th><th className="px-3 py-2">Origin</th></tr></thead>
                      <tbody>
                        {detail.data.links.map((l) => (
                          <tr key={l.relationId} className="border-t border-line">
                            <td className="px-3 py-1.5"><span className="text-ink-faint">{l.direction === "outgoing" ? "→" : "←"}</span> {l.label}</td>
                            <td className="px-3 py-1.5"><button className="hover:underline" onClick={() => inspect(l.other.id)}>{l.other.title}</button> <span className="text-xs text-ink-muted">{l.other.type}</span></td>
                            <td className="px-3 py-1.5">{l.strength}</td>
                            <td className="px-3 py-1.5">{l.status}</td>
                            <td className="px-3 py-1.5">{l.origin}</td>
                          </tr>
                        ))}
                        {detail.data.links.length === 0 && <tr><td className="px-3 py-2 text-ink-muted" colSpan={5}>No links.</td></tr>}
                      </tbody>
                    </table>
                  </section>

                  <section>
                    <h3 className="section-label mb-3">Provenance</h3>
                    {prov.data?.origin === "native" ? <p className="text-sm text-ink-muted">Authored natively; there is no external source evidence.</p> : (
                      <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-xs">
                        <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">When</th><th className="px-3 py-2">Source</th><th className="px-3 py-2">SHA-256</th><th className="px-3 py-2">Match</th><th className="px-3 py-2">Fields</th><th className="px-3 py-2">Versions</th></tr></thead>
                        <tbody>
                          {(prov.data?.records ?? []).map((r) => (
                            <tr key={r.id} className="border-t border-line align-top">
                              <td className="px-3 py-1.5">{formatTime(r.recordedAt)}</td>
                              <td className="px-3 py-1.5">{r.fileName ?? "—"}<br /><span className="text-ink-muted">{JSON.stringify(r.evidence)}</span></td>
                              <td className="px-3 py-1.5 font-mono">{r.artifactSha256?.slice(0, 16) ?? "—"}</td>
                              <td className="px-3 py-1.5"><Badge>{r.matchMethod}</Badge></td>
                              <td className="px-3 py-1.5">{r.fieldPaths.join(", ")}</td>
                              <td className="px-3 py-1.5 font-mono">{r.parserVersion}<br />{r.mappingVersion}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    )}
                  </section>

                  <section>
                    <h3 className="section-label mb-3">Fields</h3>
                    <pre className="max-h-80 overflow-auto rounded-lg border border-line bg-surface p-3 text-xs">{JSON.stringify(detail.data.fields, null, 2)}</pre>
                  </section>

                  <section>
                    <h3 className="section-label mb-3">Recent history</h3>
                    <ul className="space-y-1 text-xs">{detail.data.recentAudit.map((a) => <li key={a.id}>{formatTime(a.at)} · <span className="font-mono">{a.action}</span> · {a.actorName ?? "system"}</li>)}</ul>
                  </section>
                </div>
              )}
            </>
          )}
        </div>
      </div>
    </div>
  );
}
