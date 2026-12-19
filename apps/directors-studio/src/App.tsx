import { Badge, ProductApp } from "@filmos/design-system";
import { ShotListView } from "./views/ShotList";
import { StoryboardView } from "./views/Storyboard";
import { CoverageView } from "./views/Coverage";

/** Director's Studio (spec §11 shot planning, §15 Shot): coverage plans and storyboards attached to scene identity. */
export function App() {
  return (
    <ProductApp
      product="Director's Studio"
      tagline="Shot lists and storyboards that follow the scene through every rewrite."
      views={[
        { id: "shots", label: "Shot list", render: () => <ShotListView /> },
        { id: "boards", label: "Storyboards", render: () => <StoryboardView /> },
        { id: "coverage", label: "Coverage", render: () => <CoverageView /> },
      ]}
      headerRight={() => <Badge tone="accent">shot planning</Badge>}
      status={() => <span>Shots attach to scenes, not page numbers: renumbering or reordering the script keeps every plan in place.</span>}
    />
  );
}
