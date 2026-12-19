import { useState } from "react";
import { client, downloadJson, downloadText } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, PageHeader, SceneNo, Select, formatDate, useAsync, useProduct } from "@filmos/design-system";

/** Phase 6 traceability: script → shot → take → media → cut, with gaps called out. */
export function TraceView() {
  const { pid, revision, param, go } = useProduct();
  const scenes = useAsync(() => client.scenes(pid), [pid]);
  const active = (scenes.data ?? []).filter((s) => s.status !== "Retired" && s.status !== "Provisional")
    .sort((a, b) => (parseInt(a.sceneNumber ?? "9999") - parseInt(b.sceneNumber ?? "9999")) || (a.sceneNumber ?? "").localeCompare(b.sceneNumber ?? ""));
  const sceneId = param ?? active[0]?.id;
  const trace = useAsync(() => (sceneId ? client.traceScene(pid, sceneId) : Promise.resolve(null)), [pid, sceneId, revision]);
  const [otioErr, setOtioErr] = useState<unknown>(null);
  const t = trace.data;

  const exportOtio = async (sequenceId: string) => {
    setOtioErr(null);
    try {
      const otio = await client.exportOtio(pid, sequenceId);
      downloadText(otio.fileName, otio.otio, "application/json; charset=utf-8");
    } catch (e) {
      setOtioErr(e);
    }
  };

  return (
    <div>
      <PageHeader title="Scene trace" description="Follow a scene from its revisions to shots, takes, media and editorial placement."
        actions={
          <>
            <Select aria-label="Scene" className="w-72" value={sceneId ?? ""} onChange={(e) => go("trace", e.target.value)}>{active.map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}</Select>
            {t && <Button onClick={() => downloadJson(`scene-${t.sceneNumber ?? t.sceneId.slice(0, 8)}-trace.json`, t)}>Export JSON</Button>}
            {t && <Button onClick={() => window.print()}>Print</Button>}
          </>
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={trace.error ?? otioErr} onDismiss={() => setOtioErr(null)} />
        {t && (
          <>
            <div className="flex flex-wrap items-center gap-3">
              <SceneNo n={t.sceneNumber} /><span className="text-[15px] text-ink">{t.heading ?? t.title}</span>
              <span className="text-[12px] text-ink-muted">{t.revisions} script revision{t.revisions === 1 ? "" : "s"} · {t.requirements} requirements</span>
            </div>
            {t.gaps.length > 0 ? (
              <ul className="space-y-1 border border-warn/40 bg-warn-soft px-4 py-2 text-[12px] text-warn">{t.gaps.map((g) => <li key={g}>○ {g}</li>)}</ul>
            ) : <p className="text-[12px] text-ok">✓ Fully traced: shot, covered, recorded and placed in a cut.</p>}
            <div className="grid gap-6 lg:grid-cols-[1fr_20rem]">
              <section>
                <h2 className="section-label mb-2">Shots → takes → media</h2>
                <ol className="space-y-2">
                  {t.shots.map(({ shot, takes }) => (
                    <li key={shot.id} className="border border-line">
                      <div className="flex flex-wrap items-center gap-2 border-b border-line px-3 py-2 text-[13px]">
                        <span className="tabular-nums text-ink">{shot.number}</span>
                        <span className="text-ink-muted">{[shot.size, shot.angle, shot.movement].filter(Boolean).join(" · ")}</span>
                        <span className="flex-1 truncate">{shot.description}</span>
                        <Badge tone={shot.status === "Shot" ? "ok" : shot.status === "Omitted" ? "neutral" : "warn"}>{shot.status}</Badge>
                      </div>
                      <ul className="divide-y divide-line text-[12px]">
                        {takes.map(({ take, media }) => (
                          <li key={take.id} className="flex flex-wrap gap-3 px-3 py-1.5">
                            <span className="w-20 tabular-nums">{take.slate}-{take.takeNumber}{take.camera}</span>
                            <span className={take.status === "Circled" ? "text-ok" : take.status === "NoGood" ? "text-danger" : "text-ink-muted"}>{take.status === "NoGood" ? "no good" : take.status.toLowerCase()}</span>
                            <span className="flex-1 text-ink-faint">{media.map((m) => m.name).join(", ") || "no media"}</span>
                          </li>
                        ))}
                        {takes.length === 0 && <li className="px-3 py-1.5 text-ink-faint">No takes.</li>}
                      </ul>
                    </li>
                  ))}
                </ol>
              </section>
              <section className="space-y-6">
                <section>
                  <h2 className="section-label mb-2">Schedule</h2>
                  <ul className="space-y-1 text-[12px]">{t.schedule.map((s, i) => <li key={i}>Day {s.dayNumber} · {formatDate(s.date)} <span className="text-ink-faint">({s.schedule})</span> <Badge tone={s.status === "Completed" ? "ok" : "neutral"}>{s.status}</Badge></li>)}</ul>
                </section>
                <section>
                  <h2 className="section-label mb-2">In cuts</h2>
                  <ul className="space-y-1 text-[12px]">
                    {t.clips.map((c, i) => (
                      <li key={i} className="flex items-center justify-between gap-2">
                        <span>{c.sequence} <span className="text-ink-faint">· {c.trackId} · {c.label}{c.placeholder ? " (placeholder)" : ""}</span></span>
                        <button type="button" className="no-print shrink-0 text-[11px] text-accent hover:underline" onClick={() => exportOtio(c.sequenceId)}>OTIO</button>
                      </li>
                    ))}
                  </ul>
                </section>
              </section>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
