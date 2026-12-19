import { useState } from "react";
import { client, type CallSheet } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, PageHeader, SceneNo, Select, TextInput, formatDate, formatTime, table, useAction, useAsync, useProduct, hm } from "@filmos/design-system";

export function CallSheetsView() {
  const { pid, revision, param, go, canEdit } = useProduct();
  const schedules = useAsync(() => client.schedules(pid), [pid, revision]);
  const storedSid = sessionStorage.getItem(`planner.schedule.${pid}`);
  const [selectedSid, setSelectedSid] = useState<string>("");
  const sid = selectedSid || (schedules.data?.some((s) => s.id === storedSid) ? storedSid : null) || schedules.data?.find((s) => s.state === "Locked")?.id || schedules.data?.[0]?.id;
  const board = useAsync(() => (sid ? client.schedule(pid, sid) : Promise.resolve(null)), [pid, sid, revision]);
  const dayId = (param && board.data?.days.some((d) => d.id === param) ? param : null) ?? board.data?.days[0]?.id ?? null;
  const preview = useAsync(() => (dayId ? client.callSheet(pid, dayId) : Promise.resolve(null)), [pid, dayId, revision]);
  const revs = useAsync(() => (dayId ? client.callSheets(pid, dayId) : Promise.resolve([])), [pid, dayId, revision]);
  const [showRev, setShowRev] = useState<string | null>(null);
  const [notes, setNotes] = useState("");
  const act = useAction();
  const shown = showRev ? revs.data?.find((r) => r.id === showRev)?.sheet : preview.data;
  if (schedules.data?.length === 0) return <div><PageHeader title="Call sheets" /><div className="p-6"><EmptyState title="Create a schedule first" /></div></div>;
  return (
    <div>
      <PageHeader title="Call sheets" description="Generated from the stripboard, breakdown and resources. Issued revisions are immutable; personal contact details are never included."
        actions={
          <div className="no-print flex flex-wrap items-center gap-2">
            {schedules.data && schedules.data.length > 1 && (
              <Select aria-label="Schedule" className="w-52" value={sid ?? ""} onChange={(e) => { setSelectedSid(e.target.value); sessionStorage.setItem(`planner.schedule.${pid}`, e.target.value); setShowRev(null); go("callsheets", null); }}>
                {schedules.data.map((s) => <option key={s.id} value={s.id}>{s.label} ({s.state.toLowerCase()})</option>)}
              </Select>
            )}
            <Select aria-label="Shooting day" className="w-60" value={dayId ?? ""} onChange={(e) => { setShowRev(null); go("callsheets", e.target.value); }}>
              {board.data?.days.map((d) => <option key={d.id} value={d.id}>Day {d.dayNumber} · {formatDate(d.date, "long")}{d.latestCallSheet ? ` · r${d.latestCallSheet}` : ""}</option>)}
            </Select>
            <Button size="sm" variant="primary" onClick={() => window.print()}>Print / PDF</Button>
          </div>
        } />
      <div className="grid gap-6 p-6 xl:grid-cols-[1fr_18rem] print:block print:p-0">
        <div className="min-w-0 space-y-4">
          <ErrorBanner error={act.error ?? preview.error} onDismiss={act.clear} />
          {showRev && <p className="no-print text-xs text-ink-muted">Viewing an issued revision. <button type="button" className="underline underline-offset-4" onClick={() => setShowRev(null)}>Back to live preview</button></p>}
          {shown && <Sheet sheet={shown} />}
        </div>
        <aside className="no-print space-y-4">
          {canEdit && dayId && (
            <section className="border border-line p-4">
              <h2 className="section-label mb-2">Issue</h2>
              <TextInput placeholder="Revision note (optional)" value={notes} onChange={(e) => setNotes(e.target.value)} />
              <Button variant="primary" className="mt-2 w-full" disabled={act.busy}
                onClick={async () => { const r = await act.run(() => client.issueCallSheet(pid, dayId, notes || undefined), "Call sheet issued"); if (r) setNotes(""); }}>
                Issue revision {(revs.data?.[0]?.revisionNumber ?? 0) + 1}
              </Button>
              <p className="mt-2 text-[11px] text-ink-faint">Issuing records a snapshot. Notifying departments is still a person's call.</p>
            </section>
          )}
          <section className="border border-line p-4">
            <h2 className="section-label mb-2">Revisions</h2>
            <ul className="space-y-2 text-[12px]">
              {revs.data?.map((r) => (
                <li key={r.id}>
                  <button className="text-left hover:underline" onClick={() => setShowRev(r.id)}>Revision {r.revisionNumber}</button>{" "}
                  <Badge tone={r.status === "Issued" ? "ok" : "neutral"}>{r.status}</Badge>
                  <span className="block text-[11px] text-ink-faint">{r.issuedAt && formatTime(r.issuedAt)} · {r.issuedBy}{r.notes ? ` · ${r.notes}` : ""}</span>
                </li>
              ))}
              {revs.data?.length === 0 && <li className="text-ink-faint">Not issued yet.</li>}
            </ul>
          </section>
        </aside>
      </div>
    </div>
  );
}

