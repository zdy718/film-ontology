import { useState } from "react";
import { client, type Shot, type StoryboardFrame } from "@filmos/ontology-sdk";
import { Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, Select, TextInput, useAction, useAsync, usePreference, useProduct } from "@filmos/design-system";
import { ASPECT_RATIOS, SceneRail, useCoverage } from "../scenes";

/** Interactive storyboard grid with configurable aspect ratio, broken-image fallback, inline editing, and print/PDF export. */
export function StoryboardView() {
  const { pid, revision, param, go, canEdit } = useProduct();
  const coverage = useCoverage();
  const sceneId = param ?? coverage.data?.find((c) => !c.retired && c.storyboardFrames > 0)?.sceneId ?? coverage.data?.[0]?.sceneId ?? null;
  const shots = useAsync(() => (sceneId ? client.shots(pid, sceneId) : Promise.resolve([])), [pid, sceneId, revision]);
  const [aspect, setAspect] = usePreference<string>("storyboard.aspect", "2.39");
  const [broken, setBroken] = useState<Record<string, boolean>>({});
  const [editing, setEditing] = useState<{ shot: Shot; index: number | "new" } | null>(null);
  const act = useAction();

  const c = coverage.data?.find((x) => x.sceneId === sceneId);
  const activeShots = (shots.data ?? []).filter((s) => s.status !== "Omitted");
  const frames = activeShots.flatMap((s) => s.frames.map((f, i) => ({ shot: s, frame: f, index: i })));
  const total = frames.reduce((a, f) => a + (f.frame.durationSeconds ?? 0), 0);
  const ratioCss = ASPECT_RATIOS.find((a) => a.id === aspect)?.css ?? "2.39 / 1";

  const reorderFrame = async (shot: Shot, index: number, dir: -1 | 1) => {
    const j = index + dir;
    if (j < 0 || j >= shot.frames.length) return;
    const next = [...shot.frames];
    [next[index], next[j]] = [next[j]!, next[index]!];
    await act.run(() => client.updateShot(pid, shot.id, { frames: next, expectedVersion: shot.version }), "Frame reordered");
  };

  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title="Storyboards"
        description={c ? `${c.heading ?? c.title} · ${frames.length} frames · ${total}s boarded` : undefined}
        actions={
          <div className="no-print flex flex-wrap items-center gap-2">
            <Select aria-label="Aspect ratio" className="w-40" value={aspect} onChange={(e) => setAspect(e.target.value)}>
              {ASPECT_RATIOS.map((r) => <option key={r.id} value={r.id}>{r.label}</option>)}
            </Select>
            {frames.length > 0 && <Button size="sm" onClick={() => window.print()}>Print / Save PDF</Button>}
            {canEdit && activeShots.length > 0 && (
              <Button size="sm" variant="primary" onClick={() => setEditing({ shot: activeShots[0]!, index: "new" })}>Add frame</Button>
            )}
          </div>
        }
      />
      <div className="flex min-h-0 flex-1">
        {coverage.data && <SceneRail coverage={coverage.data} selected={sceneId} onSelect={(id) => go("boards", id)} />}
        <div className="min-w-0 flex-1 overflow-y-auto p-6">
          <ErrorBanner error={shots.error ?? act.error} onDismiss={act.clear} />
          {frames.length === 0 ? (
            <EmptyState title="No storyboard frames">
              {activeShots.length === 0 ? "Plan a shot in the Shot list first, then add storyboard frames." : "Add frames here or inside each shot."}
            </EmptyState>
          ) : (
            <ol className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4 print:grid-cols-2">
              {frames.map(({ shot, frame, index }) => {
                const showImg = !!frame.imageUrl && !broken[frame.id];
                return (
                  <li key={frame.id} className="print-avoid-break border border-line">
                    <div className="relative overflow-hidden border-b border-line bg-sunken" style={{ aspectRatio: ratioCss }}>
                      {showImg ? (
                        <img
                          src={frame.imageUrl!}
                          alt={frame.caption}
                          className="h-full w-full object-cover"
                          loading="lazy"
                          referrerPolicy="no-referrer"
                          onError={() => setBroken((b) => ({ ...b, [frame.id]: true }))}
                        />
                      ) : (
                        <div className="absolute inset-0 grid place-items-center text-center">
                          <div>
                            <p className="text-[28px] tracking-[-0.03em] text-ink-faint">{shot.size ?? "—"}</p>
                            <p className="text-[11px] uppercase tracking-[0.08em] text-ink-faint">{[shot.angle, shot.movement].filter(Boolean).join(" · ")}</p>
                            {broken[frame.id] && <p className="mt-1 text-[10px] text-warn">image failed to load</p>}
                          </div>
                          <div aria-hidden className="pointer-events-none absolute inset-[12%] border border-dashed border-line" />
                        </div>
                      )}
                      <span className="absolute left-2 top-2 bg-canvas/80 px-1.5 text-[11px] tabular-nums">{shot.number}.{index + 1}</span>
                      {frame.durationSeconds != null && <span className="absolute right-2 top-2 bg-canvas/80 px-1.5 text-[11px] tabular-nums">{frame.durationSeconds}s</span>}
                    </div>
                    <div className="flex items-start justify-between gap-2 px-3 py-2 text-[12px]">
                      <div className="min-w-0 flex-1">
                        <p>{frame.caption}</p>
                        <p className="text-[11px] text-ink-faint">{shot.lens ?? ""}{shot.lens && shot.purpose ? " · " : ""}{shot.purpose ?? ""}</p>
                      </div>
                      {canEdit && (
                        <div className="no-print flex shrink-0 items-center gap-1 text-[11px] text-ink-muted">
                          {shot.frames.length > 1 && (
                            <>
                              <button type="button" aria-label="Move frame earlier" disabled={index === 0 || act.busy} onClick={() => reorderFrame(shot, index, -1)} className="px-0.5 hover:text-ink disabled:opacity-30">←</button>
                              <button type="button" aria-label="Move frame later" disabled={index === shot.frames.length - 1 || act.busy} onClick={() => reorderFrame(shot, index, 1)} className="px-0.5 hover:text-ink disabled:opacity-30">→</button>
                            </>
                          )}
                          <button type="button" onClick={() => setEditing({ shot, index })} className="underline underline-offset-4 hover:text-ink">edit</button>
                        </div>
                      )}
                    </div>
                  </li>
                );
              })}
            </ol>
          )}
        </div>
      </div>
      {editing && (
        <FrameEditorDrawer
          shots={activeShots}
          initialShot={editing.shot}
          index={editing.index}
          onClose={() => setEditing(null)}
        />
      )}
    </div>
  );
}

