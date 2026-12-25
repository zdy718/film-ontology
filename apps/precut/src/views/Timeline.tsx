import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent as RPointerEvent } from "react";
import { client, downloadText, type Clip, type OtioExport, type SequenceDetail, type TrackDef, type TrackKind } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, Select, Tabs, TextArea, TextInput, cx, table, useAction, useAsync, useProduct } from "@filmos/design-system";

const TRACK_H = 44;
const HEAD_W = 168;
const TRACK_KINDS: TrackKind[] = ["Picture", "Insert", "Dialogue", "Music", "Effects", "Atmosphere", "Markers", "Emotion"];
const trackColor: Record<string, string> = {
  Picture: "var(--color-kind-scene, #d9d9d9)", Insert: "#8a8a8a", Dialogue: "#6aa5d8", Music: "#b48ad8", Effects: "#d89a6a",
  Atmosphere: "#6ad8b4", Markers: "#d8d06a", Emotion: "#d86a8a",
};

export const timecode = (frames: number, fps: number) => {
  const f = Math.max(1, Math.round(fps));
  const total = Math.max(0, Math.floor(frames));
  const s = Math.floor(total / f);
  const p = (n: number) => String(n).padStart(2, "0");
  return `${p(Math.floor(s / 3600))}:${p(Math.floor(s / 60) % 60)}:${p(s % 60)}:${p(total % f)}`;
};

