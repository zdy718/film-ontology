import { createContext, useContext, useState } from "react";
import { client, type BudgetReport, type BudgetSummary } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, ProductApp, Select, TextInput, useAction, useAsync, useProduct } from "@filmos/design-system";
import { TopSheetView } from "./views/TopSheet";
import { LinesView } from "./views/Lines";
import { CostsView } from "./views/Costs";
import { ScenariosView } from "./views/Scenarios";

/**
 * Budget Manager (spec §12, §21): planning estimates with visible arithmetic, commitments and actuals, scenarios and
 * schedule-derived quantities. It is not an accounting ledger, and unknown rates are never treated as zero.
 */
export function App() {
  return (
    <ProductApp
      product="Budget Manager"
      tagline="Estimates you can trace, scenarios that never overwrite the baseline."
      views={[
        { id: "topsheet", label: "Top sheet", render: () => <WithBudget>{() => <TopSheetView />}</WithBudget> },
        { id: "lines", label: "Detail", render: () => <WithBudget>{() => <LinesView />}</WithBudget> },
        { id: "costs", label: "Cost report", render: () => <WithBudget>{() => <CostsView />}</WithBudget> },
        { id: "scenarios", label: "Scenarios", render: () => <WithBudget>{() => <ScenariosView />}</WithBudget> },
      ]}
      headerRight={() => <Badge tone="accent">planning, not accounting</Badge>}
      status={() => <span>line estimate = quantity × rate × (1 + fringe) + adjustments · total = subtotal + contingency</span>}
    />
  );
}

interface BudgetState { list: BudgetSummary[]; report: BudgetReport; reload: () => void; select: (id: string) => void }
const BudgetCtx = createContext<BudgetState | null>(null);
export const useBudget = () => {
  const c = useContext(BudgetCtx);
  if (!c) throw new Error("budget context missing");
  return c;
};

const KEY = "filmos.budget.selected";

function WithBudget({ children }: { children: () => React.ReactNode }) {
  const { pid, revision, canEdit } = useProduct();
  const [selected, setSelected] = useState<string | null>(() => localStorage.getItem(`${KEY}.${pid}`));
  const list = useAsync(() => client.budgets(pid), [pid, revision]);
  const id = list.data?.some((b) => b.id === selected) ? selected : list.data?.find((b) => b.kind === "Baseline")?.id ?? list.data?.[0]?.id;
  const report = useAsync(() => (id ? client.budget(pid, id) : Promise.resolve(null)), [pid, id, revision]);
  const [creating, setCreating] = useState(false);
  const select = (b: string) => { localStorage.setItem(`${KEY}.${pid}`, b); setSelected(b); };
  if (list.error) return <div className="p-6"><ErrorBanner error={list.error} /></div>;
  if (list.data?.length === 0)
    return (
      <div>
        <PageHeader title="Budget" />
        <div className="p-6"><EmptyState title="No budget yet">{canEdit && <Button variant="primary" className="mt-3" onClick={() => setCreating(true)}>Create a budget</Button>}</EmptyState></div>
        {creating && <CreateBudget onClose={() => setCreating(false)} onCreated={(b) => { setCreating(false); select(b); }} />}
      </div>
    );
  if (!report.data || !list.data) return <p className="p-6 text-sm text-ink-muted">{report.error ? <ErrorBanner error={report.error} /> : "Loading…"}</p>;
  return (
    <BudgetCtx.Provider value={{ list: list.data, report: report.data, reload: report.reload, select }}>
      {children()}
    </BudgetCtx.Provider>
  );
}

export function BudgetPicker() {
  const { list, report, select } = useBudget();
  return (
    <Select aria-label="Budget" className="w-64" value={report.budget.id} onChange={(e) => select(e.target.value)}>
      {list.map((b) => <option key={b.id} value={b.id}>{b.kind === "Scenario" ? "↳ " : ""}{b.name} · {b.status.toLowerCase()}</option>)}
    </Select>
  );
}

export function CreateBudget({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const { pid } = useProduct();
  const schedules = useAsync(() => client.schedules(pid), [pid]);
  const act = useAction();
  const [name, setName] = useState("Production budget");
  const [currency, setCurrency] = useState("USD");
  const [contingency, setContingency] = useState(10);
  const [schedule, setSchedule] = useState("");
  return (
    <Drawer title="New budget" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy}
      onClick={async () => { const r = await act.run(() => client.createBudget(pid, { name, currency, contingencyPercent: contingency, scheduleVersionId: schedule || undefined }), "Budget created"); if (r) onCreated(r.budget.id); }}>Create</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Name"><TextInput value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Currency"><TextInput value={currency} maxLength={3} onChange={(e) => setCurrency(e.target.value.toUpperCase())} /></Field>
        <Field label="Contingency %"><TextInput type="number" value={contingency} onChange={(e) => setContingency(Number(e.target.value))} /></Field>
      </div>
      <Field label="Schedule" hint="Optional. Lets day-based lines follow the schedule."><Select value={schedule} onChange={(e) => setSchedule(e.target.value)}><option value="">—</option>{schedules.data?.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}</Select></Field>
    </Drawer>
  );
}
