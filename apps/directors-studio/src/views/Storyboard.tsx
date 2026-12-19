import { client } from "@filmos/ontology-sdk";
import { EmptyState, ErrorBanner, PageHeader, useAsync, useProduct } from "@filmos/design-system";
import { SceneRail, useCoverage } from "../scenes";

/** Frame grid for a scene. Frames without an image render as a captioned card with the shot's framing. */
export function StoryboardView() {
  const { pid, revision, param, go } = useProduct();
  const coverage = useCoverage();
  const sceneId = param ?? coverage.data?.find((c) => !c.retired && c.storyboardFrames > 0)?.sceneId ?? coverage.data?.[0]?.sceneId ?? null;
  const shots = useAsync(() => (sceneId ? client.shots(pid, sceneId) : Promise.resolve([])), [pid, sceneId, revision]);
  const c = coverage.data?.find((x) => x.sceneId === sceneId);
  const frames = (shots.data ?? []).filter((s) => s.status !== "Omitted").flatMap((s) => s.frames.map((f, i) => ({ shot: s, frame: f, index: i })));
  const total = frames.reduce((a, f) => a + (f.frame.durationSeconds ?? 0), 0);
  return (
    <div className="flex h-full flex-col">
      <PageHeader title="Storyboards" description={c ? `${c.heading} · ${frames.length} frames · ${total}s boarded` : undefined} />
      <div className="flex min-h-0 flex-1">
        {coverage.data && <SceneRail coverage={coverage.data} selected={sceneId} onSelect={(id) => go("boards", id)} />}
        <div className="min-w-0 flex-1 overflow-y-auto p-6">
          <ErrorBanner error={shots.error} />
          {frames.length === 0 ? <EmptyState title="No storyboard frames">Add frames to shots in the shot list.</EmptyState> : (
            <ol className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4">
              {frames.map(({ shot, frame, index }) => (
                <li key={frame.id} className="border border-line">
                  <div className="relative aspect-[2.39/1] overflow-hidden border-b border-line bg-sunken">
                    {frame.imageUrl ? <img src={frame.imageUrl} alt={frame.caption} className="h-full w-full object-cover" loading="lazy" referrerPolicy="no-referrer" /> : (
                      <div className="absolute inset-0 grid place-items-center text-center">
                        <div>
                          <p className="text-[28px] tracking-[-0.03em] text-ink-faint">{shot.size ?? "—"}</p>
                          <p className="text-[11px] uppercase tracking-[0.08em] text-ink-faint">{[shot.angle, shot.movement].filter(Boolean).join(" · ")}</p>
                        </div>
                        <div aria-hidden className="pointer-events-none absolute inset-[12%] border border-dashed border-line" />
                      </div>
                    )}
                    <span className="absolute left-2 top-2 bg-canvas/80 px-1.5 text-[11px] tabular-nums">{shot.number}.{index + 1}</span>
                    {frame.durationSeconds != null && <span className="absolute right-2 top-2 bg-canvas/80 px-1.5 text-[11px] tabular-nums">{frame.durationSeconds}s</span>}
                  </div>
                  <p className="px-3 py-2 text-[12px]">{frame.caption}<span className="block text-[11px] text-ink-faint">{shot.lens ?? ""}{shot.lens && shot.purpose ? " · " : ""}{shot.purpose ?? ""}</span></p>
                </li>
              ))}
            </ol>
          )}
        </div>
      </div>
    </div>
  );
}
