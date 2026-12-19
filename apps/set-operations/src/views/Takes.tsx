import { useState } from "react";
import { client, type Take, type TakeStatus } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, SceneNo, Select, Tabs, TextArea, TextInput, cx, formatDuration, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { TAKE_TONE, takeLabel } from "../shared";

export function TakesView() {
  const { pid, revision, canEdit } = useProduct();
  const takes = useAsync(() => client.takes(pid), [pid, revision]);
  const [filter, setFilter] = useState<"all" | TakeStatus>("all");
  const [q, setQ] = useState("");
  const [editing, setEditing] = useState<Take | null>(null);
  const act = useAction();
  const rows = (takes.data ?? []).filter((t) => (filter === "all" || t.status === filter) && (!q || `${t.slate} ${t.sceneNumber} ${t.notes ?? ""} ${t.cameraRoll ?? ""}`.toLowerCase().includes(q.toLowerCase())));
  return (
    <div>
      <PageHeader title="Take log" description="Every take, linked to its shot and scene. Circled takes travel on to Post Studio and PreCut."
        actions={
          <>
            <TextInput aria-label="Search takes" placeholder="slate, scene, note…" className="w-56" value={q} onChange={(e) => setQ(e.target.value)} />
            <Button size="sm" onClick={() => act.run(() => client.download(client.takesCsvUrl(pid), "takes.csv"), "Exported takes.csv", { skipRefresh: true })}>Export CSV</Button>
          </>
        } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={takes.error ?? act.error} onDismiss={act.clear} />
        <Tabs label="Status" value={filter} onChange={setFilter} options={[{ id: "all" as const, label: `all (${takes.data?.length ?? 0})` },
          ...(["Circled", "Good", "NoGood", "Incomplete", "Wild"] as TakeStatus[]).map((s) => ({ id: s, label: `${takeLabel(s)} (${takes.data?.filter((t) => t.status === s).length ?? 0})` }))]} />
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Sc</th><th className={table.th}>Slate</th><th className={table.th}>Cam</th><th className={table.th}>Day</th><th className={table.th}>Rolls</th><th className={`${table.th} text-right`}>Dur</th><th className={table.th}>Status</th><th className={`${table.th} text-right`}>Media</th><th className={table.th}>Notes</th><th className={table.th} /></tr></thead>
          <tbody>
            {rows.map((t) => (
              <tr key={t.id} className={table.row}>
                <td className={table.td}><SceneNo n={t.sceneNumber} /></td>
                <td className={cx(table.td, "tabular-nums")}>{t.slate}-{t.takeNumber}</td>
                <td className={table.td}>{t.camera}</td>
                <td className={table.td}>{t.dayNumber ? `day ${t.dayNumber}` : "—"}</td>
                <td className={cx(table.td, "text-ink-faint")}>{t.cameraRoll ?? "—"} / {t.soundRoll ?? "—"}</td>
                <td className={table.num}>{formatDuration(t.durationSeconds)}</td>
                <td className={table.td}>
                  {canEdit ? (
                    <select aria-label={`Status of ${t.slate}-${t.takeNumber}`} className="bg-transparent text-[12px]" value={t.status}
                      onChange={(e) => act.run(() => client.updateTake(pid, t.id, { status: e.target.value as TakeStatus, expectedVersion: t.version }), "Take updated")}>
                      {(["Circled", "Good", "NoGood", "Incomplete", "Wild"] as TakeStatus[]).map((s) => <option key={s} value={s}>{takeLabel(s)}</option>)}
                    </select>
                  ) : <Badge tone={TAKE_TONE[t.status]}>{takeLabel(t.status)}</Badge>}
                </td>
                <td className={table.num}>{t.mediaCount || <span className="text-ink-faint">0</span>}</td>
                <td className={cx(table.td, "text-ink-muted")}>{t.notes}</td>
                <td className={table.td}>
                  {canEdit && <button type="button" className="text-xs underline underline-offset-4 hover:text-ink" onClick={() => setEditing(t)}>edit</button>}
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={10} className="px-3 py-6 text-center text-[12px] text-ink-faint">No takes.</td></tr>}
          </tbody>
        </table>
      </div>
      {editing && <TakeDrawer take={editing} onClose={() => setEditing(null)} />}
    </div>
  );
}

function TakeDrawer({ take, onClose }: { take: Take; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [slate, setSlate] = useState(take.slate);
  const [durationSeconds, setDurationSeconds] = useState(take.durationSeconds != null ? String(take.durationSeconds) : "");
  const [cameraRoll, setCameraRoll] = useState(take.cameraRoll ?? "");
  const [soundRoll, setSoundRoll] = useState(take.soundRoll ?? "");
  const [recordedAt, setRecordedAt] = useState(take.recordedAt?.slice(0, 5) ?? "");
  const [status, setStatus] = useState<TakeStatus>(take.status);
  const [notes, setNotes] = useState(take.notes ?? "");

  const save = async () => {
    const r = await act.run(() => client.updateTake(pid, take.id, {
      slate: slate.trim() || undefined,
      durationSeconds: durationSeconds === "" ? undefined : Number(durationSeconds),
      cameraRoll,
      soundRoll,
      recordedAt: recordedAt || undefined,
      status,
      notes,
      expectedVersion: take.version,
    }), "Take updated");
    if (r) onClose();
  };

  return (
    <Drawer title={`Edit take ${take.slate}-${take.takeNumber}${take.camera}`} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy} onClick={save}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <div className="grid grid-cols-2 gap-3">
        <Field label="Slate"><TextInput value={slate} onChange={(e) => setSlate(e.target.value)} /></Field>
        <Field label="Duration (seconds)"><TextInput type="number" min={0} value={durationSeconds} onChange={(e) => setDurationSeconds(e.target.value)} /></Field>
      </div>
      <div className="grid grid-cols-3 gap-3">
        <Field label="Camera roll"><TextInput value={cameraRoll} onChange={(e) => setCameraRoll(e.target.value)} /></Field>
        <Field label="Sound roll"><TextInput value={soundRoll} onChange={(e) => setSoundRoll(e.target.value)} /></Field>
        <Field label="Recorded at"><TextInput type="time" value={recordedAt} onChange={(e) => setRecordedAt(e.target.value)} /></Field>
      </div>
      <Field label="Status">
        <Select value={status} onChange={(e) => setStatus(e.target.value as TakeStatus)}>
          {(["Circled", "Good", "NoGood", "Incomplete", "Wild"] as TakeStatus[]).map((s) => <option key={s} value={s}>{takeLabel(s)}</option>)}
        </Select>
      </Field>
      <Field label="Notes"><TextArea value={notes} onChange={(e) => setNotes(e.target.value)} /></Field>
    </Drawer>
  );
}
