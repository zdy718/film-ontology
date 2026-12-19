import { useState } from "react";
import { client, downloadCsv, type ReviewNote } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, Tabs, TextArea, TextInput, cx, formatTime, useAction, useAsync, useProduct } from "@filmos/design-system";

const CATEGORIES = ["Picture", "Sound", "Music", "VFX", "Color", "Story"];

/** Frames → timecode at the sequence rate (non-drop). */
function tc(frame: number | null, fps: number) {
  if (frame == null) return "—";
  const f = Math.max(1, Math.round(fps));
  const s = Math.floor(frame / f);
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${pad(Math.floor(s / 3600))}:${pad(Math.floor(s / 60) % 60)}:${pad(s % 60)}:${pad(frame % f)}`;
}

/** Strict HH:MM:SS:FF parser that surfaces validation errors instead of silently ignoring malformed timecode. */
function parseTcStrict(raw: string, fps: number): { frame?: number; error?: string } {
  const s = raw.trim();
  if (!s) return { frame: undefined };
  const m = /^(\d{1,2}):(\d{2}):(\d{2}):(\d{2})$/.exec(s);
  if (!m) return { error: `Invalid timecode "${s}" — use HH:MM:SS:FF (e.g. 00:01:23:12).` };
  const [hh, mm, ss, ff] = m.slice(1).map(Number) as [number, number, number, number];
  const f = Math.max(1, Math.round(fps));
  if (mm >= 60 || ss >= 60 || ff >= f) {
    return { error: `Timecode "${s}" out of range for ${f} fps.` };
  }
  return { frame: ((hh * 3600 + mm * 60 + ss) * f) + ff };
}

export function ReviewView() {
  const { pid, revision, canEdit } = useProduct();
  const seqs = useAsync(() => client.editorialSequences(pid), [pid]);
  const media = useAsync(() => client.mediaAssets(pid), [pid, revision]);
  const [targetKind, setTargetKind] = useState<"sequence" | "asset" | "all">("sequence");
  const [seqId, setSeqId] = useState<string>("");
  const [assetId, setAssetId] = useState<string>("");
  const sequence = seqs.data?.find((s) => s.id === seqId) ?? seqs.data?.[0];
  const asset = media.data?.find((a) => a.id === assetId) ?? media.data?.[0];

  const query = targetKind === "sequence" && sequence
    ? { sequenceId: sequence.id }
    : targetKind === "asset" && asset
      ? { assetId: asset.id }
      : undefined;
  const notes = useAsync(() => client.reviewNotes(pid, query), [pid, targetKind, sequence?.id, asset?.id, revision]);

  const [status, setStatus] = useState<"Open" | "all">("Open");
  const [editing, setEditing] = useState<ReviewNote | null>(null);
  const [tcError, setTcError] = useState<string | null>(null);
  const act = useAction();
  const [form, setForm] = useState({ tcIn: "", tcOut: "", text: "", category: "Picture" });
  const fps = targetKind === "asset" ? (Number(asset?.frameRate) || 24) : (sequence?.frameRate.fps ?? 24);
  const rows = (notes.data ?? []).filter((n) => status === "all" || n.status === "Open");

  const activeTarget = targetKind === "sequence"
    ? (sequence ? { sequenceId: sequence.id } : null)
    : targetKind === "asset"
      ? (asset ? { assetId: asset.id } : null)
      : (sequence ? { sequenceId: sequence.id } : asset ? { assetId: asset.id } : null);

  const exportCsv = () => {
    const csvRows = rows.map((n) => [
      n.sequenceName ?? "", n.assetName ?? "", tc(n.inFrame, fps), tc(n.outFrame, fps),
      n.category ?? "", n.status, n.author ?? "", n.createdAt, n.text,
    ]);
    downloadCsv("review-notes.csv", [["Sequence", "Asset", "In TC", "Out TC", "Category", "Status", "Author", "Created", "Note"], ...csvRows]);
  };

  return (
    <div>
      <PageHeader title="Review notes" description="Notes pinned to a frame range of a cut or media asset. Addressing a note never deletes it."
        actions={
          <>
            <Select aria-label="Review target type" className="w-36" value={targetKind} onChange={(e) => setTargetKind(e.target.value as "sequence" | "asset" | "all")}>
              <option value="sequence">Cut sequence</option>
              <option value="asset">Media asset</option>
              <option value="all">All notes</option>
            </Select>
            {targetKind === "sequence" && (
              <Select aria-label="Sequence" className="w-60" value={sequence?.id ?? ""} onChange={(e) => setSeqId(e.target.value)}>
                {(seqs.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
                {(seqs.data?.length ?? 0) === 0 && <option value="">No sequences</option>}
              </Select>
            )}
            {targetKind === "asset" && (
              <Select aria-label="Media asset" className="w-60" value={asset?.id ?? ""} onChange={(e) => setAssetId(e.target.value)}>
                {(media.data ?? []).map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}
                {(media.data?.length ?? 0) === 0 && <option value="">No media assets</option>}
              </Select>
            )}
            <Button onClick={exportCsv} disabled={rows.length === 0}>Export CSV</Button>
          </>
        } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={notes.error ?? act.error ?? tcError} onDismiss={() => { act.clear(); setTcError(null); }} />
        {canEdit && activeTarget && (
          <form className="flex flex-wrap gap-2 border border-line p-3" onSubmit={async (e) => {
            e.preventDefault();
            setTcError(null);
            if (!form.text.trim()) return;
            const parsedIn = parseTcStrict(form.tcIn, fps);
            if (parsedIn.error) { setTcError(parsedIn.error); return; }
            const parsedOut = parseTcStrict(form.tcOut, fps);
            if (parsedOut.error) { setTcError(parsedOut.error); return; }
            if (parsedIn.frame != null && parsedOut.frame != null && parsedIn.frame > parsedOut.frame) {
              setTcError("Out timecode must be at or after in timecode.");
              return;
            }
            const r = await act.run(
              () => client.addReviewNote(pid, {
                ...activeTarget,
                inFrame: parsedIn.frame,
                outFrame: parsedOut.frame,
                text: form.text.trim(),
                category: form.category,
              }),
              "Note added",
            );
            if (r) setForm({ ...form, text: "", tcIn: "", tcOut: "" });
          }}>
            <TextInput aria-label="Timecode in" placeholder="In 00:01:23:12" className="w-32 font-mono" value={form.tcIn} onChange={(e) => setForm({ ...form, tcIn: e.target.value })} />
            <TextInput aria-label="Timecode out" placeholder="Out (optional)" className="w-32 font-mono" value={form.tcOut} onChange={(e) => setForm({ ...form, tcOut: e.target.value })} />
            <Select aria-label="Category" className="w-28" value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })}>{CATEGORIES.map((c) => <option key={c}>{c}</option>)}</Select>
            <TextInput aria-label="Note" className="min-w-64 flex-1" placeholder={`note on ${targetKind === "asset" ? asset?.name : sequence?.name}…`} value={form.text} onChange={(e) => setForm({ ...form, text: e.target.value })} />
            <Button type="submit" variant="primary" disabled={act.busy || !form.text.trim()}>Add note</Button>
          </form>
        )}
        <Tabs label="Status" value={status} onChange={setStatus} options={[{ id: "Open", label: `open (${notes.data?.filter((n) => n.status === "Open").length ?? 0})` }, { id: "all", label: `all (${notes.data?.length ?? 0})` }]} />
        <ul className="divide-y divide-line border border-line">
          {rows.map((n) => <NoteRow key={n.id} n={n} fps={fps} onEdit={canEdit ? () => setEditing(n) : undefined} />)}
          {rows.length === 0 && <li className="px-4 py-6 text-center text-[12px] text-ink-faint">No notes.</li>}
        </ul>
      </div>
      {editing && <NoteDrawer note={editing} fps={fps} onClose={() => setEditing(null)} />}
    </div>
  );
}

function NoteRow({ n, fps, onEdit }: { n: ReviewNote; fps: number; onEdit?: () => void }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  return (
    <li className={cx("flex flex-wrap items-start gap-3 px-4 py-2.5 text-[13px]", n.status !== "Open" && "opacity-60")}>
      <span className="w-28 shrink-0 font-mono text-[12px] tabular-nums text-ink-muted">{tc(n.inFrame, fps)}{n.outFrame != null && <span className="block text-ink-faint">→ {tc(n.outFrame, fps)}</span>}</span>
      {n.category && <span className="w-16 shrink-0 text-[11px] uppercase tracking-[0.06em] text-ink-faint">{n.category}</span>}
      <span className="min-w-48 flex-1">
        {n.text}
        {(n.sequenceName || n.assetName) && (
          <span className="block text-[11px] text-ink-faint">
            {[n.sequenceName && `cut: ${n.sequenceName}`, n.assetName && `asset: ${n.assetName}`].filter(Boolean).join(" · ")}
          </span>
        )}
      </span>
      <span className="shrink-0 text-[11px] text-ink-faint">{n.author} · {formatTime(n.createdAt)}</span>
      {canEdit ? (
        <div className="flex items-center gap-2">
          <select aria-label="Note status" className="bg-transparent text-[12px]" value={n.status} onChange={(e) => act.run(() => client.updateReviewNote(pid, n.id, { status: e.target.value as ReviewNote["status"], expectedVersion: n.version }), "Note updated")}>
            {["Open", "Addressed", "Closed"].map((s) => <option key={s}>{s}</option>)}
          </select>
          {onEdit && <Button size="sm" variant="ghost" onClick={onEdit}>Edit</Button>}
        </div>
      ) : <Badge tone={n.status === "Open" ? "warn" : "ok"}>{n.status}</Badge>}
    </li>
  );
}

function NoteDrawer({ note, fps, onClose }: { note: ReviewNote; fps: number; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [f, setF] = useState({
    tcIn: note.inFrame != null ? tc(note.inFrame, fps) : "",
    tcOut: note.outFrame != null ? tc(note.outFrame, fps) : "",
    category: note.category ?? "Picture",
    status: note.status,
    text: note.text,
  });
  const [err, setErr] = useState<string | null>(null);

  const save = async () => {
    setErr(null);
    const parsedIn = parseTcStrict(f.tcIn, fps);
    if (parsedIn.error) { setErr(parsedIn.error); return; }
    const parsedOut = parseTcStrict(f.tcOut, fps);
    if (parsedOut.error) { setErr(parsedOut.error); return; }
    if (parsedIn.frame != null && parsedOut.frame != null && parsedIn.frame > parsedOut.frame) {
      setErr("Out timecode must be at or after in timecode.");
      return;
    }
    const r = await act.run(
      () => client.updateReviewNote(pid, note.id, {
        inFrame: parsedIn.frame,
        outFrame: parsedOut.frame,
        category: f.category,
        status: f.status,
        text: f.text.trim(),
        expectedVersion: note.version,
      }),
      "Note updated",
    );
    if (r) onClose();
  };

  return (
    <Drawer title="Edit review note" onClose={onClose} footer={
      <>
        <Button onClick={onClose}>Cancel</Button>
        <Button variant="primary" disabled={act.busy || !f.text.trim()} onClick={save}>Save</Button>
      </>
    }>
      <ErrorBanner error={act.error ?? err} onDismiss={() => { act.clear(); setErr(null); }} />
      <div className="grid grid-cols-2 gap-3">
        <Field label="Timecode in" hint="HH:MM:SS:FF"><TextInput className="font-mono" value={f.tcIn} onChange={(e) => setF({ ...f, tcIn: e.target.value })} /></Field>
        <Field label="Timecode out" hint="HH:MM:SS:FF"><TextInput className="font-mono" value={f.tcOut} onChange={(e) => setF({ ...f, tcOut: e.target.value })} /></Field>
        <Field label="Category"><Select value={f.category} onChange={(e) => setF({ ...f, category: e.target.value })}>{CATEGORIES.map((c) => <option key={c}>{c}</option>)}</Select></Field>
        <Field label="Status"><Select value={f.status} onChange={(e) => setF({ ...f, status: e.target.value as ReviewNote["status"] })}>{["Open", "Addressed", "Closed"].map((s) => <option key={s}>{s}</option>)}</Select></Field>
      </div>
      <Field label="Note"><TextArea value={f.text} onChange={(e) => setF({ ...f, text: e.target.value })} /></Field>
    </Drawer>
  );
}
