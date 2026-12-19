import { useMemo, useState } from "react";
import { client, type PublishResult } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, TextInput, formatTime, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { ScriptPage, pages } from "../format";

const REV_COLORS = ["White", "Blue", "Pink", "Yellow", "Green", "Goldenrod", "Buff", "Salmon", "Cherry"];

export function RevisionsView() {
  const { pid, revision, canEdit } = useProduct();
  const revs = useAsync(() => client.screenplayRevisions(pid), [pid, revision]);
  const draft = useAsync(() => client.myDraft(pid), [pid, revision]);
  const nextColor = REV_COLORS[Math.min(REV_COLORS.length - 1, revs.data?.length ?? 0)];
  const [label, setLabel] = useState("");
  const [result, setResult] = useState<PublishResult | null>(null);
  const [inspectId, setInspectId] = useState<string | null>(null);
  const [cmpA, setCmpA] = useState<string>("");
  const [cmpB, setCmpB] = useState<string>("");
  const act = useAction();

  const sorted = useMemo(() => [...(revs.data ?? [])].sort((a, b) => b.createdAt.localeCompare(a.createdAt)), [revs.data]);
  const inspected = useAsync(() => (inspectId ? client.screenplayRevision(pid, inspectId) : Promise.resolve(null)), [pid, inspectId]);
  const detailA = useAsync(() => (cmpA ? client.screenplayRevision(pid, cmpA) : Promise.resolve(null)), [pid, cmpA]);
  const detailB = useAsync(() => (cmpB ? client.screenplayRevision(pid, cmpB) : Promise.resolve(null)), [pid, cmpB]);

  const diffRows = useMemo(() => {
    if (!detailA.data || !detailB.data) return [];
    const aMap = new Map(detailA.data.scenes.map((s) => [s.sceneId, s]));
    const bMap = new Map(detailB.data.scenes.map((s) => [s.sceneId, s]));
    const rows: { sceneId: string; heading: string; change: "new" | "modified" | "moved" | "modified_and_moved" | "removed" | "unchanged"; ordA: number | null; ordB: number | null }[] = [];
    for (const s of detailB.data.scenes) {
      const prev = aMap.get(s.sceneId);
      if (!prev) rows.push({ sceneId: s.sceneId, heading: s.heading, change: "new", ordA: null, ordB: s.ordinal });
      else {
        const mod = prev.fingerprint !== s.fingerprint || prev.heading !== s.heading;
        const mov = prev.ordinal !== s.ordinal;
        rows.push({ sceneId: s.sceneId, heading: s.heading, change: mod && mov ? "modified_and_moved" : mod ? "modified" : mov ? "moved" : "unchanged", ordA: prev.ordinal, ordB: s.ordinal });
      }
    }
    for (const s of detailA.data.scenes) {
      if (!bMap.has(s.sceneId)) rows.push({ sceneId: s.sceneId, heading: s.heading, change: "removed", ordA: s.ordinal, ordB: null });
    }
    return rows;
  }, [detailA.data, detailB.data]);

  return (
    <div>
      <PageHeader title="Revisions" description="Publishing turns your draft into an immutable revision. Inspect or compare any two historical revisions." />
      <div className="grid gap-6 p-6 xl:grid-cols-[22rem_1fr]">
        <section className="space-y-3 border border-line p-4">
          <h2 className="section-label">Publish draft</h2>
          {draft.data && <p className="text-[12px] text-ink-muted">{draft.data.scenes.length} scenes in your draft.</p>}
          <ErrorBanner error={act.error} onDismiss={act.clear} />
          <Field label="Revision label"><TextInput value={label} placeholder={`${nextColor} revision`} onChange={(e) => setLabel(e.target.value)} /></Field>
          <Button variant="primary" disabled={!canEdit || !draft.data || act.busy} onClick={async () => {
            const r = await act.run(() => client.publishDraft(pid, draft.data!.id, { label: label || `${nextColor} revision`, expectedVersion: draft.data!.version }), "Revision published");
            if (r) { setResult(r); setLabel(""); }
          }}>Publish</Button>
          <p className="text-[11px] text-ink-faint">Breakdowns, schedules and cuts are not changed automatically. Their owners see the impact and decide.</p>
          {result && (
            <div className="border-t border-line pt-3">
              <h3 className="section-label mb-2">{result.label}</h3>
              <ul className="space-y-1 text-[12px]">
                {result.changes.filter((c) => c.change !== "unchanged").map((c) => (
                  <li key={c.sceneId} className="flex gap-2"><Badge tone={c.change === "new" ? "ok" : c.change === "retired" ? "danger" : "accent"}>{c.change.replace(/_/g, " ")}</Badge><span className="truncate">{c.heading}</span></li>
                ))}
                {result.changes.every((c) => c.change === "unchanged") && <li className="text-ink-faint">No scene changes.</li>}
              </ul>
              <p className="mt-2 text-[11px] text-ink-muted">Open Ontology Studio → Impact to see what this revision affects downstream.</p>
            </div>
          )}
        </section>

        <section className="space-y-6">
          <ErrorBanner error={revs.error} />
          <table className={table.wrap}>
            <thead className={table.head}><tr><th className={table.th}>Revision</th><th className={table.th}>Origin</th><th className={`${table.th} text-right`}>Scenes</th><th className={table.th}>Published</th><th className={table.th}>Checksum</th><th className={table.th} /></tr></thead>
            <tbody>
              {sorted.map((r, i) => (
                <tr key={r.id} className={table.row}>
                  <td className={table.td}>{r.label}{i === 0 && <span className="ml-2"><Badge tone="ok">current</Badge></span>}</td>
                  <td className={table.td}>{r.origin === "Native" ? "Screenwriter" : r.origin.toLowerCase()}</td>
                  <td className={table.num}>{r.sceneCount}</td>
                  <td className={table.td}>{formatTime(r.createdAt)}</td>
                  <td className={`${table.td} font-mono text-[11px] text-ink-faint`}>{r.checksum.slice(0, 12)}</td>
                  <td className={table.td}>
                    <button type="button" className="text-xs underline underline-offset-4 hover:text-ink" onClick={() => setInspectId(r.id)}>inspect</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          {sorted.length >= 2 && (
            <div className="space-y-3 border border-line p-4">
              <div className="flex flex-wrap items-center gap-3">
                <h2 className="section-label">Compare revisions</h2>
                <Select aria-label="Earlier revision" className="w-56" value={cmpA} onChange={(e) => setCmpA(e.target.value)}>
                  <option value="">Base revision…</option>
                  {sorted.map((r) => <option key={r.id} value={r.id}>{r.label}</option>)}
                </Select>
                <span className="text-xs text-ink-faint">→</span>
                <Select aria-label="Later revision" className="w-56" value={cmpB} onChange={(e) => setCmpB(e.target.value)}>
                  <option value="">Compared revision…</option>
                  {sorted.map((r) => <option key={r.id} value={r.id}>{r.label}</option>)}
                </Select>
              </div>
              {diffRows.length > 0 && (
                <table className={table.wrap}>
                  <thead className={table.head}><tr><th className={table.th}>Scene</th><th className={table.th}>Change</th><th className={`${table.th} text-right`}>Ord A</th><th className={`${table.th} text-right`}>Ord B</th></tr></thead>
                  <tbody>
                    {diffRows.filter((d) => d.change !== "unchanged").map((d) => (
                      <tr key={d.sceneId} className={table.row}>
                        <td className={table.td}>{d.heading}</td>
                        <td className={table.td}><Badge tone={d.change === "new" ? "ok" : d.change === "removed" ? "danger" : "warn"}>{d.change.replace(/_/g, " ")}</Badge></td>
                        <td className={table.num}>{d.ordA ?? "—"}</td>
                        <td className={table.num}>{d.ordB ?? "—"}</td>
                      </tr>
                    ))}
                    {diffRows.every((d) => d.change === "unchanged") && (
                      <tr><td colSpan={4} className={`${table.td} text-ink-faint`}>No scene differences between these two revisions.</td></tr>
                    )}
                  </tbody>
                </table>
              )}
            </div>
          )}
        </section>
      </div>

      {inspectId && (
        <Drawer title={inspected.data?.label ?? "Revision"} onClose={() => setInspectId(null)} footer={<Button onClick={() => setInspectId(null)}>Close</Button>}>
          <ErrorBanner error={inspected.error} />
          {inspected.data && (
            <div className="space-y-4">
              <p className="text-xs text-ink-muted">
                {inspected.data.scenes.length} scenes · ~{pages(inspected.data.scenes.reduce((a, s) => a + s.pageEighths, 0))} pages · {formatTime(inspected.data.createdAt)}
              </p>
              {inspected.data.scenes.map((s) => (
                <ScriptPage key={s.sceneId} heading={s.heading} blocks={s.blocks} number={String(s.ordinal)} />
              ))}
            </div>
          )}
        </Drawer>
      )}
    </div>
  );
}
