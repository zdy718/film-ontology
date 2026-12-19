import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent as RPointerEvent } from "react";
import { client, type Clip, type SequenceDetail } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, Select, TextArea, TextInput, cx, useAction, useAsync, useProduct } from "@filmos/design-system";

const TRACK_H = 44;
const HEAD_W = 120;
const trackColor: Record<string, string> = {
  Picture: "var(--color-kind-scene, #d9d9d9)", Insert: "#8a8a8a", Dialogue: "#6aa5d8", Music: "#b48ad8", Effects: "#d89a6a",
  Atmosphere: "#6ad8b4", Markers: "#d8d06a", Emotion: "#d86a8a",
};

export const timecode = (frames: number, fps: number) => {
  const f = Math.round(fps);
  const s = Math.floor(frames / f);
  const p = (n: number) => String(n).padStart(2, "0");
  return `${p(Math.floor(s / 3600))}:${p(Math.floor(s / 60) % 60)}:${p(s % 60)}:${p(Math.floor(frames % f))}`;
};

export function TimelineView() {
  const { pid, revision, param, go, canEdit } = useProduct();
  const list = useAsync(() => client.editorialSequences(pid), [pid, revision]);
  const sid = param ?? list.data?.[0]?.id ?? null;
  const seq = useAsync(() => (sid ? client.editorialSequence(pid, sid) : Promise.resolve(null)), [pid, sid, revision]);
  const [creating, setCreating] = useState(false);
  const act = useAction();
  const d = seq.data;
  const exportOtio = async () => {
    if (!d) return;
    const r = await act.run(() => client.exportOtio(pid, d.sequence.id));
    if (!r) return;
    const url = URL.createObjectURL(new Blob([r.otio], { type: "application/json" }));
    const a = document.createElement("a");
    a.href = url; a.download = r.fileName; a.click();
    URL.revokeObjectURL(url);
  };
  if (list.data?.length === 0 && !creating)
    return <div><PageHeader title="PreCut" /><div className="p-6"><EmptyState title="No cuts yet">{canEdit && <Button variant="primary" className="mt-3" onClick={() => setCreating(true)}>Create a cut</Button>}</EmptyState></div>{creating && <CreateCut onClose={() => setCreating(false)} onCreated={(id) => go("timeline", id)} />}</div>;
  return (
    <div className="flex h-full flex-col">
      <PageHeader title={d?.sequence.name ?? "PreCut"}
        description={d ? <>{timecode(d.sequence.pictureFrames, d.sequence.frameRate.fps)} · {d.sequence.clipCount} clips · {d.sequence.frameRate.fps.toFixed(3).replace(/\.?0+$/, "")} fps · {d.sequence.state.toLowerCase()}</> : undefined}
        actions={
          <>
            <Select aria-label="Cut" className="w-60" value={sid ?? ""} onChange={(e) => go("timeline", e.target.value)}>{list.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}</Select>
            {canEdit && d && <Button size="sm" onClick={async () => { const r = await act.run(() => client.duplicateEditorialSequence(pid, d.sequence.id, { name: `${d.sequence.name} (alt)` }), "Alternate cut created"); if (r) go("timeline", r.sequence.id); }}>Duplicate</Button>}
            {d && <Button size="sm" onClick={exportOtio}>Export OTIO</Button>}
            {canEdit && <Button size="sm" variant="primary" onClick={() => setCreating(true)}>New cut</Button>}
          </>
        } />
      <ErrorBanner error={act.error ?? seq.error} onDismiss={act.clear} />
      {d && <Editor key={d.sequence.id} detail={d} />}
      {creating && <CreateCut onClose={() => setCreating(false)} onCreated={(id) => { setCreating(false); go("timeline", id); }} />}
    </div>
  );
}

