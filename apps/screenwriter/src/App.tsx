import { Badge, ProductApp } from "@filmos/design-system";
import { WriteView } from "./views/Write";
import { ReadView } from "./views/Read";
import { RevisionsView } from "./views/Revisions";

/**
 * Screenwriter (spec §10): a typed-block screenplay editor. Drafts are private and saved continuously; publishing
 * creates an immutable revision that the rest of Film OS (breakdowns, schedules, cuts) reacts to.
 */
export function App() {
  return (
    <ProductApp
      product="Screenwriter"
      tagline="Write in screenplay format. Publish revisions the whole production can follow."
      views={[
        { id: "write", label: "Write", render: () => <WriteView /> },
        { id: "read", label: "Read", render: () => <ReadView /> },
        { id: "revisions", label: "Revisions", render: () => <RevisionsView /> },
      ]}
      headerRight={() => <Badge tone="accent">typed blocks</Badge>}
      status={() => <span>Enter: next block · Tab / Shift+Tab: change block type · ⌘↑/⌘↓: move between blocks · Backspace on empty: delete block</span>}
    />
  );
}
