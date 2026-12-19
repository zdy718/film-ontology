import { useEffect, useState } from "react";
import { client, type DailyReport, type DailyReportInput, type Shot, type TakeStatus, type WorkStatus } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, Field, PageHeader, SceneNo, Select, Stat, TextArea, TextInput, cx, formatDate, formatDuration, table, useAction, useAsync, useProduct, hm } from "@filmos/design-system";
import { TAKE_TONE, takeLabel, useActiveSchedule } from "../shared";

export function DayView() {
  const { pid, revision, param, go } = useProduct();
  const { schedules, scheduleId, setScheduleId, board, error } = useActiveSchedule();
  const act = useAction();
  const today = new Date().toISOString().slice(0, 10);
  const fallback = board?.days.find((d) => d.date >= today && !d.hasReport)?.id ?? board?.days.at(-1)?.id ?? null;
  const dayId = param && board?.days.some((d) => d.id === param) ? param : fallback;
  const report = useAsync(() => (dayId ? client.dailyReport(pid, dayId) : Promise.resolve(null)), [pid, dayId, revision]);
  if (board && board.days.length === 0) return <div><PageHeader title="Today" /><div className="p-6"><EmptyState title="No shooting days scheduled" /></div></div>;
  const r = report.data;
  return (
    <div>
      <PageHeader title={r ? `Day ${r.dayNumber} · ${formatDate(r.date, "long")}` : "Today"}
        description={board ? `${board.schedule.label} · call ${r?.scheduledCall ?? "—"} · wrap ${r?.scheduledWrap ?? "—"}` : undefined}
        actions={
          <div className="no-print flex flex-wrap items-center gap-2">
            {schedules.length > 1 && (
              <Select aria-label="Schedule" className="w-48" value={scheduleId ?? ""} onChange={(e) => { setScheduleId(e.target.value); go("day", null); }}>
                {schedules.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}
              </Select>
            )}
            <Select aria-label="Shooting day" className="w-60" value={dayId ?? ""} onChange={(e) => go("day", e.target.value)}>
              {board?.days.map((d) => <option key={d.id} value={d.id}>Day {d.dayNumber} · {formatDate(d.date)}{d.hasReport ? " · reported" : ""}</option>)}
            </Select>
            {dayId && r && (
              <>
                <Button size="sm" onClick={() => act.run(() => client.download(client.dailyReportCsvUrl(pid, dayId), `day-${r.dayNumber}-dpr.csv`), "Exported DPR CSV", { skipRefresh: true })}>Export CSV</Button>
                <Button size="sm" onClick={() => window.print()}>Print DPR</Button>
              </>
            )}
          </div>
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={error ?? report.error ?? act.error} onDismiss={act.clear} />
        {r && board && <DayBody report={r} scheduleId={board.schedule.id} />}
      </div>
    </div>
  );
}

function DayBody({ report: r, scheduleId }: { report: DailyReport; scheduleId: string }) {
  const submitted = r.status === "Submitted";
  return (
    <>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-5">
        <Stat label="Scenes completed" value={`${r.scenesCompleted}/${r.scenesScheduled}`} tone={r.scenesCompleted === r.scenesScheduled && r.scenesScheduled > 0 ? "ok" : undefined} />
        <Stat label="Pages" value={`${r.completedPages} / ${r.scheduledPages}`} />
        <Stat label="Setups" value={r.setups} />
        <Stat label="Takes" value={r.takes} hint={`${r.circled} circled`} />
        <Stat label="Recorded" value={formatDuration(r.recordedSeconds)} hint="min:sec of takes" />
      </div>
      {r.variances.length > 0 && <ul className="space-y-1 border border-warn/40 bg-warn-soft px-4 py-2 text-[12px] text-warn">{r.variances.map((v) => <li key={v}>⚠ {v}</li>)}</ul>}
      <div className="grid gap-6 xl:grid-cols-[1fr_22rem] print:block">
        <div className="min-w-0 space-y-6">
          <Scenes report={r} scheduleId={scheduleId} />
          <TakeEntry key={r.shootingDayId} report={r} />
        </div>
        <ReportForm report={r} disabled={submitted} />
      </div>
    </>
  );
}

const STATUSES: WorkStatus[] = ["Scheduled", "Completed", "Partial", "NotShot"];

function Scenes({ report: r, scheduleId }: { report: DailyReport; scheduleId: string }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  return (
    <section>
      <h2 className="section-label mb-2">Scheduled work</h2>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <table className={table.wrap}>
        <thead className={table.head}><tr><th className={table.th}>Sc</th><th className={table.th}>Set</th><th className={`${table.th} text-right`}>Pages</th><th className={`${table.th} text-right`}>Setups</th><th className={`${table.th} text-right`}>Takes</th><th className={table.th}>Status</th></tr></thead>
        <tbody>
          {r.strips.map((s) => (
            <tr key={s.workId} className={table.row}>
              <td className={table.td}><SceneNo n={s.sceneNumber} /></td>
              <td className={table.td}>{s.heading}</td>
              <td className={table.num}>{s.pages}</td>
              <td className={table.num}>{s.setups}</td>
              <td className={table.num}>{s.takes}{s.circled ? <span className="text-ok"> ({s.circled}◯)</span> : null}</td>
              <td className={table.td}>
                {canEdit ? (
                  <select aria-label={`Status of scene ${s.sceneNumber}`} className={cx("bg-transparent text-[12px]", s.status === "Completed" ? "text-ok" : s.status === "Scheduled" ? "" : "text-warn")} value={s.status}
                    onChange={(e) => act.run(() => client.updateWork(pid, scheduleId, s.workId, { status: e.target.value as WorkStatus }), "Status updated")}>
                    {STATUSES.map((x) => <option key={x} value={x}>{x === "NotShot" ? "not shot" : x.toLowerCase()}</option>)}
                  </select>
                ) : s.status}
              </td>
            </tr>
          ))}
          {r.strips.length === 0 && <tr><td colSpan={6} className="px-3 py-4 text-center text-[12px] text-ink-faint">Nothing scheduled.</td></tr>}
        </tbody>
      </table>
    </section>
  );
}

function TakeEntry({ report: r }: { report: DailyReport }) {
  const { pid, canEdit, revision } = useProduct();
  const sceneIds = r.strips.map((s) => s.sceneId);
  const [includePickups, setIncludePickups] = useState(false);
  const allShots = useAsync(async () => (await client.shots(pid)).filter((s) => s.status !== "Omitted"), [pid, revision]);
  const scheduledShots = (allShots.data ?? [])
    .filter((s) => sceneIds.includes(s.sceneId))
    .sort((a, b) => Number(a.status === "Shot") - Number(b.status === "Shot") || sceneIds.indexOf(a.sceneId) - sceneIds.indexOf(b.sceneId) || a.ordinal - b.ordinal);
  const pickupShots = (allShots.data ?? []).filter((s) => !sceneIds.includes(s.sceneId));
  const visibleShots = includePickups ? [...scheduledShots, ...pickupShots] : scheduledShots;

  const act = useAction();
  const [shotId, setShotId] = useState("");
  const [slateOverride, setSlateOverride] = useState("");
  const [camera, setCamera] = useState("A");
  const [durationSeconds, setDurationSeconds] = useState("");
  const [status, setStatus] = useState<TakeStatus>("Good");
  const [notes, setNotes] = useState("");
  const dayRoll = String(r.dayNumber).padStart(3, "0");
  const [rolls, setRolls] = useState({ cameraRoll: `A${dayRoll}`, soundRoll: `S${dayRoll}` });
  const shotTakes = useAsync(async () => (shotId ? client.takes(pid, { shotId }) : []), [pid, revision, shotId]);

  useEffect(() => {
    if ((!shotId || !visibleShots.some((s) => s.id === shotId)) && visibleShots[0]) {
      setShotId(visibleShots[0].id);
    }
  }, [visibleShots, shotId]);

  const shot: Shot | undefined = visibleShots.find((s) => s.id === shotId);
  const next = ((shotTakes.data ?? r.takeLog).filter((t) => t.shotId === shotId && t.camera === camera).map((t) => t.takeNumber).reduce((a, b) => Math.max(a, b), 0)) + 1;
  return (
    <section>
      <div className="mb-2 flex items-center justify-between">
        <h2 className="section-label">Take log</h2>
        {canEdit && pickupShots.length > 0 && (
          <label className="no-print flex items-center gap-1.5 text-[11px] text-ink-muted">
            <input type="checkbox" checked={includePickups} onChange={(e) => setIncludePickups(e.target.checked)} />
            Include unscheduled / pickup shots ({pickupShots.length})
          </label>
        )}
      </div>
      {canEdit && (
        <form className="no-print mb-3 grid gap-2 border border-line p-3 sm:grid-cols-[1fr_4rem_5rem_8rem_1fr_auto]"
          onSubmit={async (e) => {
            e.preventDefault();
            if (!shotId) return;
            const t = await act.run(() => client.logTake(pid, {
              shotId,
              shootingDayId: r.shootingDayId,
              slate: slateOverride.trim() || undefined,
              camera,
              durationSeconds: durationSeconds === "" ? undefined : Number(durationSeconds),
              status,
              notes: notes || undefined,
              ...rolls,
              recordedAt: new Date().toTimeString().slice(0, 5),
            }), "Take logged");
            if (t) { setNotes(""); setDurationSeconds(""); setSlateOverride(""); }
          }}>
          <Select aria-label="Shot" value={shotId} onChange={(e) => setShotId(e.target.value)}>
            {scheduledShots.length > 0 && (
              <optgroup label="Scheduled today">
                {scheduledShots.map((s) => <option key={s.id} value={s.id}>{s.number} · {s.size ?? ""} {s.description.slice(0, 36)}</option>)}
              </optgroup>
            )}
            {includePickups && pickupShots.length > 0 && (
              <optgroup label="Unscheduled / Pickups">
                {pickupShots.map((s) => <option key={s.id} value={s.id}>[Pickup Sc {s.sceneNumber ?? "?"}] {s.number} · {s.description.slice(0, 30)}</option>)}
              </optgroup>
            )}
          </Select>
          <TextInput aria-label="Camera" value={camera} maxLength={2} title="Camera" onChange={(e) => { const v = e.target.value.toUpperCase(); setCamera(v); if (v && /^[A-Z]\d{3}$/.test(rolls.cameraRoll)) setRolls({ ...rolls, cameraRoll: `${v.slice(0, 1)}${dayRoll}` }); }} />
          <TextInput aria-label="Duration (seconds)" type="number" min={0} placeholder="sec" title="Duration in seconds" value={durationSeconds} onChange={(e) => setDurationSeconds(e.target.value)} />
          <Select aria-label="Take status" value={status} onChange={(e) => setStatus(e.target.value as TakeStatus)}>
            {(["Circled", "Good", "NoGood", "Incomplete", "Wild"] as TakeStatus[]).map((s) => <option key={s} value={s}>{takeLabel(s)}</option>)}
          </Select>
          <TextInput aria-label="Take notes" placeholder="notes" value={notes} onChange={(e) => setNotes(e.target.value)} />
          <Button type="submit" variant="primary" disabled={!shotId || act.busy}>Log {shot ? `${slateOverride || shot.number}-${next}` : "take"}</Button>
          <div className="flex flex-wrap items-center gap-3 text-[11px] text-ink-faint sm:col-span-6">
            <label>slate override <input className="w-16 border-b border-line bg-transparent text-ink" placeholder={shot?.number ?? "auto"} value={slateOverride} onChange={(e) => setSlateOverride(e.target.value)} /></label>
            <label>camera roll <input className="w-16 border-b border-line bg-transparent text-ink" value={rolls.cameraRoll} onChange={(e) => setRolls({ ...rolls, cameraRoll: e.target.value })} /></label>
            <label>sound roll <input className="w-16 border-b border-line bg-transparent text-ink" value={rolls.soundRoll} onChange={(e) => setRolls({ ...rolls, soundRoll: e.target.value })} /></label>
            {visibleShots.length === 0 && <span className="text-warn">No planned shots for today's scenes. Enable pickups or add shots in Director's Studio.</span>}
          </div>
          {act.error ? <div className="sm:col-span-6"><ErrorBanner error={act.error} onDismiss={act.clear} /></div> : null}
        </form>
      )}
      <table className={table.wrap}>
        <thead className={table.head}><tr><th className={table.th}>Slate</th><th className={table.th}>Cam</th><th className={table.th}>Time</th><th className={`${table.th} text-right`}>Dur</th><th className={table.th}>Rolls</th><th className={table.th}>Status</th><th className={table.th}>Notes</th></tr></thead>
        <tbody>
          {r.takeLog.map((t) => (
            <tr key={t.id} className={table.row}>
              <td className={cx(table.td, "tabular-nums")}>{t.slate}-{t.takeNumber}</td>
              <td className={table.td}>{t.camera}</td>
              <td className={cx(table.td, "tabular-nums")}>{t.recordedAt?.slice(0, 5) ?? "—"}</td>
              <td className={table.num}>{formatDuration(t.durationSeconds)}</td>
              <td className={cx(table.td, "text-ink-faint")}>{t.cameraRoll ?? "—"} / {t.soundRoll ?? "—"}</td>
              <td className={table.td}><Badge tone={TAKE_TONE[t.status]}>{takeLabel(t.status)}</Badge></td>
              <td className={cx(table.td, "text-ink-muted")}>{t.notes}</td>
            </tr>
          ))}
          {r.takeLog.length === 0 && <tr><td colSpan={7} className="px-3 py-4 text-center text-[12px] text-ink-faint">No takes yet.</td></tr>}
        </tbody>
      </table>
    </section>
  );
}

function ReportForm({ report: r, disabled }: { report: DailyReport; disabled: boolean }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  const [f, setF] = useState<DailyReportInput>({});
  useEffect(() => setF({ actualCall: r.actualCall?.slice(0, 5), firstShot: r.firstShot?.slice(0, 5), lunchStart: r.lunchStart?.slice(0, 5), wrap: r.wrap?.slice(0, 5), weather: r.weather ?? "", notes: r.notes ?? "", incidents: r.incidents ?? "" }), [r]);
  const set = (k: keyof DailyReportInput) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  const ro = disabled || !canEdit;
  const save = (submit: boolean) => act.run(() => client.saveDailyReport(pid, r.shootingDayId, { ...f, actualCall: f.actualCall || undefined, firstShot: f.firstShot || undefined, lunchStart: f.lunchStart || undefined, wrap: f.wrap || undefined, submit, expectedVersion: r.version ?? undefined }), submit ? "Daily report submitted" : "Saved");
  return (
    <section className="space-y-3 border border-line p-4 print:mt-6">
      <div className="flex items-center justify-between"><h2 className="section-label">Daily production report</h2><Badge tone={r.status === "Submitted" ? "ok" : r.status === "Draft" ? "warn" : "neutral"}>{r.status === "NotStarted" ? "not started" : r.status}</Badge></div>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <div className="grid grid-cols-2 gap-3">
        <Field label={`Call (sched. ${hm(r.scheduledCall)})`}><TextInput type="time" disabled={ro} value={f.actualCall ?? ""} onChange={set("actualCall")} /></Field>
        <Field label="First shot"><TextInput type="time" disabled={ro} value={f.firstShot ?? ""} onChange={set("firstShot")} /></Field>
        <Field label="Lunch"><TextInput type="time" disabled={ro} value={f.lunchStart ?? ""} onChange={set("lunchStart")} /></Field>
        <Field label={`Wrap (sched. ${hm(r.scheduledWrap)})`}><TextInput type="time" disabled={ro} value={f.wrap ?? ""} onChange={set("wrap")} /></Field>
      </div>
      <Field label="Weather"><TextInput disabled={ro} value={f.weather ?? ""} onChange={set("weather")} /></Field>
      <Field label="Notes"><TextArea disabled={ro} value={f.notes ?? ""} onChange={set("notes")} /></Field>
      <Field label="Incidents and delays"><TextArea disabled={ro} value={f.incidents ?? ""} onChange={set("incidents")} /></Field>
      {r.status === "Submitted" ? <p className="text-[12px] text-ink-muted">Submitted by {r.submittedBy}. This report is now a record.</p> : canEdit && (
        <div className="no-print flex gap-2"><Button onClick={() => save(false)} disabled={act.busy}>Save draft</Button><Button variant="primary" onClick={() => save(true)} disabled={act.busy}>Submit</Button></div>
      )}
      {r.continuity.length > 0 && (
        <div className="border-t border-line pt-3">
          <h3 className="section-label mb-1">Continuity for today's scenes</h3>
          <ul className="space-y-1 text-[12px]">{r.continuity.slice(0, 8).map((c) => <li key={c.id}><SceneNo n={c.sceneNumber} /> <span className="text-ink-faint">{c.category}</span> {c.text}</li>)}</ul>
        </div>
      )}
    </section>
  );
}
