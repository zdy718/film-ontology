import { useState } from "react";
import { client, downloadCsv, type PostTask, type PostTaskKind, type PostTaskStatus } from "@filmos/ontology-sdk";
import { Button, Drawer, ErrorBanner, Field, PageHeader, SceneNo, Select, TextArea, TextInput, cx, formatDate, useAction, useAsync, useProduct } from "@filmos/design-system";

const COLUMNS: PostTaskStatus[] = ["NotStarted", "InProgress", "InReview", "Blocked", "Approved"];
const KINDS: PostTaskKind[] = ["Edit", "Vfx", "Sound", "Music", "Color", "Titles", "Delivery", "Other"];
const label = (s: string) => s.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase();

export function TasksView() {
  const { pid, revision, canEdit } = useProduct();
  const tasks = useAsync(() => client.postTasks(pid), [pid, revision]);
  const media = useAsync(() => client.mediaAssets(pid), [pid, revision]);
  const act = useAction();
  const [kind, setKind] = useState<PostTaskKind | "">("");
  const [editing, setEditing] = useState<PostTask | "new" | null>(null);
  const [dragId, setDragId] = useState<string | null>(null);
  const [dropCol, setDropCol] = useState<PostTaskStatus | null>(null);
  const rows = (tasks.data ?? []).filter((t) => !kind || t.kind === kind);
  const assetName = (id: string | null) => media.data?.find((m) => m.id === id)?.name;

  const moveStatus = (task: PostTask, status: PostTaskStatus) => {
    if (task.status === status || !canEdit) return;
    void act.run(() => client.updatePostTask(pid, task.id, { status, expectedVersion: task.version }), `Moved to ${label(status)}`);
  };

  const exportCsv = () => {
    const csvRows = rows.map((t) => [
      t.title, t.kind, t.status, t.assignee ?? "", t.dueDate ?? "", t.sceneNumber ?? "", t.shotNumber ?? "",
      assetName(t.assetId) ?? "", t.overdue ? "Yes" : "No", t.notes ?? "",
    ]);
    downloadCsv("post-tasks.csv", [["Title", "Department", "Status", "Assignee", "Due Date", "Scene", "Shot", "Asset", "Overdue", "Notes"], ...csvRows]);
  };

  return (
    <div className="flex h-full flex-col">
      <PageHeader title="Post tasks" description="Editorial, VFX, sound, music, color and delivery work, linked to the scenes, shots and media assets it touches."
        actions={
          <>
            <Select aria-label="Department" className="w-40" value={kind} onChange={(e) => setKind(e.target.value as PostTaskKind)}>
              <option value="">all departments</option>
              {KINDS.map((k) => <option key={k}>{k}</option>)}
            </Select>
            <Button onClick={exportCsv} disabled={rows.length === 0}>Export CSV</Button>
            {canEdit && <Button variant="primary" onClick={() => setEditing("new")}>New task</Button>}
          </>
        } />
      <ErrorBanner error={tasks.error ?? act.error} onDismiss={act.clear} />
      <div className="grid min-h-0 flex-1 grid-cols-5 gap-3 overflow-x-auto p-6">
        {COLUMNS.map((c, colIdx) => {
          const col = rows.filter((t) => t.status === c);
          return (
            <section
              key={c}
              className={cx("flex min-w-52 flex-col border", dropCol === c ? "border-accent bg-accent-soft/20" : "border-line")}
              onDragOver={(e) => { if (!canEdit) return; e.preventDefault(); setDropCol(c); }}
              onDragLeave={() => setDropCol((cur) => (cur === c ? null : cur))}
              onDrop={(e) => {
                e.preventDefault();
                setDropCol(null);
                const id = e.dataTransfer.getData("text/plain") || dragId;
                const task = rows.find((x) => x.id === id);
                if (task) moveStatus(task, c);
                setDragId(null);
              }}
            >
              <h2 className="section-label border-b border-line px-3 py-2">{label(c)} · {col.length}</h2>
              <ul className="flex-1 space-y-2 overflow-y-auto p-2">
                {col.map((t) => (
                  <li
                    key={t.id}
                    draggable={canEdit}
                    onDragStart={(e) => { e.dataTransfer.setData("text/plain", t.id); setDragId(t.id); }}
                    onDragEnd={() => { setDragId(null); setDropCol(null); }}
                    className={cx("border bg-surface", t.overdue ? "border-danger/60" : "border-line")}
                  >
                    <button className="w-full px-2.5 py-2 text-left text-[12px] hover:bg-sunken/60" onClick={() => canEdit && setEditing(t)}>
                      <span className="text-[10px] uppercase tracking-[0.08em] text-ink-faint">{t.kind}</span>
                      <span className="mt-0.5 block text-ink">{t.title}</span>
                      <span className="mt-1 flex flex-wrap items-center gap-2 text-[11px] text-ink-muted">
                        {t.sceneNumber && <SceneNo n={t.sceneNumber} />}
                        {t.shotNumber && <span>shot {t.shotNumber}</span>}
                        {assetName(t.assetId) && <span className="truncate max-w-36">{assetName(t.assetId)}</span>}
                        {t.assignee && <span>{t.assignee}</span>}
                        {t.dueDate && <span className={t.overdue ? "text-danger" : ""}>due {formatDate(t.dueDate)}</span>}
                      </span>
                    </button>
                    {canEdit && (
                      <div className="flex items-center justify-between border-t border-line px-2 py-1 text-[11px] text-ink-faint">
                        <button
                          type="button"
                          aria-label={`Move ${t.title} back to ${colIdx > 0 ? label(COLUMNS[colIdx - 1]!) : ""}`}
                          disabled={colIdx === 0 || act.busy}
                          onClick={() => colIdx > 0 && moveStatus(t, COLUMNS[colIdx - 1]!)}
                          className="px-1 hover:text-ink disabled:opacity-30"
                        >←</button>
                        <button type="button" onClick={() => setEditing(t)} className="hover:text-ink">edit</button>
                        <button
                          type="button"
                          aria-label={`Move ${t.title} forward to ${colIdx < COLUMNS.length - 1 ? label(COLUMNS[colIdx + 1]!) : ""}`}
                          disabled={colIdx === COLUMNS.length - 1 || act.busy}
                          onClick={() => colIdx < COLUMNS.length - 1 && moveStatus(t, COLUMNS[colIdx + 1]!)}
                          className="px-1 hover:text-ink disabled:opacity-30"
                        >→</button>
                      </div>
                    )}
                  </li>
                ))}
              </ul>
            </section>
          );
        })}
      </div>
      {editing && <TaskDrawer task={editing === "new" ? null : editing} onClose={() => setEditing(null)} />}
    </div>
  );
}

