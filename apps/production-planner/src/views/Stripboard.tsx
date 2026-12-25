import { useEffect, useState, type DragEvent } from "react";
import { client, type Resource, type ShootingDay, type Strip, type Stripboard, type UnscheduledScene, type WorkStatus } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, SceneNo, Select, TextArea, TextInput, cx, formatDate, useAction, useAsync, useProduct, hm } from "@filmos/design-system";
import { minutes, stripColor } from "../strips";

const DRAG = "application/x-filmos-strip";

export function StripboardView() {
  const { pid, revision, canEdit, param, go } = useProduct();
  const list = useAsync(() => client.schedules(pid), [pid, revision]);
  const storedSid = sessionStorage.getItem(`planner.schedule.${pid}`);
  const sid = param ?? (list.data?.some((s) => s.id === storedSid) ? storedSid : null) ?? list.data?.[0]?.id ?? null;
  const board = useAsync(() => (sid ? client.schedule(pid, sid) : Promise.resolve(null)), [pid, sid, revision]);
  const locations = useAsync(() => client.resources(pid, "Location"), [pid, revision]);
  const [creating, setCreating] = useState(false);
  const act = useAction();

  useEffect(() => {
    if (sid) sessionStorage.setItem(`planner.schedule.${pid}`, sid);
  }, [pid, sid]);

  if (list.data && list.data.length === 0 && !creating)
    return (
      <div>
        <PageHeader title="Stripboard" description="Lay out scenes across shooting days. Cast numbers, page counts and conflicts update as you go." />
        <div className="p-6"><EmptyState title="No schedule yet">{canEdit && <Button variant="primary" className="mt-3" onClick={() => setCreating(true)}>Create a schedule</Button>}</EmptyState></div>
        {creating && <CreateSchedule onClose={() => setCreating(false)} onCreated={(id) => { setCreating(false); go("stripboard", id); }} />}
      </div>
    );

  const b = board.data;
  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title="Stripboard"
        description={b ? <>{b.schedule.dayCount} days · {b.schedule.scheduledScenes}/{b.schedule.totalScenes} scenes scheduled · {b.schedule.firstDate && `${formatDate(b.schedule.firstDate)} – ${formatDate(b.schedule.lastDate)}`}</> : "Loading…"}
        actions={
          <>
            <Select aria-label="Schedule version" value={sid ?? ""} onChange={(e) => go("stripboard", e.target.value)} className="w-auto min-w-72 max-w-full">
              {list.data?.map((s) => <option key={s.id} value={s.id}>{s.label} · {s.state.toLowerCase()}</option>)}
            </Select>
            {b && (
              <Button size="sm" onClick={() => act.run(() => client.download(client.scheduleCsvUrl(pid, b.schedule.id), "stripboard.csv"), "Exported stripboard.csv", { skipRefresh: true })}>
                Export CSV
              </Button>
            )}
            {canEdit && b && (
              <>
                <Button size="sm" onClick={async () => { const r = await act.run(() => client.branchSchedule(pid, b.schedule.id, `${b.schedule.label} (alt)`), "Branched"); if (r) go("stripboard", r.schedule.id); }}>Branch</Button>
                {b.schedule.state === "Draft"
                  ? <Button size="sm" onClick={() => act.run(() => client.updateSchedule(pid, b.schedule.id, { state: "Locked", expectedVersion: b.schedule.version }), "Schedule locked as baseline")}>Lock baseline</Button>
                  : <Badge tone="accent">locked baseline</Badge>}
                <Button size="sm" variant="primary" onClick={() => setCreating(true)}>New schedule</Button>
              </>
            )}
          </>
        }
      />
      <div className="space-y-3 px-6 pt-4">
        <ErrorBanner error={act.error ?? board.error ?? list.error} onDismiss={act.clear} />
        {b && <Issues board={b} />}
      </div>
      {b && <Board board={b} locations={locations.data ?? []} />}
      {creating && <CreateSchedule onClose={() => setCreating(false)} onCreated={(id) => { setCreating(false); go("stripboard", id); }} />}
    </div>
  );
}

