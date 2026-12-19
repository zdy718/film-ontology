import { useState } from "react";
import { client, type SceneCoverage } from "@filmos/ontology-sdk";
import { Button, Drawer, ErrorBanner, Field, SceneNo, TextInput, cx, useAction, useAsync, useProduct } from "@filmos/design-system";

export const SIZES = ["EWS", "WS", "FS", "MWS", "MS", "MCU", "CU", "ECU", "Insert", "OTS", "POV", "2-shot"];
export const MOVES = ["Static", "Pan", "Tilt", "Dolly in", "Dolly out", "Track", "Crane", "Handheld", "Steadicam", "Zoom", "Push in"];
export const ANGLES = ["Eye level", "Low", "High", "Overhead", "Dutch", "Ground"];

export const ASPECT_RATIOS = [
  { id: "2.39", label: "2.39:1 (Scope)", css: "2.39 / 1" },
  { id: "1.85", label: "1.85:1 (Flat)", css: "1.85 / 1" },
  { id: "16:9", label: "16:9 (HD)", css: "16 / 9" },
  { id: "4:3", label: "4:3 (Academy)", css: "4 / 3" },
] as const;

export function canonicalSize(v: string | null | undefined): string {
  if (!v) return "WS";
  return SIZES.find((s) => s.toLowerCase() === v.toLowerCase()) ?? v;
}

export function useCoverage() {
  const { pid, revision } = useProduct();
  return useAsync(() => client.coverage(pid), [pid, revision]);
}

/** Left rail: scenes in script order with coverage counts and standalone scene creation (§34). */
export function SceneRail({ coverage, selected, onSelect }: { coverage: SceneCoverage[]; selected: string | null; onSelect: (id: string) => void }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  const [creating, setCreating] = useState(false);
  const [title, setTitle] = useState("");
  const [heading, setHeading] = useState("INT. LOCATION - DAY");

  return (
    <nav aria-label="Scenes" className="no-print flex w-64 shrink-0 flex-col border-r border-line">
      <ul className="flex-1 overflow-y-auto">
        {coverage.filter((c) => !c.retired).map((c) => (
          <li key={c.sceneId}>
            <button type="button" onClick={() => onSelect(c.sceneId)} aria-current={selected === c.sceneId ? "page" : undefined}
              className={cx("flex w-full items-start gap-2 border-l-2 px-3 py-2 text-left text-[12px]", selected === c.sceneId ? "border-ink bg-sunken text-ink" : "border-transparent text-ink-muted hover:text-ink")}>
              <SceneNo n={c.sceneNumber} />
              <span className="min-w-0 flex-1"><span className="block truncate">{c.heading ?? c.title}</span>
                <span className={cx("text-[11px]", c.shotCount === 0 ? "text-warn" : "text-ink-faint")}>{c.shotCount} shot{c.shotCount === 1 ? "" : "s"}{c.storyboardFrames ? ` · ${c.storyboardFrames} frames` : ""}</span></span>
            </button>
          </li>
        ))}
      </ul>
      {canEdit && (
        <div className="border-t border-line p-3">
          <Button size="sm" className="w-full" onClick={() => setCreating(true)}>+ New scene</Button>
        </div>
      )}
      {creating && (
        <Drawer title="New scene" onClose={() => setCreating(false)} footer={<><Button onClick={() => setCreating(false)}>Cancel</Button><Button variant="primary" disabled={act.busy || !title.trim()} onClick={async () => {
          const s = await act.run(() => client.createScene(pid, { title: title.trim(), heading: heading.trim() || undefined }), "Scene created");
          if (s) { setCreating(false); setTitle(""); onSelect(s.id); }
        }}>Create</Button></>}>
          <ErrorBanner error={act.error} onDismiss={act.clear} />
          <Field label="Title"><TextInput value={title} placeholder="e.g. Harbor arrival" onChange={(e) => setTitle(e.target.value)} /></Field>
          <Field label="Heading"><TextInput value={heading} placeholder="EXT. HARBOR - DAWN" onChange={(e) => setHeading(e.target.value.toUpperCase())} /></Field>
        </Drawer>
      )}
    </nav>
  );
}
