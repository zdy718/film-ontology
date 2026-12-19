import { ProductApp, Badge } from "@filmos/design-system";
import { StripboardView } from "./views/Stripboard";
import { BreakdownView } from "./views/Breakdown";
import { ResourcesView } from "./views/Resources";
import { CallSheetsView } from "./views/CallSheets";

/**
 * Production Planner (spec §11, §20 MVP): breakdown, resources and availability, a manual stripboard with deterministic
 * conflict checks, and revisioned call sheets. Nothing is generated automatically; suggestions need review.
 */
export function App() {
  return (
    <ProductApp
      product="Production Planner"
      tagline="Breakdowns, stripboards and call sheets that stay linked to the script."
      views={[
        { id: "stripboard", label: "Stripboard", render: () => <StripboardView /> },
        { id: "breakdown", label: "Breakdown", render: () => <BreakdownView /> },
        { id: "resources", label: "Resources", render: () => <ResourcesView /> },
        { id: "callsheets", label: "Call sheets", render: () => <CallSheetsView /> },
      ]}
      headerRight={() => <Badge tone="accent">manual scheduling</Badge>}
      status={() => <span>Conflicts are checked on every change. Errors never block saving: the plan is yours to fix.</span>}
    />
  );
}
