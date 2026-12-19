import { useState } from "react";
import { client, type ContinuityCategory } from "@filmos/ontology-sdk";
import { Button, ErrorBanner, PageHeader, SceneNo, Select, TextInput, formatTime, useAction, useAsync, useProduct } from "@filmos/design-system";

const CATS: ContinuityCategory[] = ["Wardrobe", "Props", "HairMakeup", "Blocking", "Dialogue", "Set", "Lighting", "Other"];
const label = (c: string) => (c === "HairMakeup" ? "hair & makeup" : c.toLowerCase());

export function ContinuityView() {
  const { pid, revision, canEdit } = useProduct();
  const scenes = useAsync(() => client.scenes(pid), [pid]);
  const [scene, setScene] = useState<string>("");
  const notes = useAsync(() => client.continuity(pid, scene || undefined), [pid, scene, revision]);
  const act = useAction();
  const [cat, setCat] = useState<ContinuityCategory>("Wardrobe");
  const [text, setText] = useState("");
  const [target, setTarget] = useState("");
  const active = (scenes.data ?? []).filter((s) => s.status !== "Retired" && s.status !== "Provisional");
  return (
    <div>
      <PageHeader title="Continuity" description="What must match between takes and across scenes shot out of order."
        actions={<Select aria-label="Scene filter" className="w-64" value={scene} onChange={(e) => setScene(e.target.value)}><option value="">all scenes</option>{active.map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}</Select>} />
      <div className="space-y-4 p-6">
        <ErrorBanner error={notes.error ?? act.error} onDismiss={act.clear} />
        {canEdit && (
          <form className="flex flex-wrap gap-2 border border-line p-3" onSubmit={async (e) => {
            e.preventDefault();
            const sid = scene || target;
            if (!sid || !text.trim()) return;
            const r = await act.run(() => client.addContinuity(pid, { sceneId: sid, category: cat, text }), "Note added");
            if (r) setText("");
          }}>
            {!scene && <Select aria-label="Scene" className="w-56" value={target} onChange={(e) => setTarget(e.target.value)}><option value="">scene…</option>{active.map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.heading ?? s.title}</option>)}</Select>}
            <Select aria-label="Category" className="w-40" value={cat} onChange={(e) => setCat(e.target.value as ContinuityCategory)}>{CATS.map((c) => <option key={c} value={c}>{label(c)}</option>)}</Select>
            <TextInput aria-label="Note" className="min-w-64 flex-1" placeholder="e.g. Marta's scarf tied left, coffee cup half full" value={text} onChange={(e) => setText(e.target.value)} />
            <Button type="submit" variant="primary" disabled={act.busy}>Add</Button>
          </form>
        )}
        <ul className="divide-y divide-line border border-line">
          {notes.data?.map((n) => (
            <li key={n.id} className="flex gap-3 px-4 py-2.5 text-[13px]">
              <SceneNo n={n.sceneNumber} />
              <span className="w-28 shrink-0 text-[11px] uppercase tracking-[0.06em] text-ink-faint">{label(n.category)}</span>
              <span className="flex-1">{n.text}</span>
              <span className="shrink-0 text-[11px] text-ink-faint">{n.author} · {formatTime(n.createdAt)}</span>
            </li>
          ))}
          {notes.data?.length === 0 && <li className="px-4 py-6 text-center text-[12px] text-ink-faint">No continuity notes.</li>}
        </ul>
      </div>
    </div>
  );
}
