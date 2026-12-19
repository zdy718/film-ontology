import { useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, Stat, TextArea, TextInput, cx, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";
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
  const c = cmp.data;
  const currencyMismatch = c ? (c.nonComparableReason === "currency_mismatch" || c.a.currency !== c.b.currency) : false;

  return (
    <div>
      <PageHeader title="Scenarios" description="What-if copies of a budget. A scenario never changes the baseline and cannot be approved."
        actions={canEdit && <Button variant="primary" onClick={() => setCreating(true)}>New scenario</Button>} />
      <div className="space-y-6 p-6">
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Budget</th><th className={table.th}>Kind</th><th className={table.th}>Status</th><th className={`${table.th} text-right`}>Total</th><th className={`${table.th} text-right`}>vs baseline</th></tr></thead>
          <tbody>
            {list.map((x) => {
              const sameCur = x.currency === baseline.currency;
              const diff = x.totals.total - baseline.totals.total;
              return (
                <tr key={x.id} className={table.row}>
                  <td className={table.td}><button type="button" className="hover:underline" onClick={() => select(x.id)}>{x.name}</button>{x.id === report.budget.id && <span className="ml-2 text-[11px] text-ink-faint">(open)</span>}</td>
                  <td className={table.td}>{x.kind.toLowerCase()}</td>
                  <td className={table.td}><Badge tone={x.status === "Approved" ? "ok" : "neutral"}>{x.status}</Badge></td>
                  <td className={table.num}>{money(x.totals.total, x.currency)}{!x.totals.complete && <span className="text-warn"> *</span>}</td>
                  <td className={cx(table.num, !sameCur ? "text-warn" : diff > 0 ? "text-danger" : diff < 0 ? "text-ok" : "text-ink-faint")}>
                    {x.id === baseline.id ? "—" : !sameCur ? `${x.currency} ≠ ${baseline.currency}` : `${diff > 0 ? "+" : ""}${money(diff, x.currency)}`}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
        <section>
          <div className="mb-3 flex flex-wrap items-center gap-2">
            <h2 className="section-label mr-2">Compare</h2>
            <Select aria-label="Compare from" className="w-56" value={a} onChange={(e) => setA(e.target.value)}>{list.map((x) => <option key={x.id} value={x.id}>{x.name} ({x.currency})</option>)}</Select>
            <span className="text-ink-faint">→</span>
            <Select aria-label="Compare to" className="w-56" value={b} onChange={(e) => setB(e.target.value)}>{list.map((x) => <option key={x.id} value={x.id}>{x.name} ({x.currency})</option>)}</Select>
          </div>
          <ErrorBanner error={cmp.error} />
          {a === b && <p className="text-[12px] text-ink-faint">Pick two different budgets.</p>}
          {c && (
            <div className="space-y-4">
              <div className="grid gap-3 sm:grid-cols-3">
                <Stat label={`${c.a.name} (${c.a.currency})`} value={money(c.a.totals.total, c.a.currency, { compact: true })} />
                <Stat label={`${c.b.name} (${c.b.currency})`} value={money(c.b.totals.total, c.b.currency, { compact: true })} />
                <Stat
                  label="Difference"
                  value={currencyMismatch || c.totalDelta == null ? "Not comparable" : `${c.totalDelta > 0 ? "+" : ""}${money(c.totalDelta, c.a.currency, { compact: true })}`}
                  tone={currencyMismatch || c.totalDelta == null ? "warn" : c.totalDelta > 0 ? "danger" : "ok"}
                  hint={currencyMismatch ? `currencies differ (${c.a.currency} vs ${c.b.currency})` : c.comparable ? "both complete" : "one side has unknown rates"}
                />
              </div>
              <table className={table.wrap}>
                <thead className={table.head}><tr><th className={table.th}>Line</th><th className={`${table.th} text-right`}>{c.a.name}</th><th className={`${table.th} text-right`}>{c.b.name}</th><th className={`${table.th} text-right`}>Δ</th></tr></thead>
                <tbody>
                  {c.lines.filter((l) => l.change !== "same").map((l, i) => (
                    <tr key={i} className={table.row}>
                      <td className={table.td}><span className="text-ink-faint">{l.accountCode}</span> {l.description} <Badge tone={l.change === "added" ? "ok" : l.change === "removed" ? "danger" : "accent"}>{l.change}</Badge></td>
                      <td className={table.num}>{money(l.estimateA, c.a.currency)}</td>
                      <td className={table.num}>{money(l.estimateB, c.b.currency)}</td>
                      <td className={cx(table.num, currencyMismatch ? "text-warn" : (l.delta ?? 0) > 0 ? "text-danger" : "text-ok")}>
                        {currencyMismatch ? "—" : l.delta == null ? "unknown" : money(l.delta, c.a.currency)}
                      </td>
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

interface ScenarioOverrideDraft { quantity?: string; unitRate?: string; remove?: boolean }

function CreateScenario({ baseId, onClose, onCreated }: { baseId: string; onClose: () => void; onCreated: (id: string) => void }) {
  const { pid } = useProduct();
  const base = useAsync(() => client.budget(pid, baseId), [pid, baseId]);
  const schedules = useAsync(() => client.schedules(pid), [pid]);
  const act = useAction();
  const [name, setName] = useState("Scenario");
  const [contingency, setContingency] = useState<string>("");
  const [schedule, setSchedule] = useState("");
  const [assumptions, setAssumptions] = useState("");
  const [notes, setNotes] = useState("");
  const [overrides, setOverrides] = useState<Record<string, ScenarioOverrideDraft>>({});

  const setOv = (lineId: string, patch: Partial<ScenarioOverrideDraft>) =>
    setOverrides((prev) => ({ ...prev, [lineId]: { ...prev[lineId], ...patch } }));

  return (
    <Drawer title="New scenario" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy || !name.trim()}
      onClick={async () => {
        const o = Object.entries(overrides)
          .filter(([, v]) => v.remove || (v.quantity ?? "") !== "" || (v.unitRate ?? "") !== "")
          .map(([lineId, v]) => ({
            lineId,
            quantity: v.quantity ? Number(v.quantity) : undefined,
            unitRate: v.unitRate ? Number(v.unitRate) : undefined,
            remove: !!v.remove,
          }));
        const r = await act.run(() => client.createScenario(pid, baseId, {
          name: name.trim(),
          notes: notes.trim() || undefined,
          contingencyPercent: contingency === "" ? undefined : Number(contingency),
          scheduleVersionId: schedule || undefined,
          assumptions: assumptions.split("\n").map((s) => s.trim()).filter(Boolean),
          overrides: o,
        }), "Scenario created");
        if (r) onCreated(r.budget.id);
      }}>Create</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Name"><TextInput value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Contingency %" hint="Blank keeps baseline"><TextInput type="number" value={contingency} onChange={(e) => setContingency(e.target.value)} /></Field>
        <Field label="Schedule"><Select value={schedule} onChange={(e) => setSchedule(e.target.value)}><option value="">same as baseline</option>{schedules.data?.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}</Select></Field>
      </div>
      <Field label="Scenario assumptions (one per line)"><TextArea rows={2} value={assumptions} placeholder="e.g. Second camera added for storm scenes" onChange={(e) => setAssumptions(e.target.value)} /></Field>
      <Field label="Notes"><TextInput value={notes} onChange={(e) => setNotes(e.target.value)} /></Field>
      <h3 className="section-label pt-2">Line overrides (qty · rate · drop)</h3>
      <div className="max-h-72 space-y-1.5 overflow-y-auto">
        {base.data?.lines.map((l) => {
          const ov = overrides[l.id] ?? {};
          return (
            <div key={l.id} className={cx("flex items-center gap-1.5 text-[11px]", ov.remove && "opacity-45")}>
              <span className="min-w-0 flex-1 truncate" title={`${l.accountCode} ${l.description}`}>
                <span className="text-ink-faint">{l.accountCode}</span> {l.description}
              </span>
              <TextInput aria-label={`Qty for ${l.description}`} type="number" step="any" disabled={ov.remove} placeholder={String(l.quantity)} className="!h-7 !w-16 !px-1.5 !text-[11px]"
                value={ov.quantity ?? ""} onChange={(e) => setOv(l.id, { quantity: e.target.value })} />
              <TextInput aria-label={`Rate for ${l.description}`} type="number" step="any" disabled={ov.remove} placeholder={l.unitRate != null ? String(l.unitRate) : "rate"} className="!h-7 !w-20 !px-1.5 !text-[11px]"
                value={ov.unitRate ?? ""} onChange={(e) => setOv(l.id, { unitRate: e.target.value })} />
              <label className="flex items-center gap-1 text-[10px] text-ink-faint">
                <input type="checkbox" checked={!!ov.remove} onChange={(e) => setOv(l.id, { remove: e.target.checked })} /> drop
              </label>
            </div>
          );
        })}
      </div>
    </Drawer>
  );
}
