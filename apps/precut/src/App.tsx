import { Badge, ProductApp } from "@filmos/design-system";
import { TimelineView } from "./views/Timeline";
import { CompareView } from "./views/Compare";

/**
 * PreCut (spec §11): animatic-style editorial sequences built from scenes and storyboards before footage exists, then
 * swapped for takes. Alternate cuts are duplicates; the source cut is never modified. Exports OpenTimelineIO.
 */
export function App() {
  return (
    <ProductApp
      product="PreCut"
      tagline="Cut the film before you shoot it. Every clip remembers the scene it came from."
      views={[
        { id: "timeline", label: "Timeline", render: () => <TimelineView /> },
        { id: "compare", label: "Compare cuts", render: () => <CompareView /> },
      ]}
      headerRight={() => <Badge tone="accent">pre-visualisation</Badge>}
      status={() => <span>Space: play/pause · ←/→: nudge selected clip 1s · Shift+←/→: trim · Delete: remove (Shift: ripple) · S: split at playhead</span>}
    />
  );
}