export function TimelineView() {
  const { pid, revision, param, go, canEdit } = useProduct();
  const list = useAsync(() => client.editorialSequences(pid), [pid, revision]);
  const sid = param ?? list.data?.[0]?.id ?? null;
  const seq = useAsync(() => (sid ? client.editorialSequence(pid, sid) : Promise.resolve(null)), [pid, sid, revision]);
  const [creating, setCreating] = useState(false);
  const [otioPreview, setOtioPreview] = useState<OtioExport | null>(null);
  const act = useAction();
  const d = seq.data;

  const previewOtio = async () => {
    if (!d) return;
    const r = await act.run(() => client.exportOtio(pid, d.sequence.id), undefined, { skipRefresh: true });
    if (r) setOtioPreview(r);
  };

  if (list.data?.length === 0 && !creating) {
    return (
      <div>
        <PageHeader title="PreCut" />
        <div className="p-6"><EmptyState title="No cuts yet">{canEdit && <Button variant="primary" className="mt-3" onClick={() => setCreating(true)}>Create a cut</Button>}</EmptyState></div>
        {creating && <CreateCut onClose={() => setCreating(false)} onCreated={(id) => go("timeline", id)} />}
      </div>
    );
  }

  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title={d?.sequence.name ?? "PreCut"}
        description={d ? <>{timecode(d.sequence.pictureFrames, d.sequence.frameRate.fps)} · {d.sequence.clipCount} clips · {d.sequence.frameRate.fps.toFixed(3).replace(/\.?0+$/, "")} fps · {d.sequence.state.toLowerCase()}</> : undefined}
        actions={
          <>
            <Select aria-label="Cut" className="w-60" value={sid ?? ""} onChange={(e) => go("timeline", e.target.value)}>
              {list.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
            </Select>
            {canEdit && d && (
              <Button size="sm" onClick={async () => {
                const r = await act.run(() => client.duplicateEditorialSequence(pid, d.sequence.id, { name: `${d.sequence.name} (alt)` }), "Alternate cut created");
                if (r) go("timeline", r.sequence.id);
              }}>Duplicate</Button>
            )}
            {d && <Button size="sm" onClick={previewOtio}>Export OTIO…</Button>}
            {canEdit && <Button size="sm" variant="primary" onClick={() => setCreating(true)}>New cut</Button>}
          </>
        }
      />
      <ErrorBanner error={act.error ?? seq.error} onDismiss={act.clear} />
      {d && <Editor key={d.sequence.id} detail={d} />}
      {creating && <CreateCut onClose={() => setCreating(false)} onCreated={(id) => { setCreating(false); go("timeline", id); }} />}
      {otioPreview && (
        <Drawer
          title="Export OpenTimelineIO (.otio)"
          onClose={() => setOtioPreview(null)}
          footer={
            <>
              <Button onClick={() => setOtioPreview(null)}>Cancel</Button>
              <Button variant="primary" onClick={() => {
                downloadText(otioPreview.fileName, otioPreview.otio, "application/json; charset=utf-8");
                setOtioPreview(null);
              }}>Download {otioPreview.fileName}</Button>
            </>
          }
        >
          <p className="text-[12px] text-ink-muted">Review export fidelity before saving. Placeholder clips export with MissingReference media so your NLE can relink them cleanly.</p>
          {otioPreview.warnings.length > 0 ? (
            <div className="space-y-2 border border-warn/40 bg-warn-soft p-3 text-[12px]">
              <p className="section-label text-warn">Lossy mappings & notices ({otioPreview.warnings.length})</p>
              <ul className="list-disc space-y-1 pl-4 text-ink">
                {otioPreview.warnings.map((w, i) => <li key={i}>{w}</li>)}
              </ul>
            </div>
          ) : (
            <p className="text-[12px] text-ok">✓ No lossy mappings detected.</p>
          )}
          <details className="border border-line">
            <summary className="cursor-pointer px-3 py-2 text-[11px] text-ink-muted">Preview JSON ({otioPreview.otio.length} bytes)</summary>
            <pre className="max-h-60 overflow-auto border-t border-line p-3 text-[11px] text-ink-muted">{otioPreview.otio.slice(0, 4000)}</pre>
          </details>
        </Drawer>
      )}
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
  const [rippleMode, setRippleMode] = useState(false);
  const [viewMode, setViewMode] = useState<"timeline" | "list">("timeline");
  const [selected, setSelected] = useState<string | null>(null);
  const [adding, setAdding] = useState<string | null>(null);
  const [addingTrack, setAddingTrack] = useState(false);
  const [drag, setDrag] = useState<{ id: string; mode: "move" | "trim"; x0: number; start: number; dur: number; dx: number } | null>(null);
  const tracks = detail.tracks.filter((t) => !t.hidden);
  const hiddenCount = detail.tracks.length - tracks.length;
  const end = Math.max(detail.sequence.pictureFrames, ...detail.clips.map((c) => c.startFrame + c.durationFrames), fps * 60);
  const pxPerFrame = zoom / fps;
  const width = end * pxPerFrame + 200;
  const sel = detail.clips.find((c) => c.id === selected) ?? null;
  const sid = detail.sequence.id;

  // Clean playback loop: stop outside state updater (fixes React anti-pattern).
  const raf = useRef<number | undefined>(undefined);
  useEffect(() => {
    if (!playing) return;
    let last = performance.now();
    const tick = (now: number) => {
      const dt = (now - last) / 1000;
      last = now;
      setPlayhead((p) => Math.min(end, p + dt * fps));
      raf.current = requestAnimationFrame(tick);
    };
    raf.current = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf.current!);
  }, [playing, fps, end]);

  useEffect(() => {
    if (playing && playhead >= end) setPlaying(false);
  }, [playing, playhead, end]);

  const update = useCallback((c: Clip, patch: { startFrame?: number; durationFrames?: number; ripple?: boolean }) =>
    act.run(() => client.updateClip(pid, sid, c.id, { ...patch, expectedVersion: c.version })), [act, pid, sid]);

  const saveTracks = useCallback((nextTracks: TrackDef[], msg: string) =>
    act.run(() => client.updateEditorialSequence(pid, sid, { tracks: nextTracks, expectedVersion: detail.sequence.version }), msg),
  [act, pid, sid, detail.sequence.version]);

  useEffect(() => {
    const h = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement).closest("input, textarea, select")) return;
      if (e.key === " " || e.key.toLowerCase() === "k") { e.preventDefault(); setPlaying((p) => !p); return; }
      if (e.key === "," || e.key === ".") { e.preventDefault(); setPlayhead((p) => Math.max(0, Math.min(end, Math.round(p) + (e.key === "." ? 1 : -1)))); return; }
      if (e.key.toLowerCase() === "j") { e.preventDefault(); setPlayhead((p) => Math.max(0, p - fps)); return; }
      if (e.key.toLowerCase() === "l") { e.preventDefault(); setPlayhead((p) => Math.min(end, p + fps)); return; }
      if (!sel || !editable) return;
      const step = Math.round(fps);
      if (e.key === "ArrowRight" || e.key === "ArrowLeft") {
        e.preventDefault();
        const dir = e.key === "ArrowRight" ? 1 : -1;
        if (e.shiftKey) update(sel, { durationFrames: Math.max(1, sel.durationFrames + dir * step), ripple: rippleMode });
        else update(sel, { startFrame: Math.max(0, sel.startFrame + dir * step), ripple: rippleMode });
      }
      if (e.key === "Delete" || e.key === "Backspace") {
        e.preventDefault();
        const useRipple = e.shiftKey || rippleMode;
        act.run(() => client.deleteClip(pid, sid, sel.id, useRipple), useRipple ? "Clip removed, gap closed" : "Clip removed");
        setSelected(null);
      }
      if (e.key.toLowerCase() === "s" && playhead > sel.startFrame && playhead < sel.startFrame + sel.durationFrames) {
        act.run(() => client.splitClip(pid, sid, sel.id, Math.round(playhead)), "Clip split");
      }
    };
    window.addEventListener("keydown", h);
    return () => window.removeEventListener("keydown", h);
  }, [sel, editable, fps, end, playhead, rippleMode, act, pid, sid, update]);

  const onPointerMove = (e: RPointerEvent) => drag && setDrag({ ...drag, dx: e.clientX - drag.x0 });
  const onPointerUp = () => {
    if (!drag) return;
    const c = detail.clips.find((x) => x.id === drag.id);
    const df = Math.round(drag.dx / pxPerFrame / (fps / 4)) * (fps / 4); // snap to quarter seconds
    setDrag(null);
    if (!c || Math.abs(df) < 1) return;
    if (drag.mode === "move") update(c, { startFrame: Math.max(0, Math.round(drag.start + df)), ripple: rippleMode });
    else update(c, { durationFrames: Math.max(1, Math.round(drag.dur + df)), ripple: rippleMode });
  };

  const trackById = useMemo(() => new Map(detail.tracks.map((t) => [t.id, t])), [detail.tracks]);
  const current = useMemo(
    () => detail.clips.filter((c) => !c.muted && !trackById.get(c.trackId)?.muted && playhead >= c.startFrame && playhead < c.startFrame + c.durationFrames),
    [detail.clips, playhead, trackById],
  );
  const picture = current.find((c) => trackById.get(c.trackId)?.kind === "Insert") ?? current.find((c) => trackById.get(c.trackId)?.kind === "Picture");
  const frameIdx = picture && picture.frames.length ? Math.min(picture.frames.length - 1, Math.floor(((playhead - picture.startFrame) / picture.durationFrames) * picture.frames.length)) : -1;
  const activeMarkers = current.filter((c) => trackById.get(c.trackId)?.kind === "Markers");
  const activeDialogue = current.filter((c) => trackById.get(c.trackId)?.kind === "Dialogue");
  const ticks = Array.from({ length: Math.ceil(end / fps / 10) + 1 }, (_, i) => i * 10);
  const timelineHeight = Math.min(440, Math.max(160, tracks.length * TRACK_H + 30));

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <div className="grid min-h-0 flex-1 grid-cols-1 border-b border-line lg:grid-cols-[1fr_20rem]">
        {/* Preview monitor */}
        <div className="flex min-h-0 flex-col items-center gap-3 overflow-hidden border-r border-line p-4">
          <div className="grid min-h-0 w-full flex-1 place-items-center [container-type:size]">
            <div className="relative grid aspect-[2.39/1] w-[min(100cqw,calc(100cqh*2.39),48rem)] place-items-center overflow-hidden rounded-xs border border-line-strong bg-[#0c0d10] shadow-md">
              {picture?.frames[frameIdx]?.imageUrl ? (
                <img src={picture.frames[frameIdx]!.imageUrl!} alt="" className="h-full w-full object-cover" referrerPolicy="no-referrer" />
              ) : (
                <div className="px-8 text-center">
                  <p className="text-[18px] tracking-[-0.02em] text-[#f4f4f1]">{picture ? picture.label : "—"}</p>
                  {picture?.sourceSubtitle && <p className="mt-1 font-mono text-[12px] text-[#a3a8b0]">{picture.sourceSubtitle}</p>}
                  {frameIdx >= 0 && <p className="mt-3 text-[13px] text-[#d1d5db]">“{picture!.frames[frameIdx]!.caption}”</p>}
                  {picture?.placeholder && <p className="mt-2 font-mono text-[11px] uppercase tracking-[0.1em] text-[#fbbf24]">placeholder</p>}
                </div>
              )}
              {activeMarkers.length > 0 && (
                <div className="absolute left-3 top-2 flex flex-wrap gap-1.5">
                  {activeMarkers.map((c) => (
                    <span key={c.id} className="border border-[#fbbf24]/50 bg-black/80 px-2 py-0.5 font-mono text-[11px] text-[#fbbf24]">{c.label}{c.text ? `: ${c.text}` : ""}</span>
                  ))}
                </div>
              )}
              {activeDialogue.length > 0 && (
                <div className="absolute bottom-3 left-1/2 flex max-w-[85%] -translate-x-1/2 flex-col items-center gap-1">
                  {activeDialogue.map((c) => (
                    <p key={c.id} className="bg-black/85 px-2.5 py-0.5 text-center text-[12px] text-[#f4f4f1]">{c.text ?? c.label}</p>
                  ))}
                </div>
              )}
            </div>
          </div>
          <div className="flex shrink-0 flex-wrap items-center gap-2 font-mono text-[13px] tabular-nums">
            <Button size="sm" onClick={() => setPlayhead(0)} aria-label="Go to start">⏮</Button>
            <Button size="sm" onClick={() => setPlayhead((p) => Math.max(0, Math.round(p) - 1))} aria-label="Previous frame">−1f</Button>
            <Button size="sm" onClick={() => setPlaying(!playing)} aria-label={playing ? "Pause" : "Play"}>{playing ? "❚❚" : "▶"}</Button>
            <Button size="sm" onClick={() => setPlayhead((p) => Math.min(end, Math.round(p) + 1))} aria-label="Next frame">+1f</Button>
            <span>{timecode(Math.round(playhead), fps)}</span>
            <span className="text-ink-faint">/ {timecode(detail.sequence.pictureFrames, fps)}</span>
          </div>
        </div>
        {/* Inspector */}
        <aside className="overflow-y-auto p-4">
          {sel ? <ClipInspector key={sel.id} clip={sel} detail={detail} editable={editable} rippleMode={rippleMode} onClose={() => setSelected(null)} /> : (
            <div className="space-y-4">
              <h2 className="section-label">Cut</h2>
              {detail.issues.length === 0 ? <p className="text-[12px] text-ok">✓ No overlaps or gaps in picture.</p> : (
                <ul className="space-y-1 text-[12px]">{detail.issues.map((i, n) => <li key={n} className={i.severity === "error" ? "text-danger" : i.severity === "warning" ? "text-warn" : "text-ink-muted"}>{i.message}</li>)}</ul>
              )}
              {editable && (
                <div className="space-y-2">
                  <h3 className="section-label">Add clip at playhead</h3>
                  <div className="flex flex-wrap gap-2">{tracks.map((t) => <Button key={t.id} size="sm" onClick={() => setAdding(t.id)}>{t.id}</Button>)}</div>
                </div>
              )}
              {canEdit && (
                <div className="flex flex-wrap gap-2">
                  <Button size="sm" onClick={() => act.run(() => client.updateEditorialSequence(pid, sid, { state: detail.sequence.state === "Draft" ? "Locked" : "Draft", expectedVersion: detail.sequence.version }), detail.sequence.state === "Draft" ? "Cut locked" : "Cut unlocked")}>
                    {detail.sequence.state === "Draft" ? "Lock cut" : "Unlock cut"}
                  </Button>
                  {editable && <Button size="sm" onClick={() => setAddingTrack(true)}>+ Track</Button>}
                </div>
              )}
              <ErrorBanner error={act.error} onDismiss={act.clear} />
            </div>
          )}
        </aside>
      </div>

      {/* Timeline toolbar */}
      <div className="flex flex-wrap items-center gap-4 border-b border-line px-4 py-1.5 text-[11px] text-ink-muted">
        <Tabs value={viewMode} onChange={setViewMode} label="Timeline display" options={[{ id: "timeline", label: "Timeline" }, { id: "list", label: "Accessible list" }]} />
        {viewMode === "timeline" && (
          <label className="flex items-center gap-2">zoom <input type="range" min={1} max={40} value={zoom} onChange={(e) => setZoom(Number(e.target.value))} aria-label="Timeline zoom" /></label>
        )}
        {editable && (
          <label className="flex items-center gap-1.5 text-ink-muted">
            <input type="checkbox" checked={rippleMode} onChange={(e) => setRippleMode(e.target.checked)} />
            ripple edits
          </label>
        )}
        {hiddenCount > 0 && editable && (
          <button type="button" className="underline underline-offset-4 hover:text-ink" onClick={() => saveTracks(detail.tracks.map((t) => ({ ...t, hidden: false })), "Showed all tracks")}>
            show {hiddenCount} hidden track{hiddenCount > 1 ? "s" : ""}
          </button>
        )}
        {drag && <span className="text-ink">{drag.mode === "move" ? "moving" : "trimming"} {(drag.dx / zoom).toFixed(2)}s</span>}
      </div>

      {viewMode === "list" ? (
        <div className="max-h-[420px] shrink-0 overflow-auto p-4">
          <table className={table.wrap}>
            <thead className={table.head}>
              <tr><th className={table.th}>Track</th><th className={table.th}>Clip</th><th className={table.th}>In</th><th className={table.th}>Out</th><th className={table.th}>Source</th><th className={table.th}>Offset / flags</th><th className={table.th} /></tr>
            </thead>
            <tbody>
              {detail.clips.map((c) => (
                <tr key={c.id} className={cx(table.row, selected === c.id && "bg-accent-soft")}>
                  <td className={table.td}>{c.trackId}</td>
                  <td className={table.td}>{c.label}</td>
                  <td className={cx(table.td, "font-mono text-[11px]")}>{timecode(c.startFrame, fps)}</td>
                  <td className={cx(table.td, "font-mono text-[11px]")}>{timecode(c.startFrame + c.durationFrames, fps)}</td>
                  <td className={table.td}>{c.sourceTitle ? `${c.sourceTitle} (${c.sourceType})` : "—"}</td>
                  <td className={table.td}>
                    {c.intendedOffsetFrames ? <Badge tone="accent">{c.intendedOffsetFrames < 0 ? `J-cut ${c.intendedOffsetFrames}f` : `L-cut +${c.intendedOffsetFrames}f`}</Badge> : null}{" "}
                    {c.placeholder && <Badge tone="warn">placeholder</Badge>} {c.muted && <Badge>muted</Badge>}
                  </td>
                  <td className={table.td}>
                    <button type="button" className="text-xs underline underline-offset-4" onClick={() => { setSelected(c.id); setPlayhead(c.startFrame); }}>inspect</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : (
        <div className="relative shrink-0 overflow-auto" style={{ height: timelineHeight }} onPointerMove={onPointerMove} onPointerUp={onPointerUp} onPointerLeave={onPointerUp}>
          <div className="relative" style={{ width: width + HEAD_W }}>
            <div className="sticky top-0 z-20 flex h-7 border-b border-line bg-canvas" onClick={(e) => { const r = (e.currentTarget as HTMLElement).getBoundingClientRect(); setPlayhead(Math.max(0, (e.clientX - r.left - HEAD_W) / pxPerFrame)); }}>
              <div className="sticky left-0 z-10 shrink-0 border-r border-line bg-canvas" style={{ width: HEAD_W }} />
              <div className="relative flex-1">
                {ticks.map((s) => <span key={s} className="absolute top-1 border-l border-line pl-1 text-[10px] tabular-nums text-ink-faint" style={{ left: s * zoom }}>{Math.floor(s / 60)}:{String(s % 60).padStart(2, "0")}</span>)}
              </div>
            </div>
            {tracks.map((t) => {
              const hasClips = detail.clips.some((c) => c.trackId === t.id);
              return (
                <div key={t.id} className="flex border-b border-line" style={{ height: TRACK_H }}>
                  <div className="sticky left-0 z-10 flex shrink-0 items-center justify-between gap-1 border-r border-line bg-canvas px-2" style={{ width: HEAD_W }}>
                    <div className="min-w-0">
                      <span className={cx("block text-[11px]", t.muted ? "text-ink-faint line-through" : "text-ink")}>{t.id}</span>
                      <span className="block truncate text-[10px] text-ink-faint">{t.name}</span>
                    </div>
                    {editable && (
                      <div className="flex shrink-0 items-center gap-0.5 text-[10px]">
                        <button type="button" aria-label={`Mute ${t.id}`} title="Mute track"
                          onClick={() => saveTracks(detail.tracks.map((x) => x.id === t.id ? { ...x, muted: !x.muted } : x), `${t.id} ${t.muted ? "unmuted" : "muted"}`)}
                          className={cx("border px-1 py-0.5", t.muted ? "border-warn text-warn" : "border-line text-ink-faint hover:text-ink")}>M</button>
                        <button type="button" aria-label={`Hide ${t.id}`} title="Hide track"
                          onClick={() => saveTracks(detail.tracks.map((x) => x.id === t.id ? { ...x, hidden: true } : x), `${t.id} hidden`)}
                          className="border border-line px-1 py-0.5 text-ink-faint hover:text-ink">H</button>
                        {!hasClips && detail.tracks.length > 1 && (
                          <button type="button" aria-label={`Remove ${t.id}`} title="Remove empty track"
                            onClick={() => saveTracks(detail.tracks.filter((x) => x.id !== t.id), `${t.id} removed`)}
                            className="border border-line px-1 py-0.5 text-ink-faint hover:text-danger">×</button>
                        )}
                      </div>
                    )}
                  </div>
                  <div className={cx("relative flex-1", t.muted && "opacity-40")}>
                    {detail.clips.filter((c) => c.trackId === t.id).map((c) => {
                      const dragging = drag?.id === c.id;
                      const left = (c.startFrame + (dragging && drag.mode === "move" ? drag.dx / pxPerFrame : 0)) * pxPerFrame;
                      const w = Math.max(3, (c.durationFrames + (dragging && drag.mode === "trim" ? drag.dx / pxPerFrame : 0)) * pxPerFrame);
                      const emotionMix = Math.round((((c.intensity ?? 0) + 5) / 10) * 45 + 15);
                      return (
                        <div key={c.id} role="button" tabIndex={0} aria-label={`${c.label}, ${timecode(c.startFrame, fps)}`} aria-pressed={selected === c.id}
                          onClick={() => setSelected(c.id)} onKeyDown={(e) => (e.key === "Enter" || e.key === " ") && (e.preventDefault(), setSelected(c.id))}
                          onPointerDown={(e) => { if (!editable) return; setSelected(c.id); (e.target as HTMLElement).setPointerCapture?.(e.pointerId); setDrag({ id: c.id, mode: "move", x0: e.clientX, start: c.startFrame, dur: c.durationFrames, dx: 0 }); }}
                          className={cx("absolute top-1 bottom-1 overflow-hidden border px-1.5 text-[11px] leading-tight", selected === c.id ? "border-ink" : "border-line-strong", c.placeholder && "border-dashed", editable && "cursor-grab", c.muted && "opacity-40")}
                          style={{ left, width: w, background: `color-mix(in srgb, ${trackColor[t.kind] ?? "#888"} ${t.kind === "Emotion" ? emotionMix : 18}%, var(--color-canvas))` }}>
                          <span className="flex items-center gap-1 truncate text-ink">
                            <span className="truncate">{c.label}</span>
                            {c.intendedOffsetFrames ? <span className="shrink-0 text-[9px] text-warn">{c.intendedOffsetFrames < 0 ? "J" : "L"}{Math.abs(c.intendedOffsetFrames)}f</span> : null}
                          </span>
                          {w > 60 && <span className="block truncate text-ink-faint">{c.text ?? c.sourceSubtitle ?? ""}</span>}
                          {editable && <span className="absolute inset-y-0 right-0 w-1.5 cursor-ew-resize hover:bg-ink/40"
                            onPointerDown={(e) => { e.stopPropagation(); setSelected(c.id); (e.target as HTMLElement).setPointerCapture?.(e.pointerId); setDrag({ id: c.id, mode: "trim", x0: e.clientX, start: c.startFrame, dur: c.durationFrames, dx: 0 }); }} />}
                        </div>
                      );
                    })}
                  </div>
                </div>
              );
            })}
            <div aria-hidden className="pointer-events-none absolute top-0 bottom-0 z-30 w-px bg-danger" style={{ left: HEAD_W + playhead * pxPerFrame }} />
          </div>
        </div>
      )}
      {adding && <AddClip trackId={adding} detail={detail} at={Math.round(playhead)} onClose={() => setAdding(null)} />}
      {addingTrack && <AddTrackDrawer detail={detail} onSave={(t) => saveTracks([...detail.tracks, t], `Track ${t.id} added`)} onClose={() => setAddingTrack(false)} />}
    </div>
  );
}

function ClipInspector({ clip, detail, editable, rippleMode, onClose }: { clip: Clip; detail: SequenceDetail; editable: boolean; rippleMode: boolean; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const scenes = useAsync(() => client.scenes(pid), [pid]);
  const shots = useAsync(() => client.shots(pid), [pid]);
  const media = useAsync(() => client.mediaAssets(pid), [pid]);
  const fps = detail.sequence.frameRate.fps;
  const [f, setF] = useState({
    label: clip.label,
    text: clip.text ?? "",
    seconds: (clip.durationFrames / fps).toFixed(2),
    intensity: clip.intensity ?? 0,
    intendedOffsetFrames: clip.intendedOffsetFrames != null ? String(clip.intendedOffsetFrames) : "",
    placeholder: clip.placeholder,
    muted: clip.muted,
    transitionIn: clip.transitionIn ?? "",
    sourceObjectId: clip.sourceObjectId ?? "",
  });
  const kind = detail.tracks.find((t) => t.id === clip.trackId)?.kind;
  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between"><h2 className="section-label">{clip.trackId} clip</h2><button type="button" className="text-[11px] underline underline-offset-4" onClick={onClose}>deselect</button></div>
      <p className="font-mono text-[12px] tabular-nums text-ink-muted">{timecode(clip.startFrame, fps)} → {timecode(clip.startFrame + clip.durationFrames, fps)}</p>
      {clip.sourceTitle && <p className="text-[12px]">Source: <span className="text-ink">{clip.sourceTitle}</span> <span className="text-ink-faint">({clip.sourceType})</span></p>}
      {clip.frames.length > 0 && <p className="text-[12px] text-ink-muted">{clip.frames.length} storyboard frame{clip.frames.length > 1 ? "s" : ""}</p>}
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Label"><TextInput disabled={!editable} value={f.label} onChange={(e) => setF({ ...f, label: e.target.value })} /></Field>
      {(kind === "Picture" || kind === "Insert" || kind === "Dialogue") && (
        <Field label="Linked ontology source" hint="Bind a Scene, Shot, or MediaAsset (replaces placeholder)">
          <Select disabled={!editable} value={f.sourceObjectId} onChange={(e) => setF({ ...f, sourceObjectId: e.target.value })}>
            <option value="">— unlinked placeholder —</option>
            <optgroup label="Scenes">
              {(scenes.data ?? []).filter((s) => s.status !== "Retired").map((s) => <option key={s.id} value={s.id}>Sc {s.sceneNumber ?? "—"} · {s.title}</option>)}
            </optgroup>
            <optgroup label="Shots">
              {(shots.data ?? []).filter((s) => s.status !== "Omitted").map((s) => <option key={s.id} value={s.id}>Shot {s.number} · {s.description.slice(0, 32)}</option>)}
            </optgroup>
            <optgroup label="Media assets">
              {(media.data ?? []).map((m) => <option key={m.id} value={m.id}>{m.name} ({m.kind})</option>)}
            </optgroup>
          </Select>
        </Field>
      )}
      <Field label="Duration (s)"><TextInput disabled={!editable} type="number" step="0.25" value={f.seconds} onChange={(e) => setF({ ...f, seconds: e.target.value })} /></Field>
      {kind !== "Picture" && <Field label="Text"><TextArea disabled={!editable} value={f.text} onChange={(e) => setF({ ...f, text: e.target.value })} /></Field>}
      {kind === "Emotion" && (
        <Field label={`Intensity ${f.intensity} (−5 calm … +5 peak)`}>
          <input type="range" min={-5} max={5} disabled={!editable} value={f.intensity} onChange={(e) => setF({ ...f, intensity: Number(e.target.value) })} className="w-full" />
        </Field>
      )}
      {(kind === "Picture" || kind === "Dialogue") && (
        <Field label="Split-edit offset (frames)" hint="Negative = J-cut (audio leads), positive = L-cut (audio trails)">
          <TextInput disabled={!editable} type="number" placeholder="0" value={f.intendedOffsetFrames} onChange={(e) => setF({ ...f, intendedOffsetFrames: e.target.value })} />
        </Field>
      )}
      {kind === "Picture" && <Field label="Transition in"><Select disabled={!editable} value={f.transitionIn} onChange={(e) => setF({ ...f, transitionIn: e.target.value })}><option value="">cut</option><option value="dissolve">dissolve</option><option value="fade">fade from black</option></Select></Field>}
      <label className="flex items-center gap-2 text-[12px]"><input type="checkbox" disabled={!editable} checked={f.placeholder} onChange={(e) => setF({ ...f, placeholder: e.target.checked })} /> Placeholder</label>
      <label className="flex items-center gap-2 text-[12px]"><input type="checkbox" disabled={!editable} checked={f.muted} onChange={(e) => setF({ ...f, muted: e.target.checked })} /> Muted</label>
      {editable && (
        <div className="flex flex-wrap gap-2">
          <Button variant="primary" size="sm" disabled={act.busy} onClick={() => act.run(() => client.updateClip(pid, detail.sequence.id, clip.id, {
            label: f.label,
            text: f.text || undefined,
            durationFrames: Math.max(1, Math.round(Number(f.seconds) * fps)),
            intensity: kind === "Emotion" ? f.intensity : undefined,
            intendedOffsetFrames: f.intendedOffsetFrames === "" ? 0 : Number(f.intendedOffsetFrames),
            sourceObjectId: f.sourceObjectId || undefined,
            clearSource: !f.sourceObjectId && !!clip.sourceObjectId,
            placeholder: f.placeholder,
            muted: f.muted,
            transitionIn: f.transitionIn || undefined,
            ripple: rippleMode || kind === "Picture",
            expectedVersion: clip.version,
          }), "Clip updated")}>Save</Button>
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
  const shots = useAsync(() => client.shots(pid), [pid]);
  const media = useAsync(() => client.mediaAssets(pid), [pid]);
  const act = useAction();
  const kind = detail.tracks.find((t) => t.id === trackId)?.kind;
  const fps = detail.sequence.frameRate.fps;
  const [f, setF] = useState({ label: "", text: "", seconds: "5", sourceObjectId: "", intensity: 0, intendedOffsetFrames: "" });
  return (
    <Drawer title={`Add to ${trackId}`} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy || (!f.label && !f.sourceObjectId)} onClick={async () => {
      const scene = scenes.data?.find((s) => s.id === f.sourceObjectId);
      const shot = shots.data?.find((s) => s.id === f.sourceObjectId);
      const asset = media.data?.find((m) => m.id === f.sourceObjectId);
      const r = await act.run(() => client.addClip(pid, detail.sequence.id, {
        trackId,
        startFrame: at,
        durationFrames: Math.max(1, Math.round(Number(f.seconds) * fps)),
        label: f.label || scene?.title || (shot ? `Shot ${shot.number}` : asset?.name) || "Clip",
        text: f.text || undefined,
        sourceObjectId: f.sourceObjectId || undefined,
        intensity: kind === "Emotion" ? f.intensity : undefined,
        intendedOffsetFrames: f.intendedOffsetFrames ? Number(f.intendedOffsetFrames) : undefined,
        placeholder: !asset && kind !== "Markers" && kind !== "Emotion",
      }), "Clip added");
      if (r) onClose();
    }}>Add</Button></>}>
      <p className="font-mono text-[12px] text-ink-muted">at {timecode(at, fps)}</p>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      {(kind === "Picture" || kind === "Insert" || kind === "Dialogue") && (
        <Field label="Source (Scene, Shot, or MediaAsset)">
          <Select value={f.sourceObjectId} onChange={(e) => setF({ ...f, sourceObjectId: e.target.value })}>
            <option value="">— placeholder —</option>
            <optgroup label="Scenes">{scenes.data?.filter((s) => s.status !== "Retired").map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ?? "—"} · {s.title}</option>)}</optgroup>
            <optgroup label="Shots">{shots.data?.filter((s) => s.status !== "Omitted").map((s) => <option key={s.id} value={s.id}>Shot {s.number} · {s.description.slice(0, 32)}</option>)}</optgroup>
            <optgroup label="Media assets">{media.data?.map((m) => <option key={m.id} value={m.id}>{m.name} ({m.kind})</option>)}</optgroup>
          </Select>
        </Field>
      )}
      <Field label="Label"><TextInput value={f.label} placeholder={kind === "Music" ? "temp: piano cue" : kind === "Markers" ? "act break" : ""} onChange={(e) => setF({ ...f, label: e.target.value })} /></Field>
      {kind !== "Picture" && <Field label="Text"><TextArea value={f.text} onChange={(e) => setF({ ...f, text: e.target.value })} /></Field>}
      <Field label="Duration (s)"><TextInput type="number" step="0.25" value={f.seconds} onChange={(e) => setF({ ...f, seconds: e.target.value })} /></Field>
      {(kind === "Picture" || kind === "Dialogue") && (
        <Field label="J/L-cut offset (frames, optional)"><TextInput type="number" placeholder="e.g. -24 for 1s J-cut" value={f.intendedOffsetFrames} onChange={(e) => setF({ ...f, intendedOffsetFrames: e.target.value })} /></Field>
      )}
      {kind === "Emotion" && (
        <Field label={`Intensity ${f.intensity} (−5 … +5)`}>
          <input type="range" min={-5} max={5} value={f.intensity} onChange={(e) => setF({ ...f, intensity: Number(e.target.value) })} className="w-full" />
        </Field>
      )}
      <Badge>{kind}</Badge>
    </Drawer>
  );
}

function AddTrackDrawer({ detail, onSave, onClose }: { detail: SequenceDetail; onSave: (t: TrackDef) => Promise<unknown>; onClose: () => void }) {
  const [id, setId] = useState(`A${detail.tracks.length + 1}`);
  const [name, setName] = useState("Extra audio");
  const [kind, setKind] = useState<TrackKind>("Effects");
  return (
    <Drawer title="Add track" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={!id.trim() || !name.trim()} onClick={async () => {
      const r = await onSave({ id: id.trim(), name: name.trim(), kind, muted: false, hidden: false });
      if (r) onClose();
    }}>Add track</Button></>}>
      <Field label="Track ID"><TextInput maxLength={32} value={id} onChange={(e) => setId(e.target.value)} /></Field>
      <Field label="Name"><TextInput value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <Field label="Kind"><Select value={kind} onChange={(e) => setKind(e.target.value as TrackKind)}>{TRACK_KINDS.map((k) => <option key={k} value={k}>{k}</option>)}</Select></Field>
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