function Editor({ detail }: { detail: SequenceDetail }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  const fps = detail.sequence.frameRate.fps;
  const editable = canEdit && detail.sequence.state === "Draft";
  const [zoom, setZoom] = useState(6); // px per second
  const [playhead, setPlayhead] = useState(0);
  const [playing, setPlaying] = useState(false);
  const [selected, setSelected] = useState<string | null>(null);
  const [adding, setAdding] = useState<string | null>(null);
  const [drag, setDrag] = useState<{ id: string; mode: "move" | "trim"; x0: number; start: number; dur: number; dx: number } | null>(null);
  const tracks = detail.tracks.filter((t) => !t.hidden);
  const end = Math.max(detail.sequence.pictureFrames, ...detail.clips.map((c) => c.startFrame + c.durationFrames), fps * 60);
  const pxPerFrame = zoom / fps;
  const width = end * pxPerFrame + 200;
  const sel = detail.clips.find((c) => c.id === selected) ?? null;
  const sid = detail.sequence.id;

  // Playback: advance the playhead in real time; it is a preview, not media playback.
  const raf = useRef<number | undefined>(undefined);
  useEffect(() => {
    if (!playing) return;
    let last = performance.now();
    const tick = (now: number) => {
      setPlayhead((p) => { const n = p + ((now - last) / 1000) * fps; if (n >= end) { setPlaying(false); return end; } return n; });
      last = now;
      raf.current = requestAnimationFrame(tick);
    };
    raf.current = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf.current!);
  }, [playing, fps, end]);

  const update = useCallback((c: Clip, patch: { startFrame?: number; durationFrames?: number; ripple?: boolean }) =>
    act.run(() => client.updateClip(pid, sid, c.id, { ...patch, expectedVersion: c.version })), [act, pid, sid]);

  useEffect(() => {
    const h = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement).closest("input, textarea, select")) return;
      if (e.key === " ") { e.preventDefault(); setPlaying((p) => !p); return; }
      if (!sel || !editable) return;
      const step = Math.round(fps);
      if (e.key === "ArrowRight" || e.key === "ArrowLeft") {
        e.preventDefault();
        const dir = e.key === "ArrowRight" ? 1 : -1;
        if (e.shiftKey) update(sel, { durationFrames: Math.max(1, sel.durationFrames + dir * step) });
        else update(sel, { startFrame: Math.max(0, sel.startFrame + dir * step) });
      }
      if (e.key === "Delete" || e.key === "Backspace") { e.preventDefault(); act.run(() => client.deleteClip(pid, sid, sel.id, e.shiftKey), e.shiftKey ? "Clip removed, gap closed" : "Clip removed"); setSelected(null); }
      if (e.key.toLowerCase() === "s" && playhead > sel.startFrame && playhead < sel.startFrame + sel.durationFrames) act.run(() => client.splitClip(pid, sid, sel.id, Math.round(playhead)), "Clip split");
    };
    window.addEventListener("keydown", h);
    return () => window.removeEventListener("keydown", h);
  }, [sel, editable, fps, playhead, act, pid, sid, update]);

  const onPointerMove = (e: RPointerEvent) => drag && setDrag({ ...drag, dx: e.clientX - drag.x0 });
  const onPointerUp = () => {
    if (!drag) return;
    const c = detail.clips.find((x) => x.id === drag.id);
    const df = Math.round(drag.dx / pxPerFrame / (fps / 4)) * (fps / 4); // snap to quarter seconds
    setDrag(null);
    if (!c || Math.abs(df) < 1) return;
    if (drag.mode === "move") update(c, { startFrame: Math.max(0, Math.round(drag.start + df)) });
    else update(c, { durationFrames: Math.max(1, Math.round(drag.dur + df)) });
  };

  const current = useMemo(() => detail.clips.filter((c) => playhead >= c.startFrame && playhead < c.startFrame + c.durationFrames), [detail.clips, playhead]);
  const picture = current.find((c) => c.trackId === "V2") ?? current.find((c) => c.trackId === "V1");
  const frameIdx = picture && picture.frames.length ? Math.min(picture.frames.length - 1, Math.floor(((playhead - picture.startFrame) / picture.durationFrames) * picture.frames.length)) : -1;
  const ticks = Array.from({ length: Math.ceil(end / fps / 10) + 1 }, (_, i) => i * 10);

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <div className="grid min-h-0 flex-1 grid-cols-[1fr_20rem] border-b border-line">
        {/* Preview monitor */}
        <div className="flex min-h-0 flex-col items-center gap-3 overflow-hidden border-r border-line p-4">
          {/* Size container: the 2.39:1 frame fits whichever of width or height runs out first. */}
          <div className="grid min-h-0 w-full flex-1 place-items-center [container-type:size]">
          <div className="relative grid aspect-[2.39/1] w-[min(100cqw,calc(100cqh*2.39),48rem)] place-items-center overflow-hidden border border-line bg-black">
            {picture?.frames[frameIdx]?.imageUrl ? <img src={picture.frames[frameIdx]!.imageUrl!} alt="" className="h-full w-full object-cover" referrerPolicy="no-referrer" /> : (
              <div className="px-8 text-center">
                <p className="text-[18px] tracking-[-0.02em] text-ink">{picture ? picture.label : "—"}</p>
                {picture?.sourceSubtitle && <p className="mt-1 text-[12px] text-ink-muted">{picture.sourceSubtitle}</p>}
                {frameIdx >= 0 && <p className="mt-3 text-[13px] text-ink-muted">“{picture!.frames[frameIdx]!.caption}”</p>}
                {picture?.placeholder && <p className="mt-2 text-[11px] uppercase tracking-[0.1em] text-warn">placeholder</p>}
              </div>
            )}
            {current.filter((c) => c.trackId === "M1" || c.trackId === "A1").map((c) => (
              <p key={c.id} className="absolute bottom-3 left-1/2 max-w-[80%] -translate-x-1/2 bg-black/70 px-2 py-0.5 text-center text-[12px] text-ink">{c.text ?? c.label}</p>
            ))}
          </div>
          </div>
          <div className="flex shrink-0 items-center gap-3 font-mono text-[13px] tabular-nums">
            <Button size="sm" onClick={() => setPlayhead(0)} aria-label="Go to start">⏮</Button>
            <Button size="sm" onClick={() => setPlaying(!playing)} aria-label={playing ? "Pause" : "Play"}>{playing ? "❚❚" : "▶"}</Button>
            <span>{timecode(Math.round(playhead), fps)}</span>
            <span className="text-ink-faint">/ {timecode(detail.sequence.pictureFrames, fps)}</span>
          </div>
        </div>
        {/* Inspector */}
        <aside className="overflow-y-auto p-4">
          {sel ? <ClipInspector key={sel.id} clip={sel} detail={detail} editable={editable} onClose={() => setSelected(null)} /> : (
            <div className="space-y-4">
              <h2 className="section-label">Cut</h2>
              {detail.issues.length === 0 ? <p className="text-[12px] text-ok">✓ No overlaps or gaps in picture.</p> : (
                <ul className="space-y-1 text-[12px]">{detail.issues.map((i, n) => <li key={n} className={i.severity === "error" ? "text-danger" : i.severity === "warning" ? "text-warn" : "text-ink-muted"}>{i.message}</li>)}</ul>
              )}
              {editable && (
                <div className="space-y-2">
                  <h3 className="section-label">Add at playhead</h3>
                  <div className="flex flex-wrap gap-2">{tracks.map((t) => <Button key={t.id} size="sm" onClick={() => setAdding(t.id)}>{t.id}</Button>)}</div>
                </div>
              )}
              {canEdit && (
                <Button size="sm" onClick={() => act.run(() => client.updateEditorialSequence(pid, sid, { state: detail.sequence.state === "Draft" ? "Locked" : "Draft", expectedVersion: detail.sequence.version }), detail.sequence.state === "Draft" ? "Cut locked" : "Cut unlocked")}>
                  {detail.sequence.state === "Draft" ? "Lock cut" : "Unlock cut"}
                </Button>
              )}
              <ErrorBanner error={act.error} onDismiss={act.clear} />
            </div>
          )}
        </aside>
      </div>
      {/* Timeline */}
      <div className="flex items-center gap-3 border-b border-line px-4 py-1.5 text-[11px] text-ink-muted">
        <label className="flex items-center gap-2">zoom <input type="range" min={1} max={40} value={zoom} onChange={(e) => setZoom(Number(e.target.value))} aria-label="Timeline zoom" /></label>
        {drag && <span className="text-ink">{drag.mode === "move" ? "moving" : "trimming"} {(drag.dx / zoom).toFixed(2)}s</span>}
      </div>
      <div className="relative h-[calc(8*44px+28px)] shrink-0 overflow-auto" onPointerMove={onPointerMove} onPointerUp={onPointerUp} onPointerLeave={onPointerUp}>
        <div className="relative" style={{ width: width + HEAD_W }}>
          <div className="sticky top-0 z-20 flex h-7 border-b border-line bg-canvas" onClick={(e) => { const r = (e.currentTarget as HTMLElement).getBoundingClientRect(); setPlayhead(Math.max(0, (e.clientX - r.left - HEAD_W) / pxPerFrame)); }}>
            <div className="sticky left-0 z-10 w-[120px] shrink-0 border-r border-line bg-canvas" />
            <div className="relative flex-1">
              {ticks.map((s) => <span key={s} className="absolute top-1 border-l border-line pl-1 text-[10px] tabular-nums text-ink-faint" style={{ left: s * zoom }}>{Math.floor(s / 60)}:{String(s % 60).padStart(2, "0")}</span>)}
            </div>
          </div>
          {tracks.map((t) => (
            <div key={t.id} className="flex border-b border-line" style={{ height: TRACK_H }}>
              <div className="sticky left-0 z-10 flex w-[120px] shrink-0 flex-col justify-center border-r border-line bg-canvas px-2">
                <span className="text-[11px] text-ink">{t.id}</span><span className="truncate text-[10px] text-ink-faint">{t.name}</span>
              </div>
              <div className="relative flex-1">
                {detail.clips.filter((c) => c.trackId === t.id).map((c) => {
                  const dragging = drag?.id === c.id;
                  const left = (c.startFrame + (dragging && drag.mode === "move" ? drag.dx / pxPerFrame : 0)) * pxPerFrame;
                  const w = Math.max(3, (c.durationFrames + (dragging && drag.mode === "trim" ? drag.dx / pxPerFrame : 0)) * pxPerFrame);
                  return (
                    <div key={c.id} role="button" tabIndex={0} aria-label={`${c.label}, ${timecode(c.startFrame, fps)}`} aria-pressed={selected === c.id}
                      onClick={() => setSelected(c.id)} onKeyDown={(e) => e.key === "Enter" && setSelected(c.id)}
                      onPointerDown={(e) => { if (!editable) return; setSelected(c.id); (e.target as HTMLElement).setPointerCapture?.(e.pointerId); setDrag({ id: c.id, mode: "move", x0: e.clientX, start: c.startFrame, dur: c.durationFrames, dx: 0 }); }}
                      className={cx("absolute top-1 bottom-1 overflow-hidden border px-1.5 text-[11px] leading-tight", selected === c.id ? "border-ink" : "border-line-strong", c.placeholder && "border-dashed", editable && "cursor-grab", c.muted && "opacity-40")}
                      style={{ left, width: w, background: `color-mix(in srgb, ${trackColor[t.kind] ?? "#888"} ${t.kind === "Emotion" ? (c.intensity ?? 3) * 8 : 18}%, #0a0a0a)` }}>
                      <span className="block truncate text-ink">{c.label}</span>
                      {w > 60 && <span className="block truncate text-ink-faint">{c.text ?? c.sourceSubtitle ?? ""}</span>}
                      {editable && <span className="absolute inset-y-0 right-0 w-1.5 cursor-ew-resize hover:bg-ink/40"
                        onPointerDown={(e) => { e.stopPropagation(); setSelected(c.id); (e.target as HTMLElement).setPointerCapture?.(e.pointerId); setDrag({ id: c.id, mode: "trim", x0: e.clientX, start: c.startFrame, dur: c.durationFrames, dx: 0 }); }} />}
                    </div>
                  );
                })}
              </div>
            </div>
          ))}
          <div aria-hidden className="pointer-events-none absolute top-0 bottom-0 z-30 w-px bg-danger" style={{ left: HEAD_W + playhead * pxPerFrame }} />
        </div>
      </div>
      {adding && <AddClip trackId={adding} detail={detail} at={Math.round(playhead)} onClose={() => setAdding(null)} />}
    </div>
  );
}