function Issues({ board }: { board: Stripboard }) {
  const [open, setOpen] = useState(false);
  const errors = board.issues.filter((i) => i.severity === "error").length;
  const warnings = board.issues.filter((i) => i.severity === "warning").length;
  if (board.issues.length === 0) return <p className="text-xs text-ok">✓ No conflicts detected.</p>;
  return (
    <div className="border border-line">
      <button type="button" className="flex w-full items-center gap-3 px-3 py-2 text-left text-[13px]" onClick={() => setOpen(!open)} aria-expanded={open}>
        {errors > 0 && <Badge tone="danger">{errors} conflict{errors > 1 ? "s" : ""}</Badge>}
        {warnings > 0 && <Badge tone="warn">{warnings} warning{warnings > 1 ? "s" : ""}</Badge>}
        <span className="text-ink-muted">{board.issues.length - errors - warnings} notes</span>
        <span className="ml-auto text-xs text-ink-faint">{open ? "hide" : "show"}</span>
      </button>
      {open && (
        <ul className="max-h-48 overflow-y-auto border-t border-line text-[13px]">
          {board.issues.map((i, n) => (
            <li key={n} className="flex gap-3 border-b border-line px-3 py-1.5 last:border-0">
              <span className={cx("w-16 shrink-0 text-[11px] uppercase", i.severity === "error" ? "text-danger" : i.severity === "warning" ? "text-warn" : "text-ink-faint")}>{i.severity}</span>
              <span>{i.message}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function Board({ board, locations }: { board: Stripboard; locations: Resource[] }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  const editable = canEdit && board.schedule.state === "Draft";
  const [over, setOver] = useState<string | null>(null);
  const [editDay, setEditDay] = useState<ShootingDay | null>(null);
  const [editStrip, setEditStrip] = useState<Strip | null>(null);
  const sid = board.schedule.id;
  const issuesByWork = new Map<string, string[]>();
  for (const i of board.issues) if (i.workId && i.severity !== "info") issuesByWork.set(i.workId, [...(issuesByWork.get(i.workId) ?? []), i.message]);

  const drop = (dayId: string, afterWorkId: string | null) => async (e: DragEvent) => {
    e.preventDefault();
    setOver(null);
    const data = e.dataTransfer.getData(DRAG);
    if (!data || !editable) return;
    const { kind, id } = JSON.parse(data) as { kind: "work" | "scene"; id: string };
    if (kind === "work") await act.run(() => client.moveWork(pid, sid, id, { shootingDayId: dayId, afterWorkId }), "Strip moved");
    else await act.run(() => client.addWork(pid, sid, { sceneId: id, shootingDayId: dayId, afterWorkId }), "Scene scheduled");
  };

  return (
    <div className="flex min-h-0 flex-1 gap-0 overflow-hidden">
      <div className="flex min-w-0 flex-1 gap-3 overflow-x-auto p-6">
        {board.days.map((d) => (
          <DayColumn key={d.id} day={d} board={board} editable={editable} over={over === d.id}
            onEditDay={() => setEditDay(d)}
            onEditStrip={(s) => setEditStrip(s)}
            onDragOver={(e) => { if (editable) { e.preventDefault(); setOver(d.id); } }} onDragLeave={() => setOver(null)}
            onDrop={drop(d.id, d.strips.at(-1)?.workId ?? null)} issuesByWork={issuesByWork} />
        ))}
        {editable && (
          <button type="button" className="w-40 shrink-0 border border-dashed border-line text-xs text-ink-muted hover:border-line-strong hover:text-ink"
            onClick={() => act.run(() => client.addDay(pid, sid, {}), "Day added")}>+ add day</button>
        )}
      </div>
      <Unscheduled board={board} editable={editable} />
      {editDay && <DayDrawer scheduleId={sid} day={editDay} onClose={() => setEditDay(null)} />}
      {editStrip && <StripDrawer scheduleId={sid} strip={editStrip} editable={editable} locations={locations} onClose={() => setEditStrip(null)} />}
      {act.error ? <div className="fixed bottom-12 right-6 z-30 max-w-md"><ErrorBanner error={act.error} onDismiss={act.clear} /></div> : null}
    </div>
  );
}

function DayColumn({ day, board, editable, over, issuesByWork, onEditDay, onEditStrip, ...dnd }: {
  day: ShootingDay; board: Stripboard; editable: boolean; over: boolean; issuesByWork: Map<string, string[]>;
  onEditDay: () => void; onEditStrip: (s: Strip) => void;
  onDragOver: (e: DragEvent) => void; onDragLeave: () => void; onDrop: (e: DragEvent) => void;
}) {
  const { pid, go } = useProduct();
  const act = useAction();
  const load = day.windowMinutes ? day.estimatedMinutes / day.windowMinutes : 0;
  return (
    <section aria-label={`Day ${day.dayNumber}`} className={cx("surface-card flex w-68 shrink-0 flex-col overflow-hidden", over ? "border-accent ring-1 ring-accent/30" : "border-line")} {...dnd}>
      <header className="border-b border-line bg-sunken/60 px-3 py-2.5">
        <div className="flex items-baseline justify-between gap-2">
          <h3 className="font-mono text-[12px] font-semibold uppercase tracking-wide text-ink">Day {String(day.dayNumber).padStart(2, "0")}{day.unit !== "Main" ? <span className="ml-1 font-normal text-[10px] text-ink-faint">({day.unit})</span> : null}</h3>
          <span className="font-mono text-[11px] text-ink-muted">{formatDate(day.date, "long")}</span>
        </div>
        <div className="mt-1 flex flex-wrap gap-x-3 text-[11px] text-ink-faint">
          <span>{hm(day.callTime, "--:--")}–{hm(day.wrapTime, "--:--")}</span>
          <span>{day.pages} pg</span>
          <span className={load > 1 ? "text-warn" : ""}>{minutes(day.estimatedMinutes)} / {minutes(day.windowMinutes)}</span>
          {day.locations > 1 && <span className="text-warn">{day.locations - 1} move</span>}
        </div>
        {(day.sunrise || day.sunset || day.weatherForecast) && (
          <p className="mt-0.5 truncate text-[10px] text-ink-faint">
            {[day.sunrise && `☀ ${day.sunrise}`, day.sunset && `☾ ${day.sunset}`, day.weatherForecast].filter(Boolean).join(" · ")}
          </p>
        )}
        <div className="mt-1 flex items-center gap-2 text-[11px]">
          {day.hasReport && <Badge tone="ok">reported</Badge>}
          {day.latestCallSheet > 0 && <Badge>cs r{day.latestCallSheet}</Badge>}
          <span className="ml-auto flex gap-2">
            {editable && <button type="button" className="text-ink-muted underline underline-offset-4 hover:text-ink" onClick={onEditDay}>edit</button>}
            <button type="button" className="whitespace-nowrap text-ink-muted underline underline-offset-4 hover:text-ink" onClick={() => go("callsheets", day.id)}>call sheet</button>
          </span>
        </div>
      </header>
      <ol className="flex-1 space-y-1.5 p-2">
        {day.strips.map((s, i) => (
          <StripCard key={s.workId} strip={s} board={board} editable={editable} issues={issuesByWork.get(s.workId)}
            onEdit={() => onEditStrip(s)}
            onUp={i > 0 ? () => act.run(() => client.moveWork(pid, board.schedule.id, s.workId, { shootingDayId: day.id, afterWorkId: i > 1 ? day.strips[i - 2]!.workId : null })) : undefined}
            onDown={i < day.strips.length - 1 ? () => act.run(() => client.moveWork(pid, board.schedule.id, s.workId, { shootingDayId: day.id, afterWorkId: day.strips[i + 1]!.workId })) : undefined} />
        ))}
        {day.strips.length === 0 && <li className="py-6 text-center text-[11px] text-ink-faint">{editable ? "drop scenes here" : "no work"}</li>}
      </ol>
      {act.error ? <div className="p-2"><ErrorBanner error={act.error} onDismiss={act.clear} /></div> : null}
    </section>
  );
}

const STATUS: WorkStatus[] = ["Scheduled", "Completed", "Partial", "NotShot"];

function StripCard({ strip, board, editable, issues, onEdit, onUp, onDown }: {
  strip: Strip; board: Stripboard; editable: boolean; issues?: string[]; onEdit: () => void; onUp?: () => void; onDown?: () => void;
}) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  const [open, setOpen] = useState(false);
  const color = stripColor(strip.setting, strip.timeOfDay);
  return (
    <li draggable={editable} onDragStart={(e) => e.dataTransfer.setData(DRAG, JSON.stringify({ kind: "work", id: strip.workId }))}
      className={cx("rounded-xs border bg-surface text-[12px] transition-colors hover:border-line-strong", editable && "cursor-grab", strip.status === "Completed" && "opacity-65", strip.sceneRetired ? "border-danger bg-danger-soft/50" : "border-line")}
      style={{ borderLeft: `4px solid ${color}` }}>
      <button type="button" className="block w-full px-2 py-1.5 text-left" onClick={() => setOpen(!open)} aria-expanded={open}>
        <div className="flex items-center gap-2">
          <SceneNo n={strip.sceneNumber} />
          <span className="truncate text-ink">{strip.heading ?? strip.title}</span>
        </div>
        <div className="mt-1 flex flex-wrap items-center gap-x-2 text-[11px] text-ink-muted">
          <span>{strip.pages} pg</span>
          {strip.estimatedMinutes != null && <span>{minutes(strip.estimatedMinutes)}</span>}
          {strip.cast.length > 0 && <span title="Cast ID numbers">cast {strip.cast.join(",")}</span>}
          {strip.status !== "Scheduled" && <Badge tone={strip.status === "Completed" ? "ok" : "warn"}>{strip.status === "NotShot" ? "not shot" : strip.status.toLowerCase()}</Badge>}
          {issues && <span className="text-danger" title={issues.join("\n")}>⚠ {issues.length}</span>}
        </div>
      </button>
      {open && (
        <div className="space-y-2 border-t border-line px-2 py-2 text-[11px]">
          {strip.location && <p className="text-ink-muted">Location: {strip.location}</p>}
          {strip.note && <p className="text-ink-muted">Note: {strip.note}</p>}
          {issues?.map((m) => <p key={m} className="text-danger">{m}</p>)}
          {strip.cast.length > 0 && <p className="text-ink-muted">{strip.cast.map((n) => `${n}. ${board.cast.find((c) => c.number === n)?.character}`).join(" · ")}</p>}
          {canEdit && (
            <div className="flex flex-wrap items-center gap-2">
              <Select aria-label="Strip status" className="h-7 w-28 pl-2 pr-6 text-[11px]" value={strip.status}
                onChange={(e) => act.run(() => client.updateWork(pid, board.schedule.id, strip.workId, { status: e.target.value as WorkStatus }), "Status updated")}>
                {STATUS.map((s) => <option key={s} value={s}>{s === "NotShot" ? "not shot" : s.toLowerCase()}</option>)}
              </Select>
              <button type="button" className="underline underline-offset-4 hover:text-ink" onClick={onEdit}>edit details</button>
              {editable && (
                <>
                  <Select aria-label="Move to day" className="h-7 w-28 pl-2 pr-6 text-[11px]" value=""
                    onChange={(e) => e.target.value && act.run(() => client.moveWork(pid, board.schedule.id, strip.workId, { shootingDayId: e.target.value }), "Strip moved")}>
                    <option value="">move to…</option>
                    {board.days.map((d) => <option key={d.id} value={d.id}>day {d.dayNumber}</option>)}
                  </Select>
                  {onUp && <button type="button" className="underline underline-offset-4" onClick={onUp} aria-label="Move up">up</button>}
                  {onDown && <button type="button" className="underline underline-offset-4" onClick={onDown} aria-label="Move down">down</button>}
                  <button type="button" className="text-danger underline underline-offset-4" onClick={() => act.run(() => client.removeWork(pid, board.schedule.id, strip.workId), "Strip unscheduled")}>unschedule</button>
                </>
              )}
            </div>
          )}
          {act.error ? <ErrorBanner error={act.error} onDismiss={act.clear} /> : null}
        </div>
      )}
    </li>
  );
}

function DayDrawer({ scheduleId, day, onClose }: { scheduleId: string; day: ShootingDay; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [f, setF] = useState({
    date: day.date,
    unit: day.unit,
    callTime: hm(day.callTime, ""),
    wrapTime: hm(day.wrapTime, ""),
    sunrise: day.sunrise ?? "",
    sunset: day.sunset ?? "",
    weatherForecast: day.weatherForecast ?? "",
    notes: day.notes ?? "",
  });

  const save = async () => {
    const r = await act.run(() => client.updateDay(pid, scheduleId, day.id, {
      date: f.date || undefined,
      unit: f.unit.trim() || undefined,
      callTime: f.callTime || undefined,
      wrapTime: f.wrapTime || undefined,
      sunrise: f.sunrise,
      sunset: f.sunset,
      weatherForecast: f.weatherForecast,
      notes: f.notes,
      expectedVersion: day.version,
    }), `Day ${day.dayNumber} updated`);
    if (r) onClose();
  };

  const del = async () => {
    const r = await act.run(() => client.deleteDay(pid, scheduleId, day.id), `Day ${day.dayNumber} removed`);
    if (r) onClose();
  };

  return (
    <Drawer title={`Edit Day ${day.dayNumber}`} onClose={onClose} footer={
      <>
        <Button variant="danger" disabled={act.busy || day.hasReport} onClick={del} title={day.hasReport ? "Days with set records cannot be deleted" : undefined}>Delete day</Button>
        <Button onClick={onClose}>Cancel</Button>
        <Button variant="primary" disabled={act.busy} onClick={save}>Save</Button>
      </>
    }>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <div className="grid grid-cols-2 gap-3">
        <Field label="Date"><TextInput type="date" value={f.date} onChange={(e) => setF({ ...f, date: e.target.value })} /></Field>
        <Field label="Unit"><TextInput value={f.unit} placeholder="Main" onChange={(e) => setF({ ...f, unit: e.target.value })} /></Field>
      </div>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Call time"><TextInput type="time" value={f.callTime} onChange={(e) => setF({ ...f, callTime: e.target.value })} /></Field>
        <Field label="Wrap time"><TextInput type="time" value={f.wrapTime} onChange={(e) => setF({ ...f, wrapTime: e.target.value })} /></Field>
      </div>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Sunrise"><TextInput value={f.sunrise} placeholder="06:15" onChange={(e) => setF({ ...f, sunrise: e.target.value })} /></Field>
        <Field label="Sunset"><TextInput value={f.sunset} placeholder="19:45" onChange={(e) => setF({ ...f, sunset: e.target.value })} /></Field>
      </div>
      <Field label="Weather forecast"><TextInput value={f.weatherForecast} placeholder="Overcast, 14°C, 20% rain" onChange={(e) => setF({ ...f, weatherForecast: e.target.value })} /></Field>
      <Field label="Day notes"><TextArea value={f.notes} onChange={(e) => setF({ ...f, notes: e.target.value })} /></Field>
    </Drawer>
  );
}

function StripDrawer({ scheduleId, strip, editable, locations, onClose }: {
  scheduleId: string; strip: Strip; editable: boolean; locations: Resource[]; onClose: () => void;
}) {
  const { pid } = useProduct();
  const act = useAction();
  const [mins, setMins] = useState(strip.estimatedMinutes != null ? String(strip.estimatedMinutes) : "");
  const [locId, setLocId] = useState(strip.locationResourceId ?? "");
  const [note, setNote] = useState(strip.note ?? "");
  const [status, setStatus] = useState<WorkStatus>(strip.status);

  const save = async () => {
    const r = await act.run(() => client.updateWork(pid, scheduleId, strip.workId, {
      ...(editable ? {
        estimatedMinutes: mins === "" ? undefined : Number(mins),
        locationResourceId: locId || undefined,
        clearLocation: !locId && !!strip.locationResourceId,
      } : {}),
      status,
      note,
      expectedVersion: strip.version,
    }), "Strip updated");
    if (r) onClose();
  };

  return (
    <Drawer title={`Strip: Sc ${strip.sceneNumber ?? "—"}`} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy} onClick={save}>Save</Button></>}>
      <p className="text-xs text-ink-muted">{strip.heading ?? strip.title}</p>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Estimated duration (minutes)" hint={editable ? "Feeds day overload checks" : "Locked schedule: branch to change plan"}>
        <TextInput type="number" min={0} disabled={!editable} value={mins} placeholder="e.g. 90" onChange={(e) => setMins(e.target.value)} />
      </Field>
      <Field label="Shooting location" hint="Drives company-move checks and call sheet addresses">
        <Select disabled={!editable} value={locId} onChange={(e) => setLocId(e.target.value)}>
          <option value="">— unassigned —</option>
          {locations.map((l) => <option key={l.id} value={l.id}>{l.name}{l.address ? ` (${l.address})` : ""}</option>)}
        </Select>
      </Field>
      <Field label="Status">
        <Select value={status} onChange={(e) => setStatus(e.target.value as WorkStatus)}>
          {STATUS.map((s) => <option key={s} value={s}>{s === "NotShot" ? "Not shot" : s}</option>)}
        </Select>
      </Field>
      <Field label="Strip note"><TextArea value={note} onChange={(e) => setNote(e.target.value)} /></Field>
    </Drawer>
  );
}

function Unscheduled({ board, editable }: { board: Stripboard; editable: boolean }) {
  const { pid } = useProduct();
  const act = useAction();
  const [day, setDay] = useState(board.days[0]?.id ?? "");
  useEffect(() => { if (!board.days.some((d) => d.id === day)) setDay(board.days[0]?.id ?? ""); }, [board.days, day]);
  const add = (s: UnscheduledScene) => act.run(() => client.addWork(pid, board.schedule.id, { sceneId: s.sceneId, shootingDayId: day }), `Scene ${s.sceneNumber ?? ""} scheduled`);
  return (
    <aside className="flex w-72 shrink-0 flex-col border-l border-line" aria-label="Unscheduled scenes">
      <div className="border-b border-line px-4 py-3">
        <h2 className="section-label">Unscheduled · {board.unscheduled.length}</h2>
        {editable && board.days.length > 0 && (
          <Field label="Add to">
            <Select value={day} onChange={(e) => setDay(e.target.value)} className="h-8 text-xs">
              {board.days.map((d) => <option key={d.id} value={d.id}>Day {d.dayNumber} · {formatDate(d.date)}</option>)}
            </Select>
          </Field>
        )}
      </div>
      <ul className="flex-1 space-y-1.5 overflow-y-auto p-3">
        {board.unscheduled.map((s) => (
          <li key={s.sceneId} draggable={editable} onDragStart={(e) => e.dataTransfer.setData(DRAG, JSON.stringify({ kind: "scene", id: s.sceneId }))}
            className="flex items-center gap-2 border border-line bg-surface px-2 py-1.5 text-[12px]" style={{ borderLeft: `4px solid ${stripColor(s.setting, s.timeOfDay)}` }}>
            <SceneNo n={s.sceneNumber} />
            <span className="min-w-0 flex-1 truncate">{s.heading ?? s.title}<span className="block text-[11px] text-ink-faint">{s.pages} pg{s.cast.length ? ` · cast ${s.cast.join(",")}` : ""}</span></span>
            {editable && day && <button type="button" className="text-[11px] underline underline-offset-4" onClick={() => add(s)} aria-label={`Schedule scene ${s.sceneNumber ?? s.title}`}>add</button>}
          </li>
        ))}
        {board.unscheduled.length === 0 && <li className="py-6 text-center text-[11px] text-ok">Every scene is scheduled.</li>}
      </ul>
      <CastIndex board={board} />
      {act.error ? <div className="p-2"><ErrorBanner error={act.error} onDismiss={act.clear} /></div> : null}
    </aside>
  );
}

function CastIndex({ board }: { board: Stripboard }) {
  if (board.cast.length === 0) return null;
  return (
    <div className="max-h-60 overflow-y-auto border-t border-line px-4 py-3">
      <h2 className="section-label mb-2">Cast index</h2>
      <ol className="space-y-1 text-[12px]">
        {board.cast.map((c) => (
          <li key={c.characterId} className="flex gap-2">
            <span className="w-5 text-right tabular-nums text-ink-faint">{c.number}</span>
            <span className="flex-1 truncate">{c.character}<span className="text-ink-faint">{c.performer ? ` · ${c.performer}` : " · uncast"}</span></span>
            <span className="text-ink-faint">{c.scenes}</span>
          </li>
        ))}
      </ol>
    </div>
  );
}

function CreateSchedule({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [label, setLabel] = useState("Shooting schedule");
  const [start, setStart] = useState(() => new Date(Date.now() + 14 * 864e5).toISOString().slice(0, 10));
  const [days, setDays] = useState(5);
  const [skip, setSkip] = useState(true);
  return (
    <Drawer title="New schedule" onClose={onClose}
      footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy || !label.trim()}
        onClick={async () => { const r = await act.run(() => client.createSchedule(pid, { label, startDate: start, days, skipWeekends: skip }), "Schedule created"); if (r) onCreated(r.schedule.id); }}>Create</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Label"><TextInput value={label} onChange={(e) => setLabel(e.target.value)} /></Field>
      <Field label="First shooting day"><TextInput type="date" value={start} onChange={(e) => setStart(e.target.value)} /></Field>
      <Field label="Number of days"><TextInput type="number" min={1} max={200} value={days} onChange={(e) => setDays(Number(e.target.value))} /></Field>
      <label className="flex items-center gap-2 text-[13px]"><input type="checkbox" checked={skip} onChange={(e) => setSkip(e.target.checked)} /> Skip weekends</label>
    </Drawer>
  );
}