function TaskDrawer({ task, onClose }: { task: PostTask | null; onClose: () => void }) {
  const { pid } = useProduct();
  const scenes = useAsync(() => client.scenes(pid), [pid]);
  const shots = useAsync(() => client.shots(pid), [pid]);
  const media = useAsync(() => client.mediaAssets(pid), [pid]);
  const act = useAction();
  const [f, setF] = useState({
    kind: task?.kind ?? "Edit",
    title: task?.title ?? "",
    status: task?.status ?? "NotStarted",
    assignee: task?.assignee ?? "",
    dueDate: task?.dueDate ?? "",
    sceneId: task?.sceneId ?? "",
    shotId: task?.shotId ?? "",
    assetId: task?.assetId ?? "",
    notes: task?.notes ?? "",
  });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  const filteredShots = (shots.data ?? []).filter((s) => !f.sceneId || s.sceneId === f.sceneId);

  const save = async () => {
    const body = {
      kind: f.kind as PostTaskKind,
      title: f.title.trim(),
      status: f.status as PostTaskStatus,
      assignee: f.assignee || undefined,
      dueDate: f.dueDate || undefined,
      sceneId: f.sceneId || undefined,
      shotId: f.shotId || undefined,
      assetId: f.assetId || undefined,
      notes: f.notes || undefined,
    };
    const r = await act.run(() => task ? client.updatePostTask(pid, task.id, { ...body, expectedVersion: task.version }) : client.addPostTask(pid, body), "Task saved");
    if (r) onClose();
  };
  return (
    <Drawer title={task ? task.title : "New post task"} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" onClick={save} disabled={act.busy || !f.title.trim()}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Title"><TextInput value={f.title} onChange={set("title")} /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Department"><Select value={f.kind} onChange={set("kind")}>{KINDS.map((k) => <option key={k}>{k}</option>)}</Select></Field>
        <Field label="Status"><Select value={f.status} onChange={set("status")}>{COLUMNS.map((c) => <option key={c} value={c}>{label(c)}</option>)}</Select></Field>
        <Field label="Assignee"><TextInput value={f.assignee} onChange={set("assignee")} /></Field>
        <Field label="Due"><TextInput type="date" value={f.dueDate} onChange={set("dueDate")} /></Field>
      </div>
      <Field label="Scene">
        <Select value={f.sceneId} onChange={(e) => setF({ ...f, sceneId: e.target.value, shotId: "" })}>
          <option value="">—</option>
          {scenes.data?.filter((s) => s.status !== "Retired").map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}
        </Select>
      </Field>
      <Field label="Shot">
        <Select value={f.shotId} onChange={set("shotId")}>
          <option value="">—</option>
          {filteredShots.map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ? `Sc. ${s.sceneNumber} · ` : ""}Shot {s.number} — {s.description.slice(0, 44)}</option>)}
        </Select>
      </Field>
      <Field label="Media asset">
        <Select value={f.assetId} onChange={set("assetId")}>
          <option value="">—</option>
          {(media.data ?? []).map((m) => <option key={m.id} value={m.id}>{m.name} ({m.kind})</option>)}
        </Select>
      </Field>
      <Field label="Notes"><TextArea value={f.notes} onChange={set("notes")} /></Field>
    </Drawer>
  );
}
