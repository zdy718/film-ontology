import { useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, Stat, TextInput, cx, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { useBudget } from "../App";

export function ScenariosView() {
  const { pid, canEdit } = useProduct();
  const { list, report, select } = useBudget();
  const baseline = list.find((b) => b.kind === "Baseline") ?? list[0]!;
  const scenarios = list.filter((b) => b.kind === "Scenario");
  const [a, setA] = useState(baseline.id);
  const [b, setB] = useState(scenarios[0]?.id ?? baseline.id);
  const cmp = useAsync(() => (a !== b ? client.compareBudgets(pid, a, b) : Promise.resolve(null)), [pid, a, b, list.length]);
  const [creating, setCreating] = useState(false);
  const cur = baseline.currency;
  const c = cmp.data;
  return (
    <div>
      <PageHeader title="Scenarios" description="What-if copies of a budget. A scenario never changes the baseline and cannot be approved."
        actions={canEdit && <Button variant="primary" onClick={() => setCreating(true)}>New scenario</Button>} />
      <div className="space-y-6 p-6">
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Budget</th><th className={table.th}>Kind</th><th className={table.th}>Status</th><th className={`${table.th} text-right`}>Total</th><th className={`${table.th} text-right`}>vs baseline</th></tr></thead>
          <tbody>
            {list.map((x) => (
              <tr key={x.id} className={table.row}>
                <td className={table.td}><button className="hover:underline" onClick={() => select(x.id)}>{x.name}</button>{x.id === report.budget.id && <span className="ml-2 text-[11px] text-ink-faint">(open)</span>}</td>
                <td className={table.td}>{x.kind.toLowerCase()}</td>
                <td className={table.td}><Badge tone={x.status === "Approved" ? "ok" : "neutral"}>{x.status}</Badge></td>
                <td className={table.num}>{money(x.totals.total, x.currency)}{!x.totals.complete && <span className="text-warn"> *</span>}</td>
                <td className={cx(table.num, x.totals.total - baseline.totals.total > 0 ? "text-danger" : x.totals.total - baseline.totals.total < 0 ? "text-ok" : "text-ink-faint")}>
                  {x.id === baseline.id ? "—" : `${x.totals.total - baseline.totals.total > 0 ? "+" : ""}${money(x.totals.total - baseline.totals.total, x.currency)}`}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        <section>
          <div className="mb-3 flex flex-wrap items-center gap-2">
            <h2 className="section-label mr-2">Compare</h2>
            <Select aria-label="Compare from" className="w-56" value={a} onChange={(e) => setA(e.target.value)}>{list.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}</Select>
            <span className="text-ink-faint">→</span>
            <Select aria-label="Compare to" className="w-56" value={b} onChange={(e) => setB(e.target.value)}>{list.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}</Select>
          </div>
          <ErrorBanner error={cmp.error} />
          {a === b && <p className="text-[12px] text-ink-faint">Pick two different budgets.</p>}
          {c && (
            <div className="space-y-4">
              <div className="grid gap-3 sm:grid-cols-3">
                <Stat label={c.a.name} value={money(c.a.totals.total, cur, { compact: true })} />
                <Stat label={c.b.name} value={money(c.b.totals.total, cur, { compact: true })} />
                <Stat label="Difference" value={`${c.totalDelta > 0 ? "+" : ""}${money(c.totalDelta, cur, { compact: true })}`} tone={c.totalDelta > 0 ? "danger" : "ok"} hint={c.comparable ? "both complete" : "one side has unknown rates"} />
              </div>
              <table className={table.wrap}>
                <thead className={table.head}><tr><th className={table.th}>Line</th><th className={`${table.th} text-right`}>{c.a.name}</th><th className={`${table.th} text-right`}>{c.b.name}</th><th className={`${table.th} text-right`}>Δ</th></tr></thead>
                <tbody>
                  {c.lines.filter((l) => l.change !== "same").map((l, i) => (
                    <tr key={i} className={table.row}>
                      <td className={table.td}><span className="text-ink-faint">{l.accountCode}</span> {l.description} <Badge tone={l.change === "added" ? "ok" : l.change === "removed" ? "danger" : "accent"}>{l.change}</Badge></td>
                      <td className={table.num}>{money(l.estimateA, cur)}</td>
                      <td className={table.num}>{money(l.estimateB, cur)}</td>
                      <td className={cx(table.num, (l.delta ?? 0) > 0 ? "text-danger" : "text-ok")}>{l.delta == null ? "unknown" : money(l.delta, cur)}</td>
                    </tr>
                  ))}
                  {c.lines.every((l) => l.change === "same") && <tr><td colSpan={4} className="px-3 py-4 text-center text-[12px] text-ink-faint">Lines are identical; any difference comes from contingency.</td></tr>}
                </tbody>
              </table>
            </div>
          )}
        </section>
      </div>
      {creating && <CreateScenario baseId={baseline.id} onClose={() => setCreating(false)} onCreated={(id) => { setCreating(false); setB(id); }} />}
    </div>
  );
}

function CreateScenario({ baseId, onClose, onCreated }: { baseId: string; onClose: () => void; onCreated: (id: string) => void }) {
  const { pid } = useProduct();
  const base = useAsync(() => client.budget(pid, baseId), [pid, baseId]);
  const schedules = useAsync(() => client.schedules(pid), [pid]);
  const act = useAction();
  const [name, setName] = useState("Scenario");
  const [contingency, setContingency] = useState<string>("");
  const [schedule, setSchedule] = useState("");
  const [overrides, setOverrides] = useState<Record<string, string>>({});
  return (
    <Drawer title="New scenario" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy}
      onClick={async () => {
        const o = Object.entries(overrides).filter(([, v]) => v !== "").map(([lineId, v]) => ({ lineId, quantity: Number(v) }));
        const r = await act.run(() => client.createScenario(pid, baseId, { name, contingencyPercent: contingency === "" ? undefined : Number(contingency), scheduleVersionId: schedule || undefined, overrides: o }), "Scenario created");
        if (r) onCreated(r.budget.id);
      }}>Create</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Name"><TextInput value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Contingency %" hint="Blank keeps the baseline's"><TextInput type="number" value={contingency} onChange={(e) => setContingency(e.target.value)} /></Field>
        <Field label="Schedule"><Select value={schedule} onChange={(e) => setSchedule(e.target.value)}><option value="">same as baseline</option>{schedules.data?.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}</Select></Field>
      </div>
      <h3 className="section-label pt-2">Quantity overrides</h3>
      <div className="max-h-80 space-y-1 overflow-y-auto">
        {base.data?.lines.map((l) => (
          <label key={l.id} className="flex items-center gap-2 text-[12px]">
            <span className="flex-1 truncate"><span className="text-ink-faint">{l.accountCode}</span> {l.description} <span className="text-ink-faint">({l.quantity} {l.unit})</span></span>
            <TextInput aria-label={`New quantity for ${l.description}`} type="number" step="any" className="h-7 w-20 text-xs" value={overrides[l.id] ?? ""} onChange={(e) => setOverrides({ ...overrides, [l.id]: e.target.value })} />
          </label>
        ))}
      </div>
    </Drawer>
  );
}