function ClipInspector({ clip, detail, editable, onClose }: { clip: Clip; detail: SequenceDetail; editable: boolean; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const fps = detail.sequence.frameRate.fps;
  const [f, setF] = useState({ label: clip.label, text: clip.text ?? "", seconds: (clip.durationFrames / fps).toFixed(2), intensity: clip.intensity ?? 3, placeholder: clip.placeholder, muted: clip.muted, transitionIn: clip.transitionIn ?? "" });
  const kind = detail.tracks.find((t) => t.id === clip.trackId)?.kind;
  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between"><h2 className="section-label">{clip.trackId} clip</h2><button className="text-[11px] underline underline-offset-4" onClick={onClose}>deselect</button></div>
      <p className="font-mono text-[12px] tabular-nums text-ink-muted">{timecode(clip.startFrame, fps)} → {timecode(clip.startFrame + clip.durationFrames, fps)}</p>
      {clip.sourceTitle && <p className="text-[12px]">Source: <span className="text-ink">{clip.sourceTitle}</span> <span className="text-ink-faint">({clip.sourceType})</span></p>}
      {clip.frames.length > 0 && <p className="text-[12px] text-ink-muted">{clip.frames.length} storyboard frame{clip.frames.length > 1 ? "s" : ""}</p>}
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Label"><TextInput disabled={!editable} value={f.label} onChange={(e) => setF({ ...f, label: e.target.value })} /></Field>
      <Field label="Duration (s)"><TextInput disabled={!editable} type="number" step="0.25" value={f.seconds} onChange={(e) => setF({ ...f, seconds: e.target.value })} /></Field>
      {kind !== "Picture" && <Field label="Text"><TextArea disabled={!editable} value={f.text} onChange={(e) => setF({ ...f, text: e.target.value })} /></Field>}
      {kind === "Emotion" && <Field label={`Intensity ${f.intensity}`}><input type="range" min={1} max={10} disabled={!editable} value={f.intensity} onChange={(e) => setF({ ...f, intensity: Number(e.target.value) })} className="w-full" /></Field>}
      {kind === "Picture" && <Field label="Transition in"><Select disabled={!editable} value={f.transitionIn} onChange={(e) => setF({ ...f, transitionIn: e.target.value })}><option value="">cut</option><option value="dissolve">dissolve</option><option value="fade">fade from black</option></Select></Field>}
      <label className="flex items-center gap-2 text-[12px]"><input type="checkbox" disabled={!editable} checked={f.placeholder} onChange={(e) => setF({ ...f, placeholder: e.target.checked })} /> Placeholder</label>
      <label className="flex items-center gap-2 text-[12px]"><input type="checkbox" disabled={!editable} checked={f.muted} onChange={(e) => setF({ ...f, muted: e.target.checked })} /> Muted</label>
      {editable && (
        <div className="flex flex-wrap gap-2">
          <Button variant="primary" size="sm" disabled={act.busy} onClick={() => act.run(() => client.updateClip(pid, detail.sequence.id, clip.id, {
            label: f.label, text: f.text || undefined, durationFrames: Math.max(1, Math.round(Number(f.seconds) * fps)), intensity: kind === "Emotion" ? f.intensity : undefined,
            placeholder: f.placeholder, muted: f.muted, transitionIn: f.transitionIn || undefined, ripple: kind === "Picture", expectedVersion: clip.version }), "Clip updated")}>Save</Button>
          <Button size="sm" onClick={() => act.run(() => client.deleteClip(pid, detail.sequence.id, clip.id, true), "Clip removed, gap closed")}>Ripple delete</Button>
        </div>
      )}
      {detail.issues.filter((i) => i.clipId === clip.id).map((i, n) => <p key={n} className="text-[12px] text-warn">{i.message}</p>)}
    </div>
  );
}

