import { useState } from "react";
import { client, downloadText, type OtioExport } from "@filmos/ontology-sdk";
import { Button, Drawer, ErrorBanner, PageHeader, Select, Stat, useAsync, useProduct } from "@filmos/design-system";

export function OverviewView() {
  const { pid, revision, go } = useProduct();
  const o = useAsync(() => client.postOverview(pid), [pid, revision]);
  const tasks = useAsync(() => client.postTasks(pid), [pid, revision]);
  const seqs = useAsync(() => client.editorialSequences(pid), [pid, revision]);
  const [seqId, setSeqId] = useState("");
  const [otioPreview, setOtioPreview] = useState<OtioExport | null>(null);
  const [otioError, setOtioError] = useState<unknown>(null);

  const d = o.data;
  const activeSeq = seqs.data?.find((s) => s.id === seqId) ?? seqs.data?.[0];
  const kinds = Object.entries(d?.tasksByKind ?? {}).sort((a, b) => b[1] - a[1]);

  const previewOtio = async () => {
    if (!activeSeq) return;
    setOtioError(null);
    try {
      setOtioPreview(await client.exportOtio(pid, activeSeq.id));
    } catch (e) {
      setOtioError(e);
    }
  };

  return (
    <div>
      <PageHeader title="Post overview" description="Where the picture stands: media coverage, open notes, task status and delivery."
        actions={
          activeSeq && (
            <>
              <Select aria-label="Sequence for OTIO export" className="w-52" value={activeSeq.id} onChange={(e) => setSeqId(e.target.value)}>
                {(seqs.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
              </Select>
              <Button onClick={previewOtio}>Export OTIO</Button>
            </>
          )
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={o.error ?? otioError} onDismiss={() => setOtioError(null)} />
        {d && (
          <>
            <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-5">
              <Stat label="Media assets" value={d.mediaAssets} hint={d.unlinkedCameraOriginals ? `${d.unlinkedCameraOriginals} unlinked originals` : "all originals linked"} tone={d.unlinkedCameraOriginals ? "warn" : undefined} />
              <Stat label="Open review notes" value={d.openNotes} />
              <Stat label="Tasks in progress" value={(d.tasksByStatus.InProgress ?? 0) + (d.tasksByStatus.InReview ?? 0)} hint={`${d.tasksByStatus.Approved ?? 0} approved`} />
              <Stat label="Overdue" value={d.overdueTasks} tone={d.overdueTasks ? "danger" : "ok"} />
              <Stat label="Rights alerts" value={d.rightsAlerts} tone={d.rightsAlerts ? "warn" : "ok"} />
            </div>
            {d.alerts.length > 0 && (
              <section>
                <h2 className="section-label mb-2">Needs attention</h2>
                <ul className="divide-y divide-line border border-line text-[13px]">{d.alerts.map((a) => <li key={a} className="px-4 py-2 text-warn">⚠ {a}</li>)}</ul>
              </section>
            )}
            <div className="grid gap-6 lg:grid-cols-2">
              <section>
                <h2 className="section-label mb-2">Tasks by department</h2>
                <ul className="space-y-1.5 text-[13px]">
                  {kinds.map(([k, n]) => {
                    const done = tasks.data?.filter((t) => t.kind === k && t.status === "Approved").length ?? 0;
                    return (
                      <li key={k} className="flex items-center gap-3">
                        <button className="w-20 text-left hover:underline" onClick={() => go("tasks")}>{k}</button>
                        <div className="h-1.5 flex-1 bg-sunken"><div className="h-full bg-ok" style={{ width: `${(done / n) * 100}%` }} /></div>
                        <span className="w-14 text-right text-[11px] tabular-nums text-ink-muted">{done}/{n}</span>
                      </li>
                    );
                  })}
                </ul>
              </section>
              <section>
                <h2 className="section-label mb-2">Deliverables</h2>
                <ul className="space-y-1 text-[13px]">
                  {Object.entries(d.deliverablesByStatus).map(([s, n]) => <li key={s} className="flex justify-between border-b border-line py-1"><span>{s === "InProgress" ? "in progress" : s.toLowerCase()}</span><span className="tabular-nums">{n}</span></li>)}
                </ul>
              </section>
            </div>
          </>
        )}
      </div>
      {otioPreview && (
        <Drawer
          title={`Export OTIO · ${otioPreview.fileName}`}
          onClose={() => setOtioPreview(null)}
          footer={
            <>
              <Button onClick={() => setOtioPreview(null)}>Close</Button>
              <Button variant="primary" onClick={() => {
                downloadText(otioPreview.fileName, otioPreview.otio, "application/json; charset=utf-8");
                setOtioPreview(null);
              }}>Download .otio</Button>
            </>
          }
        >
          <p className="text-[12px] text-ink-muted">OpenTimelineIO handoff for NLE conform (Premiere, Resolve, Avid, Final Cut).</p>
          {otioPreview.warnings.length > 0 ? (
            <div className="space-y-1 border border-warn/40 bg-warn-soft p-3 text-[12px] text-warn">
              <p className="font-medium">Fidelity warnings ({otioPreview.warnings.length})</p>
              <ul className="list-disc pl-4 space-y-1">{otioPreview.warnings.map((w, i) => <li key={i}>{w}</li>)}</ul>
            </div>
          ) : (
            <p className="text-[12px] text-ok">✓ No export warnings.</p>
          )}
          <pre className="max-h-72 overflow-auto border border-line bg-sunken p-3 font-mono text-[11px]">{otioPreview.otio.slice(0, 6000)}{otioPreview.otio.length > 6000 ? "\n…" : ""}</pre>
        </Drawer>
      )}
    </div>
  );
}
