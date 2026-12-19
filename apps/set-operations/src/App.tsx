import { ProductApp, Badge } from "@filmos/design-system";
import { DayView } from "./views/Day";
import { TakesView } from "./views/Takes";
import { ContinuityView } from "./views/Continuity";
import { ProgressView } from "./views/Progress";

/** Set Operations (spec §12): the day's plan against reality: times, takes, continuity, daily reports and progress. */
export function App() {
  return (
    <ProductApp
      product="Set Operations"
      tagline="Log the day as it happens. The plan stays intact; reality is recorded beside it."
      views={[
        { id: "day", label: "Today", render: () => <DayView /> },
        { id: "takes", label: "Take log", render: () => <TakesView /> },
        { id: "continuity", label: "Continuity", render: () => <ContinuityView /> },
        { id: "progress", label: "Progress", render: () => <ProgressView /> },
      ]}
      headerRight={() => <Badge tone="accent">on set</Badge>}
      status={() => <span>Takes and reports are records: they never edit the schedule. Strip status shows what was actually shot.</span>}
    />
  );
}