function Sheet({ sheet }: { sheet: CallSheet }) {
  return (
    <article className="border border-line">
      <div className="grid gap-4 border-b border-line p-5 sm:grid-cols-3">
        <div>
          <p className="section-label">{sheet.project}</p>
          <h2 className="mt-1 text-[20px] tracking-[-0.02em]">Day {sheet.dayNumber} of {sheet.totalDays}</h2>
          <p className="text-[13px] text-ink-muted">{formatDate(sheet.date, "long")} · {sheet.unit} unit</p>
        </div>
        <div className="text-center">
          <p className="section-label">General crew call</p>
          <p className="mt-1 text-[32px] tabular-nums tracking-[-0.03em]">{hm(sheet.callTime, "TBC")}</p>
          <p className="text-[12px] text-ink-muted">est. wrap {hm(sheet.wrapTime, "TBC")}</p>
        </div>
        <div className="text-[12px] text-ink-muted sm:text-right">
          <p>Sunrise {hm(sheet.sunrise)} · Sunset {hm(sheet.sunset)}</p>
          <p>{sheet.weather ?? "Weather: not recorded"}</p>
          <p className="mt-1">Pages: {sheet.totalPages}</p>
        </div>
      </div>
      {sheet.warnings.length > 0 && (
        <div className="border-b border-line bg-warn-soft px-5 py-2 text-[12px] text-warn">{sheet.warnings.map((w) => <p key={w}>⚠ {w}</p>)}</div>
      )}
      {sheet.notes && <p className="border-b border-line px-5 py-2 text-[12px]">{sheet.notes}</p>}
      <section className="border-b border-line">
        <h3 className="section-label px-5 pt-4">Scenes</h3>
        <table className="mt-2 w-full text-[12px]">
          <thead className={table.head}><tr><th className={table.th}>Sc</th><th className={table.th}>Set / description</th><th className={table.th}>Cast</th><th className={table.th}>D/N</th><th className={`${table.th} text-right`}>Pages</th><th className={table.th}>Location</th></tr></thead>
          <tbody>
            {sheet.scenes.map((s, i) => (
              <tr key={i} className="border-t border-line align-top">
                <td className={table.td}><SceneNo n={s.sceneNumber} /></td>
                <td className={table.td}>{s.heading}{s.synopsis && <span className="block text-ink-faint">{s.synopsis}</span>}</td>
                <td className={table.td}>{s.cast.join(", ") || "—"}</td>
                <td className={`${table.td} whitespace-nowrap`} title={s.timeOfDay ?? undefined}>{dn(s.timeOfDay)}</td>
                <td className={table.num}>{s.pages}</td>
                <td className={table.td}>{s.location ?? "—"}{s.address && <span className="block text-ink-faint">{s.address}</span>}</td>
              </tr>
            ))}
          </tbody>
        </table>
        {sheet.scenes.length === 0 && <p className="px-5 pb-4 text-[12px] text-ink-faint">No scenes scheduled.</p>}
      </section>
      <div className="grid border-b border-line md:grid-cols-2">
        <section className="border-line p-5 md:border-r">
          <h3 className="section-label mb-2">Cast</h3>
          <table className="w-full text-[12px]"><tbody>
            {sheet.cast.map((c) => (
              <tr key={c.number} className="border-t border-line first:border-0"><td className="w-6 py-1 tabular-nums text-ink-faint">{c.number}</td><td className="py-1">{c.character}</td><td className="py-1 text-ink-muted">{c.performer ?? "uncast"}</td><td className="py-1 text-right tabular-nums">{hm(c.call)}</td></tr>
            ))}
          </tbody></table>
          {sheet.cast.length === 0 && <p className="text-[12px] text-ink-faint">No cast called.</p>}
        </section>
        <section className="p-5">
          <h3 className="section-label mb-2">Departments</h3>
          {Object.entries(sheet.requirements).map(([k, v]) => <p key={k} className="text-[12px]"><span className="text-ink-faint">{k}: </span>{v.join(", ")}</p>)}
          {Object.keys(sheet.requirements).length === 0 && <p className="text-[12px] text-ink-faint">No confirmed department requirements.</p>}
          {sheet.locations.length > 0 && <><h3 className="section-label mb-1 mt-4">Locations</h3>{sheet.locations.map((l) => <p key={l} className="text-[12px]">{l}</p>)}</>}
        </section>
      </div>
      {sheet.crew.length > 0 && (
        <section className="border-b border-line p-5">
          <h3 className="section-label mb-2">Crew</h3>
          <div className="grid gap-x-6 text-[12px] sm:grid-cols-2 lg:grid-cols-3">
            {sheet.crew.map((c, i) => <p key={i} className="flex gap-2 py-0.5"><span className="flex-1 truncate">{c.name} <span className="text-ink-faint">{c.role ?? c.department}</span></span><span className="tabular-nums">{hm(c.call)}</span></p>)}
          </div>
        </section>
      )}
      <section className="p-5">
        <h3 className="section-label mb-2">Advance schedule</h3>
        {sheet.advance.length === 0 ? <p className="text-[12px] text-ink-faint">Nothing scheduled for the next day.</p> :
          sheet.advance.map((s, i) => <p key={i} className="text-[12px]"><SceneNo n={s.sceneNumber} /> {s.heading} <span className="text-ink-faint">· {s.pages} pg</span></p>)}
      </section>
    </article>
  );
}

/** Call-sheet shorthand: DAY → D, NIGHT → N; anything else (DUSK, DAWN, CONTINUOUS) stays as written. */
function dn(t: string | null | undefined) {
  if (!t) return "—";
  const u = t.toUpperCase();
  return u === "DAY" ? "D" : u === "NIGHT" ? "N" : u;
}
