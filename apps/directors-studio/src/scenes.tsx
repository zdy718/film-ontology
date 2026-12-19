import { client, type SceneCoverage } from "@filmos/ontology-sdk";
import { SceneNo, cx, useAsync, useProduct } from "@filmos/design-system";

export const SIZES = ["EWS", "WS", "FS", "MWS", "MS", "MCU", "CU", "ECU", "Insert", "OTS", "POV", "2-shot"];
export const MOVES = ["Static", "Pan", "Tilt", "Dolly in", "Dolly out", "Track", "Crane", "Handheld", "Steadicam", "Zoom", "Push in"];
export const ANGLES = ["Eye level", "Low", "High", "Overhead", "Dutch", "Ground"];

export function useCoverage() {
  const { pid, revision } = useProduct();
  return useAsync(() => client.coverage(pid), [pid, revision]);
}

/** Left rail: scenes in script order with their coverage count. */
export function SceneRail({ coverage, selected, onSelect }: { coverage: SceneCoverage[]; selected: string | null; onSelect: (id: string) => void }) {
  return (
    <nav aria-label="Scenes" className="w-64 shrink-0 overflow-y-auto border-r border-line">
      <ul>
        {coverage.filter((c) => !c.retired).map((c) => (
          <li key={c.sceneId}>
            <button onClick={() => onSelect(c.sceneId)} aria-current={selected === c.sceneId}
              className={cx("flex w-full items-start gap-2 border-l-2 px-3 py-2 text-left text-[12px]", selected === c.sceneId ? "border-ink bg-sunken text-ink" : "border-transparent text-ink-muted hover:text-ink")}>
              <SceneNo n={c.sceneNumber} />
              <span className="min-w-0 flex-1"><span className="block truncate">{c.heading ?? c.title}</span>
                <span className={cx("text-[11px]", c.shotCount === 0 ? "text-warn" : "text-ink-faint")}>{c.shotCount} shot{c.shotCount === 1 ? "" : "s"}{c.storyboardFrames ? ` · ${c.storyboardFrames} frames` : ""}</span></span>
            </button>
          </li>
        ))}
      </ul>
    </nav>
  );
}