function AddClip({ trackId, detail, at, onClose }: { trackId: string; detail: SequenceDetail; at: number; onClose: () => void }) {
  const { pid } = useProduct();
  const scenes = useAsync(() => client.scenes(pid), [pid]);
  const act = useAction();
  const kind = detail.tracks.find((t) => t.id === trackId)?.kind;
  const fps = detail.sequence.frameRate.fps;
  const [f, setF] = useState({ label: "", text: "", seconds: "5", sourceObjectId: "", intensity: 5 });
  return (
    <Drawer title={`Add to ${trackId}`} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy || (!f.label && !f.sourceObjectId)} onClick={async () => {
      const scene = scenes.data?.find((s) => s.id === f.sourceObjectId);
      const r = await act.run(() => client.addClip(pid, detail.sequence.id, { trackId, startFrame: at, durationFrames: Math.max(1, Math.round(Number(f.seconds) * fps)), label: f.label || scene?.title || "Clip", text: f.text || undefined, sourceObjectId: f.sourceObjectId || undefined, intensity: kind === "Emotion" ? f.intensity : undefined, placeholder: !f.sourceObjectId && kind !== "Markers" && kind !== "Emotion" }), "Clip added");
      if (r) onClose();
    }}>Add</Button></>}>
      <p className="font-mono text-[12px] text-ink-muted">at {timecode(at, fps)}</p>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      {(kind === "Picture" || kind === "Insert") && (
        <Field label="Scene"><Select value={f.sourceObjectId} onChange={(e) => setF({ ...f, sourceObjectId: e.target.value })}><option value="">— placeholder —</option>{scenes.data?.filter((s) => s.status !== "Retired").map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.title}</option>)}</Select></Field>
      )}
      <Field label="Label"><TextInput value={f.label} placeholder={kind === "Music" ? "temp: piano cue" : kind === "Markers" ? "act break" : ""} onChange={(e) => setF({ ...f, label: e.target.value })} /></Field>
      {kind !== "Picture" && <Field label="Text"><TextArea value={f.text} onChange={(e) => setF({ ...f, text: e.target.value })} /></Field>}
      <Field label="Duration (s)"><TextInput type="number" step="0.25" value={f.seconds} onChange={(e) => setF({ ...f, seconds: e.target.value })} /></Field>
      {kind === "Emotion" && <Field label={`Intensity ${f.intensity}`}><input type="range" min={1} max={10} value={f.intensity} onChange={(e) => setF({ ...f, intensity: Number(e.target.value) })} className="w-full" /></Field>}
      <Badge>{kind}</Badge>
    </Drawer>
  );
}

function CreateCut({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const { pid } = useProduct();
  const versions = useAsync(() => client.versions(pid), [pid]);
  const act = useAction();
  const [name, setName] = useState("Assembly");
  const [nv, setNv] = useState("");
  const [secs, setSecs] = useState(60);
  return (
    <Drawer title="New cut" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy} onClick={async () => {
      const r = await act.run(() => client.createEditorialSequence(pid, { name, narrativeVersionId: nv || undefined, defaultSceneSeconds: secs }), "Cut created");
      if (r) onCreated(r.sequence.id);
    }}>Create</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Name"><TextInput value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <Field label="Lay out from narrative version" hint="Each scene becomes a picture clip in that version's order."><Select value={nv} onChange={(e) => setNv(e.target.value)}><option value="">empty timeline</option>{versions.data?.map((v) => <option key={v.id} value={v.id}>{v.label}</option>)}</Select></Field>
      <Field label="Default scene length (s)" hint="Used when a scene has no duration estimate."><TextInput type="number" value={secs} onChange={(e) => setSecs(Number(e.target.value))} /></Field>
    </Drawer>
  );
}
