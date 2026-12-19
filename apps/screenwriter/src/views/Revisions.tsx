import { useState } from "react";
import { client, type PublishResult } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, Field, PageHeader, TextInput, formatTime, table, useAction, useAsync, useProduct } from "@filmos/design-system";

const REV_COLORS = ["White", "Blue", "Pink", "Yellow", "Green", "Goldenrod", "Buff", "Salmon", "Cherry"];

export function RevisionsView() {
  const { pid, revision, canEdit } = useProduct();
  const revs = useAsync(() => client.screenplayRevisions(pid), [pid, revision]);
  const draft = useAsync(() => client.myDraft(pid), [pid, revision]);
  const nextColor = REV_COLORS[Math.min(REV_COLORS.length - 1, revs.data?.length ?? 0)];
  const [label, setLabel] = useState("");
  const [result, setResult] = useState<PublishResult | null>(null);
  const act = useAction();
  const sorted = [...(revs.data ?? [])].sort((a, b) => b.createdAt.localeCompare(a.createdAt));
  return (
    <div>
      <PageHeader title="Revisions" description="Publishing turns your draft into an immutable revision. Scene identity carries across: a moved scene is the same scene, not a new one." />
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
        <section>
          <ErrorBanner error={revs.error} />
          <table className={table.wrap}>
            <thead className={table.head}><tr><th className={table.th}>Revision</th><th className={table.th}>Origin</th><th className={`${table.th} text-right`}>Scenes</th><th className={table.th}>Published</th><th className={table.th}>Checksum</th></tr></thead>
            <tbody>
              {sorted.map((r, i) => (
                <tr key={r.id} className={table.row}>
                  <td className={table.td}>{r.label}{i === 0 && <span className="ml-2"><Badge tone="ok">current</Badge></span>}</td>
                  <td className={table.td}>{r.origin === "Native" ? "Screenwriter" : r.origin.toLowerCase()}</td>
                  <td className={table.num}>{r.sceneCount}</td>
                  <td className={table.td}>{formatTime(r.createdAt)}</td>
                  <td className={`${table.td} font-mono text-[11px] text-ink-faint`}>{r.checksum.slice(0, 12)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      </div>
    </div>
  );
}
