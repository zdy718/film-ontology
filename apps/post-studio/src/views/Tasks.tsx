import { useState } from "react";
import { client, type PostTask, type PostTaskKind, type PostTaskStatus } from "@filmos/ontology-sdk";
import { Button, Drawer, ErrorBanner, Field, PageHeader, SceneNo, Select, TextArea, TextInput, cx, formatDate, useAction, useAsync, useProduct } from "@filmos/design-system";

const COLUMNS: PostTaskStatus[] = ["NotStarted", "InProgress", "InReview", "Blocked", "Approved"];
const KINDS: PostTaskKind[] = ["Edit", "Vfx", "Sound", "Music", "Color", "Titles", "Delivery", "Other"];
const label = (s: string) => s.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase();

export function TasksView() {
  const { pid, revision, canEdit } = useProduct();
  const tasks = useAsync(() => client.postTasks(pid), [pid, revision]);
  const [kind, setKind] = useState<PostTaskKind | "">("");
  const [editing, setEditing] = useState<PostTask | "new" | null>(null);
  const rows = (tasks.data ?? []).filter((t) => !kind || t.kind === kind);
  return (
    <div className="flex h-full flex-col">
      <PageHeader title="Post tasks" description="Editorial, VFX, sound, music, color and delivery work, linked to the scenes and shots it touches."
        actions={<><Select aria-label="Department" className="w-40" value={kind} onChange={(e) => setKind(e.target.value as PostTaskKind)}><option value="">all departments</option>{KINDS.map((k) => <option key={k}>{k}</option>)}</Select>{canEdit && <Button variant="primary" onClick={() => setEditing("new")}>New task</Button>}</>} />
      <ErrorBanner error={tasks.error} />
      <div className="grid min-h-0 flex-1 grid-cols-5 gap-3 overflow-x-auto p-6">
        {COLUMNS.map((c) => {
          const col = rows.filter((t) => t.status === c);
          return (
            <section key={c} className="flex min-w-52 flex-col border border-line">
              <h2 className="section-label border-b border-line px-3 py-2">{label(c)} · {col.length}</h2>
              <ul className="flex-1 space-y-2 overflow-y-auto p-2">
                {col.map((t) => (
                  <li key={t.id}>
                    <button className={cx("w-full border bg-surface px-2.5 py-2 text-left text-[12px] hover:border-line-strong", t.overdue ? "border-danger/60" : "border-line")} onClick={() => canEdit && setEditing(t)}>
                      <span className="text-[10px] uppercase tracking-[0.08em] text-ink-faint">{t.kind}</span>
                      <span className="mt-0.5 block text-ink">{t.title}</span>
                      <span className="mt-1 flex flex-wrap items-center gap-2 text-[11px] text-ink-muted">
                        {t.sceneNumber && <SceneNo n={t.sceneNumber} />}
                        {t.shotNumber && <span>shot {t.shotNumber}</span>}
                        {t.assignee && <span>{t.assignee}</span>}
                        {t.dueDate && <span className={t.overdue ? "text-danger" : ""}>due {formatDate(t.dueDate)}</span>}
                      </span>
                    </button>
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
  const act = useAction();
  const [f, setF] = useState({ kind: task?.kind ?? "Edit", title: task?.title ?? "", status: task?.status ?? "NotStarted", assignee: task?.assignee ?? "", dueDate: task?.dueDate ?? "", sceneId: task?.sceneId ?? "", notes: task?.notes ?? "" });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  const save = async () => {
    const body = { ...f, kind: f.kind as PostTaskKind, status: f.status as PostTaskStatus, dueDate: f.dueDate || undefined, sceneId: f.sceneId || undefined };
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
      <Field label="Scene"><Select value={f.sceneId} onChange={set("sceneId")}><option value="">—</option>{scenes.data?.filter((s) => s.status !== "Retired").map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}</Select></Field>
      <Field label="Notes"><TextArea value={f.notes} onChange={set("notes")} /></Field>
    </Drawer>
  );
}
