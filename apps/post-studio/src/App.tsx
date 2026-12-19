import { Badge, ProductApp } from "@filmos/design-system";
import { OverviewView } from "./views/Overview";
import { MediaView } from "./views/Media";
import { ReviewView } from "./views/Review";
import { TasksView } from "./views/Tasks";
import { DeliveryView } from "./views/Delivery";
import { TraceView } from "./views/Trace";

/**
 * Post Studio (spec §12): media references (never the media itself), frame-accurate review notes, post tasks,
 * deliverables and rights evidence, with a trace from every scene to the takes and cuts that cover it.
 */
export function App() {
  return (
    <ProductApp
      product="Post Studio"
      tagline="From circled take to delivered master, with every link kept."
      views={[
        { id: "overview", label: "Overview", render: () => <OverviewView /> },
        { id: "media", label: "Media", render: () => <MediaView /> },
        { id: "review", label: "Review", render: () => <ReviewView /> },
        { id: "tasks", label: "Tasks", render: () => <TasksView /> },
        { id: "delivery", label: "Delivery", render: () => <DeliveryView /> },
        { id: "trace", label: "Trace", render: () => <TraceView /> },
      ]}
      headerRight={() => <Badge tone="accent">references only</Badge>}
      status={() => <span>Film OS stores media references and checksums, never camera originals. Rights records are evidence, not legal clearance.</span>}
    />
  );
}
