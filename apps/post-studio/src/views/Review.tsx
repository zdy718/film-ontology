import { useState } from "react";
import { client, type ReviewNote } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, PageHeader, Select, Tabs, TextInput, cx, formatTime, useAction, useAsync, useProduct } from "@filmos/design-system";

/** Frames → timecode at the sequence rate (non-drop). */
function tc(frame: number | null, fps: number) {
  if (frame == null) return "—";
  const f = Math.round(fps);
  const s = Math.floor(frame / f);
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${pad(Math.floor(s / 3600))}:${pad(Math.floor(s / 60) % 60)}:${pad(s % 60)}:${pad(frame % f)}`;
}

export function ReviewView() {
  const { pid, revision, canEdit } = useProduct();
  const seqs = useAsync(() => client.editorialSequences(pid), [pid]);
  const [seq, setSeq] = useState<string>("");
  const sequence = seqs.data?.find((s) => s.id === seq) ?? seqs.data?.[0];
  const notes = useAsync(() => client.reviewNotes(pid, sequence ? { sequenceId: sequence.id } : undefined), [pid, sequence?.id, revision]);
  const [status, setStatus] = useState<"Open" | "all">("Open");
  const act = useAction();
  const [form, setForm] = useState({ tcIn: "", text: "", category: "Picture" });
  const fps = sequence?.frameRate.fps ?? 24;
  const rows = (notes.data ?? []).filter((n) => status === "all" || n.status === "Open");
  const parseTc = (s: string) => {
    const p = s.split(":").map(Number);
    if (p.length !== 4 || p.some(Number.isNaN)) return undefined;
    return ((p[0]! * 3600 + p[1]! * 60 + p[2]!) * Math.round(fps)) + p[3]!;
  };
  return (
    <div>
      <PageHeader title="Review notes" description="Notes pinned to a frame range of a cut. Addressing a note never deletes it."
        actions={<Select aria-label="Sequence" className="w-64" value={sequence?.id ?? ""} onChange={(e) => setSeq(e.target.value)}>{seqs.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}</Select>} />
      <div className="space-y-4 p-6">
        <ErrorBanner error={notes.error ?? act.error} onDismiss={act.clear} />
        {canEdit && sequence && (
          <form className="flex flex-wrap gap-2 border border-line p-3" onSubmit={async (e) => {
            e.preventDefault();
            if (!form.text.trim()) return;
            const r = await act.run(() => client.addReviewNote(pid, { sequenceId: sequence.id, inFrame: parseTc(form.tcIn), text: form.text, category: form.category }), "Note added");
            if (r) setForm({ ...form, text: "" });
          }}>
            <TextInput aria-label="Timecode in" placeholder="00:01:23:12" className="w-32 font-mono" value={form.tcIn} onChange={(e) => setForm({ ...form, tcIn: e.target.value })} />
            <Select aria-label="Category" className="w-32" value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })}>{["Picture", "Sound", "Music", "VFX", "Color", "Story"].map((c) => <option key={c}>{c}</option>)}</Select>
            <TextInput aria-label="Note" className="min-w-64 flex-1" placeholder="note…" value={form.text} onChange={(e) => setForm({ ...form, text: e.target.value })} />
            <Button type="submit" variant="primary">Add note</Button>
          </form>
        )}
        <Tabs label="Status" value={status} onChange={setStatus} options={[{ id: "Open", label: `open (${notes.data?.filter((n) => n.status === "Open").length ?? 0})` }, { id: "all", label: "all" }]} />
        <ul className="divide-y divide-line border border-line">
          {rows.map((n) => <NoteRow key={n.id} n={n} fps={fps} />)}
          {rows.length === 0 && <li className="px-4 py-6 text-center text-[12px] text-ink-faint">No notes.</li>}
        </ul>
      </div>
    </div>
  );
}

function NoteRow({ n, fps }: { n: ReviewNote; fps: number }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  return (
    <li className={cx("flex flex-wrap items-start gap-3 px-4 py-2.5 text-[13px]", n.status !== "Open" && "opacity-60")}>
      <span className="w-28 shrink-0 font-mono text-[12px] tabular-nums text-ink-muted">{tc(n.inFrame, fps)}{n.outFrame != null && <span className="block text-ink-faint">→ {tc(n.outFrame, fps)}</span>}</span>
      {n.category && <span className="w-16 shrink-0 text-[11px] uppercase tracking-[0.06em] text-ink-faint">{n.category}</span>}
      <span className="min-w-48 flex-1">{n.text}{n.assetName && <span className="block text-[11px] text-ink-faint">on {n.assetName}</span>}</span>
      <span className="shrink-0 text-[11px] text-ink-faint">{n.author} · {formatTime(n.createdAt)}</span>
      {canEdit ? (
        <select aria-label="Note status" className="bg-transparent text-[12px]" value={n.status} onChange={(e) => act.run(() => client.updateReviewNote(pid, n.id, { status: e.target.value as ReviewNote["status"], expectedVersion: n.version }), "Note updated")}>
          {["Open", "Addressed", "Closed"].map((s) => <option key={s}>{s}</option>)}
        </select>
      ) : <Badge tone={n.status === "Open" ? "warn" : "ok"}>{n.status}</Badge>}
    </li>
  );
}