function FrameEditorDrawer({ shots, initialShot, index, onClose }: { shots: Shot[]; initialShot: Shot; index: number | "new"; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [shotId, setShotId] = useState(initialShot.id);
  const shot = shots.find((s) => s.id === shotId) ?? initialShot;
  const existing = index === "new" ? null : shot.frames[index] ?? null;
  const [caption, setCaption] = useState(existing?.caption ?? "");
  const [duration, setDuration] = useState(existing?.durationSeconds != null ? String(existing.durationSeconds) : "");
  const [imageUrl, setImageUrl] = useState(existing?.imageUrl ?? "");

  const save = async () => {
    const nextFrame: StoryboardFrame = {
      id: existing?.id ?? crypto.randomUUID(),
      caption: caption.trim(),
      durationSeconds: duration === "" ? null : Number(duration),
      imageUrl: imageUrl.trim() || null,
    };
    const nextFrames = index === "new"
      ? [...shot.frames, nextFrame]
      : shot.frames.map((fr, i) => (i === index ? nextFrame : fr));
    const r = await act.run(() => client.updateShot(pid, shot.id, { frames: nextFrames, expectedVersion: shot.version }), "Frame saved");
    if (r) onClose();
  };

  const remove = async () => {
    if (index === "new") return;
    const nextFrames = shot.frames.filter((_, i) => i !== index);
    const r = await act.run(() => client.updateShot(pid, shot.id, { frames: nextFrames, expectedVersion: shot.version }), "Frame removed");
    if (r) onClose();
  };

  return (
    <Drawer title={index === "new" ? "Add storyboard frame" : `Edit frame ${shot.number}.${index + 1}`} onClose={onClose} footer={
      <>
        {index !== "new" && <Button variant="danger" disabled={act.busy} onClick={remove}>Delete</Button>}
        <Button onClick={onClose}>Cancel</Button>
        <Button variant="primary" disabled={act.busy || !caption.trim()} onClick={save}>Save</Button>
      </>
    }>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      {index === "new" && (
        <Field label="Shot">
          <Select value={shotId} onChange={(e) => setShotId(e.target.value)}>
            {shots.map((s) => <option key={s.id} value={s.id}>Shot {s.number} — {s.description}</option>)}
          </Select>
        </Field>
      )}
      <Field label="Caption"><TextInput value={caption} placeholder="Elias enters through the rain" onChange={(e) => setCaption(e.target.value)} /></Field>
      <Field label="Duration (seconds)"><TextInput type="number" min={0} value={duration} onChange={(e) => setDuration(e.target.value)} /></Field>
      <Field label="Image URL (https, optional)"><TextInput value={imageUrl} placeholder="https://…" onChange={(e) => setImageUrl(e.target.value)} /></Field>
    </Drawer>
  );
}
