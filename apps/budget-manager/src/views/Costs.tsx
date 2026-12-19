import { useState } from "react";
import { client, downloadCsv, type CostEntry, type CostInput } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, Stat, TextInput, Tabs, formatDate, money, table, useAction, useProduct } from "@filmos/design-system";
import { BudgetPicker, useBudget } from "../App";

export function CostsView() {
  const { pid, canEdit } = useProduct();
  const { report } = useBudget();
  const [kind, setKind] = useState<"all" | "Commitment" | "Actual">("all");
  const [editing, setEditing] = useState<CostEntry | "new" | null>(null);
  const act = useAction();
  const cur = report.budget.currency;
  const rows = report.costs.filter((c) => kind === "all" || c.kind === kind);
  const isScenario = report.budget.kind === "Scenario";
  const live = report.costs.filter((c) => c.status !== "Void");
  return (
    <div>
      <PageHeader title="Cost report" description="Commitments (purchase orders, deal memos) and actuals (invoices, payroll) recorded against budget lines."
        actions={
          <>
            <BudgetPicker />
            {rows.length > 0 && (
              <Button size="sm" onClick={() => downloadCsv(`${report.budget.name}-costs.csv`, [
                ["Date", "Kind", "Vendor", "Description", "Account", "Line", "Reference", `Amount (${cur})`, "Status"],
                ...rows.map((c) => [c.date, c.kind, c.vendor, c.description, c.accountCode, c.lineDescription, c.reference, c.amount, c.status]),
              ])}>Export CSV</Button>
            )}
            {canEdit && !isScenario && <Button variant="primary" onClick={() => setEditing("new")}>Record cost</Button>}
          </>
        } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={act.error} onDismiss={act.clear} />
        {isScenario && <p className="text-[12px] text-ink-muted">Scenarios do not carry costs. Switch to the baseline to record commitments and actuals.</p>}
        <div className="grid gap-3 sm:grid-cols-4">
          <Stat label="Committed" value={money(report.budget.totals.committed, cur, { compact: true })} />
          <Stat label="Actual" value={money(report.budget.totals.actual, cur, { compact: true })} />
          <Stat label="Pending approval" value={live.filter((c) => c.status === "Pending").length} />
          <Stat label="Entries" value={live.length} hint={`${report.costs.length - live.length} void`} />
        </div>
        <Tabs label="Kind" value={kind} onChange={setKind} options={[{ id: "all", label: "all" }, { id: "Commitment", label: "commitments" }, { id: "Actual", label: "actuals" }]} />
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Date</th><th className={table.th}>Kind</th><th className={table.th}>Vendor</th><th className={table.th}>Line</th><th className={table.th}>Ref</th><th className={`${table.th} text-right`}>Amount</th><th className={table.th}>Status</th><th className={table.th} /></tr></thead>
          <tbody>
            {rows.map((c) => (
              <tr key={c.id} className={table.row}>
                <td className={table.td}>{formatDate(c.date)}</td>
                <td className={table.td}>{c.kind.toLowerCase()}</td>
                <td className={table.td}>{c.vendor}{c.description && <span className="block text-[11px] text-ink-faint">{c.description}</span>}</td>
                <td className={table.td}><span className="text-ink-faint">{c.accountCode}</span> {c.lineDescription}</td>
                <td className={table.td}>{c.reference ?? "—"}</td>
                <td className={`${table.num} ${c.status === "Void" ? "line-through text-ink-faint" : ""}`}>{money(c.amount, cur)}</td>
                <td className={table.td}>
                  {canEdit ? (
                    <select aria-label="Cost status" className="bg-transparent text-[12px]" value={c.status} onChange={(e) => act.run(() => client.updateCost(pid, report.budget.id, c.id, { status: e.target.value as CostEntry["status"], expectedVersion: c.version }), "Status updated")}>
                      {["Pending", "Approved", "Paid", "Void"].map((s) => <option key={s}>{s}</option>)}
                    </select>
                  ) : <Badge>{c.status}</Badge>}
                </td>
                <td className={table.td}>
                  {canEdit && <button type="button" className="text-xs underline underline-offset-4 hover:text-ink" onClick={() => setEditing(c)}>edit</button>}
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={8} className="px-3 py-6 text-center text-[12px] text-ink-faint">No entries.</td></tr>}
          </tbody>
        </table>
      </div>
      {editing && <CostDrawer entry={editing === "new" ? null : editing} onClose={() => setEditing(null)} />}
    </div>
  );
}

function CostDrawer({ entry, onClose }: { entry: CostEntry | null; onClose: () => void }) {
  const { pid } = useProduct();
  const { report } = useBudget();
  const act = useAction();
  const [f, setF] = useState<CostInput>(() => entry
    ? { budgetLineId: entry.budgetLineId, kind: entry.kind, vendor: entry.vendor, description: entry.description ?? "", amount: entry.amount, date: entry.date, status: entry.status, reference: entry.reference ?? "" }
    : { kind: "Commitment", status: "Pending", date: new Date().toISOString().slice(0, 10), budgetLineId: report.lines[0]?.id });
  const set = (k: keyof CostInput) => (e: { target: { value: string } }) => setF({ ...f, [k]: k === "amount" ? (e.target.value === "" ? undefined : Number(e.target.value)) : e.target.value });
  return (
    <Drawer title={entry ? `Edit cost · ${entry.vendor}` : "Record cost"} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={act.busy || !f.vendor?.trim() || f.amount == null}
      onClick={async () => {
        const r = await act.run(() => entry
          ? client.updateCost(pid, report.budget.id, entry.id, { ...f, expectedVersion: entry.version })
          : client.addCost(pid, report.budget.id, f), entry ? "Cost updated" : "Cost recorded");
        if (r) onClose();
      }}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Kind"><Select value={f.kind} onChange={set("kind")}><option value="Commitment">Commitment (PO, deal memo)</option><option value="Actual">Actual (invoice, payroll)</option></Select></Field>
      {!entry && (
        <Field label="Budget line"><Select value={f.budgetLineId} onChange={set("budgetLineId")}>{report.lines.map((l) => <option key={l.id} value={l.id}>{l.accountCode} · {l.description}</option>)}</Select></Field>
      )}
      <Field label="Vendor"><TextInput value={f.vendor ?? ""} onChange={set("vendor")} /></Field>
      <Field label="Description"><TextInput value={f.description ?? ""} onChange={set("description")} /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label={`Amount (${report.budget.currency})`}><TextInput type="number" step="0.01" min={0} value={f.amount ?? ""} onChange={set("amount")} /></Field>
        <Field label="Date"><TextInput type="date" value={f.date ?? ""} onChange={set("date")} /></Field>
      </div>
      <Field label="Status"><Select value={f.status} onChange={set("status")}>{["Pending", "Approved", "Paid", "Void"].map((s) => <option key={s}>{s}</option>)}</Select></Field>
      <Field label="Reference"><TextInput value={f.reference ?? ""} placeholder="PO-0001" onChange={set("reference")} /></Field>
    </Drawer>
  );
}
