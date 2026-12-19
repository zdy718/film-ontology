import { useState } from "react";
import { client, downloadCsv, type ContinuityCategory, type ContinuityNote } from "@filmos/ontology-sdk";
import { Button, Drawer, ErrorBanner, Field, PageHeader, SceneNo, Select, TextArea, TextInput, formatTime, useAction, useAsync, useProduct } from "@filmos/design-system";

const CATS: ContinuityCategory[] = ["Wardrobe", "Props", "HairMakeup", "Blocking", "Dialogue", "Set", "Lighting", "Other"];
const label = (c: string) => (c === "HairMakeup" ? "hair & makeup" : c.toLowerCase());

export function ContinuityView() {
  const { pid, revision, canEdit } = useProduct();
  const scenes = useAsync(() => client.scenes(pid), [pid]);
  const [scene, setScene] = useState<string>("");
  const notes = useAsync(() => client.continuity(pid, scene || undefined), [pid, scene, revision]);
  const shots = useAsync(() => client.shots(pid), [pid, revision]);
  const takes = useAsync(() => client.takes(pid), [pid, revision]);
  const act = useAction();

  const [cat, setCat] = useState<ContinuityCategory>("Wardrobe");
  const [text, setText] = useState("");
  const [target, setTarget] = useState("");
  const [shotId, setShotId] = useState("");
  const [takeId, setTakeId] = useState("");
  const [imageUrl, setImageUrl] = useState("");
  const [editing, setEditing] = useState<ContinuityNote | null>(null);
  const [broken, setBroken] = useState<Record<string, boolean>>({});

  const active = (scenes.data ?? []).filter((s) => s.status !== "Retired" && s.status !== "Provisional");
  const selectedSceneId = scene || target;
  const sceneShots = (shots.data ?? []).filter((s) => !selectedSceneId || s.sceneId === selectedSceneId);
  const sceneTakes = (takes.data ?? []).filter((t) => (!selectedSceneId || t.sceneId === selectedSceneId) && (!shotId || t.shotId === shotId));
  const shotMap = new Map((shots.data ?? []).map((s) => [s.id, s]));
  const takeMap = new Map((takes.data ?? []).map((t) => [t.id, t]));

  return (
    <div>
      <PageHeader title="Continuity" description="What must match between takes and across scenes shot out of order."
        actions={
          <>
            <Select aria-label="Scene filter" className="w-64" value={scene} onChange={(e) => setScene(e.target.value)}>
              <option value="">all scenes</option>
              {active.map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}
            </Select>
            {(notes.data?.length ?? 0) > 0 && (
              <Button size="sm" onClick={() => downloadCsv("continuity.csv", [
                ["Scene", "Category", "Note", "Shot", "Take", "Image URL", "Author", "Created"],
                ...(notes.data ?? []).map((n) => [
                  n.sceneNumber, n.category, n.text,
                  n.shotId ? shotMap.get(n.shotId)?.number : "",
                  n.takeId ? `${takeMap.get(n.takeId)?.slate}-${takeMap.get(n.takeId)?.takeNumber}` : "",
                  n.imageUrl, n.author, n.createdAt,
                ]),
              ])}>Export CSV</Button>
            )}
          </>
        } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={notes.error ?? act.error} onDismiss={act.clear} />
        {canEdit && (
          <form className="space-y-2 border border-line p-3" onSubmit={async (e) => {
            e.preventDefault();
            const sid = scene || target;
            if (!sid || !text.trim()) return;
            const r = await act.run(() => client.addContinuity(pid, {
              sceneId: sid,
              shotId: shotId || undefined,
              takeId: takeId || undefined,
              category: cat,
              text: text.trim(),
              imageUrl: imageUrl.trim() || undefined,
            }), "Note added");
            if (r) { setText(""); setImageUrl(""); setShotId(""); setTakeId(""); }
          }}>
            <div className="flex flex-wrap gap-2">
              {!scene && <Select aria-label="Scene" className="w-52" value={target} onChange={(e) => { setTarget(e.target.value); setShotId(""); setTakeId(""); }}><option value="">scene…</option>{active.map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}</Select>}
              <Select aria-label="Category" className="w-40" value={cat} onChange={(e) => setCat(e.target.value as ContinuityCategory)}>{CATS.map((c) => <option key={c} value={c}>{label(c)}</option>)}</Select>
              <TextInput aria-label="Note" className="min-w-64 flex-1" placeholder="e.g. Marta's scarf tied left, coffee cup half full" value={text} onChange={(e) => setText(e.target.value)} />
              <Button type="submit" variant="primary" disabled={act.busy || !selectedSceneId || !text.trim()}>Add</Button>
            </div>
            <div className="grid gap-2 sm:grid-cols-3">
              <Select aria-label="Shot (optional)" className="h-8 text-xs" value={shotId} onChange={(e) => { setShotId(e.target.value); setTakeId(""); }}>
                <option value="">Shot (optional)</option>
                {sceneShots.map((s) => <option key={s.id} value={s.id}>Shot {s.number} · {s.size ?? ""}</option>)}
              </Select>
              <Select aria-label="Take (optional)" className="h-8 text-xs" value={takeId} onChange={(e) => setTakeId(e.target.value)}>
                <option value="">Take (optional)</option>
                {sceneTakes.map((t) => <option key={t.id} value={t.id}>{t.slate}-{t.takeNumber}{t.camera}</option>)}
              </Select>
              <TextInput aria-label="Photo URL (optional)" className="h-8 text-xs" placeholder="Reference photo URL (https://…)" value={imageUrl} onChange={(e) => setImageUrl(e.target.value)} />
            </div>
          </form>
        )}
        <ul className="divide-y divide-line border border-line">
          {notes.data?.map((n) => {
            const sh = n.shotId ? shotMap.get(n.shotId) : null;
            const tk = n.takeId ? takeMap.get(n.takeId) : null;
            return (
              <li key={n.id} className="flex flex-wrap items-start gap-3 px-4 py-3 text-[13px]">
                <SceneNo n={n.sceneNumber} />
                <span className="w-28 shrink-0 text-[11px] uppercase tracking-[0.06em] text-ink-faint">{label(n.category)}</span>
                <div className="min-w-0 flex-1 space-y-1">
                  <p>{n.text}</p>
                  {(sh || tk) && (
                    <p className="text-[11px] text-ink-faint">
                      {sh && <>Shot {sh.number}</>}{sh && tk ? " · " : ""}{tk && <>Take {tk.slate}-{tk.takeNumber}{tk.camera}</>}
                    </p>
                  )}
                  {n.imageUrl && !broken[n.id] && (
                    <a href={n.imageUrl} target="_blank" rel="noreferrer" className="mt-1 inline-block border border-line">
                      <img src={n.imageUrl} alt="Continuity reference" className="h-20 w-32 object-cover" loading="lazy" referrerPolicy="no-referrer"
                        onError={() => setBroken((b) => ({ ...b, [n.id]: true }))} />
                    </a>
                  )}
                  {n.imageUrl && broken[n.id] && <p className="text-[11px] text-warn">Photo failed to load: {n.imageUrl}</p>}
                </div>
                <div className="flex shrink-0 items-center gap-3 text-[11px] text-ink-faint">
                  <span>{n.author} · {formatTime(n.createdAt)}</span>
                  {canEdit && <button type="button" className="text-ink-muted underline underline-offset-4 hover:text-ink" onClick={() => setEditing(n)}>edit</button>}
                </div>
              </li>
            );
          })}
          {notes.data?.length === 0 && <li className="px-4 py-6 text-center text-[12px] text-ink-faint">No continuity notes.</li>}
        </ul>
      </div>
      {editing && <ContinuityDrawer note={editing} onClose={() => setEditing(null)} />}
    </div>
  );
}

function ContinuityDrawer({ note, onClose }: { note: ContinuityNote; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [category, setCategory] = useState<ContinuityCategory>(note.category);
  const [text, setText] = useState(note.text);
  const [imageUrl, setImageUrl] = useState(note.imageUrl ?? "");

  const save = async () => {
    const r = await act.run(() => client.updateContinuity(pid, note.id, {
      category, text: text.trim(), imageUrl: imageUrl.trim(), expectedVersion: note.version,
    }), "Continuity note updated");
    if (r) onClose();
  };

  return (
    <Drawer title="Edit continuity note" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy || !text.trim()} onClick={save}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Category"><Select value={category} onChange={(e) => setCategory(e.target.value as ContinuityCategory)}>{CATS.map((c) => <option key={c} value={c}>{label(c)}</option>)}</Select></Field>
      <Field label="Note"><TextArea value={text} onChange={(e) => setText(e.target.value)} /></Field>
      <Field label="Reference photo URL (https, optional)"><TextInput value={imageUrl} placeholder="https://…" onChange={(e) => setImageUrl(e.target.value)} /></Field>
    </Drawer>
  );
}
