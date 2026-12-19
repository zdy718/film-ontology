import { useState } from "react";
import { client, type BudgetLine, type BudgetLineInput } from "@filmos/ontology-sdk";
import { Button, Drawer, ErrorBanner, Field, PageHeader, Select, TextArea, TextInput, cx, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { BudgetPicker, useBudget } from "../App";

export function LinesView() {
  const { canEdit } = useProduct();
  const { report } = useBudget();
  const [editing, setEditing] = useState<BudgetLine | "new" | null>(null);
  const [q, setQ] = useState("");
  const cur = report.budget.currency;
  const editable = canEdit && report.budget.status === "Draft";
  const lines = report.lines.filter((l) => !q || `${l.accountCode} ${l.description} ${l.department} ${l.resourceName ?? ""}`.toLowerCase().includes(q.toLowerCase()));
  const depts = [...new Set(lines.map((l) => l.department))];
  return (
    <div>
      <PageHeader title="Budget detail" description="Every line shows its arithmetic. A line without a rate is unknown, and the total says so."
        actions={<><BudgetPicker /><TextInput aria-label="Filter lines" placeholder="filter…" className="w-48" value={q} onChange={(e) => setQ(e.target.value)} />{editable && <Button variant="primary" onClick={() => setEditing("new")}>Add line</Button>}</>} />
      <div className="p-6">
        {!editable && canEdit && <p className="mb-3 text-[12px] text-ink-muted">This budget is {report.budget.status.toLowerCase()}. Create a scenario to explore changes.</p>}
        <table className={table.wrap}>
          <thead className={table.head}>
            <tr><th className={table.th}>Acct</th><th className={table.th}>Description</th><th className={`${table.th} text-right`}>Qty</th><th className={table.th}>Unit</th><th className={`${table.th} text-right`}>Rate</th><th className={`${table.th} text-right`}>Fringe</th><th className={`${table.th} text-right`}>Estimate</th><th className={`${table.th} text-right`}>Actual</th><th className={`${table.th} text-right`}>Variance</th></tr>
          </thead>
          <tbody>
            {depts.map((d) => {
              const rows = lines.filter((l) => l.department === d);
              return [
                <tr key={`h-${d}`} className="border-t border-line-strong"><td colSpan={9} className="px-3 pb-1 pt-3 text-[11px] uppercase tracking-[0.08em] text-ink-faint">{d}</td></tr>,
                ...rows.map((l) => (
                  <tr key={l.id} className={cx(table.row, editable && "cursor-pointer")} onClick={() => editable && setEditing(l)}>
                    <td className={cx(table.td, "tabular-nums text-ink-faint")}>{l.accountCode}</td>
                    <td className={table.td}>{l.description}{l.resourceName && <span className="block text-[11px] text-ink-faint">↔ {l.resourceName}</span>}{l.source && <span className="block text-[11px] text-ink-faint">source: {l.source}</span>}</td>
                    <td className={table.num}>{l.quantity}</td>
                    <td className={table.td}>{l.unit}</td>
                    <td className={cx(table.num, l.unitRate == null && "text-warn")}>{l.unitRate == null ? "unknown" : money(l.unitRate, cur)}</td>
                    <td className={table.num}>{l.fringePercent ? `${l.fringePercent}%` : "—"}</td>
                    <td className={cx(table.num, l.estimate == null && "text-warn")}>{money(l.estimate, cur)}</td>
                    <td className={table.num}>{l.actual ? money(l.actual, cur) : "—"}</td>
                    <td className={cx(table.num, (l.variance ?? 0) > 0 ? "text-danger" : "text-ink-muted")}>{l.variance == null ? "—" : l.actual ? money(l.variance, cur) : "—"}</td>
                  </tr>
                )),
              ];
            })}
          </tbody>
        </table>
      </div>
      {editing && <LineDrawer line={editing === "new" ? null : editing} onClose={() => setEditing(null)} />}
    </div>
  );
}

function LineDrawer({ line, onClose }: { line: BudgetLine | null; onClose: () => void }) {
  const { pid } = useProduct();
  const { report } = useBudget();
  const resources = useAsync(() => client.resources(pid), [pid]);
  const act = useAction();
  const [f, setF] = useState<BudgetLineInput & { rateText: string }>(() => line
    ? { accountCode: line.accountCode, department: line.department, description: line.description, quantity: line.quantity, unit: line.unit, rateText: line.unitRate?.toString() ?? "", fringePercent: line.fringePercent, adjustments: line.adjustments, source: line.source ?? "", notes: line.notes ?? "", aboveTheLine: line.aboveTheLine, resourceId: line.resourceId ?? undefined }
    : { accountCode: "", department: report.departments[0]?.department ?? "", description: "", quantity: 1, unit: "day", rateText: "", fringePercent: 0, adjustments: 0, aboveTheLine: false });
  const rate = f.rateText.trim() === "" ? null : Number(f.rateText);
  const preview = rate == null ? null : Math.round(((f.quantity ?? 0) * rate * (1 + (f.fringePercent ?? 0) / 100) + (f.adjustments ?? 0)) * 100) / 100;
  const save = async () => {
    const { rateText: _r, ...rest } = f;
    const body: BudgetLineInput = { ...rest, quantity: Number(f.quantity), fringePercent: Number(f.fringePercent), adjustments: Number(f.adjustments), resourceId: f.resourceId || undefined, ...(rate == null ? { clearRate: true } : { unitRate: rate }) };
    const r = await act.run(() => line ? client.updateBudgetLine(pid, report.budget.id, line.id, { ...body, expectedVersion: line.version }) : client.addBudgetLine(pid, report.budget.id, body), "Line saved");
    if (r) onClose();
  };
  const num = (k: keyof BudgetLineInput) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value === "" ? 0 : Number(e.target.value) });
  const txt = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  return (
    <Drawer title={line ? `${line.accountCode} ${line.description}` : "New budget line"} onClose={onClose}
      footer={<>{line && <Button variant="ghost" className="mr-auto text-danger" onClick={async () => { const r = await act.run(() => client.deleteBudgetLine(pid, report.budget.id, line.id), "Line deleted"); if (r) onClose(); }}>Delete</Button>}<Button onClick={onClose}>Cancel</Button><Button variant="primary" onClick={save} disabled={act.busy}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <div className="grid grid-cols-[6rem_1fr] gap-3">
        <Field label="Account"><TextInput value={f.accountCode} onChange={txt("accountCode")} /></Field>
        <Field label="Department"><TextInput list="depts" value={f.department} onChange={txt("department")} /></Field>
      </div>
      <datalist id="depts">{report.departments.map((d) => <option key={d.department} value={d.department} />)}</datalist>
      <Field label="Description"><TextInput value={f.description} onChange={txt("description")} /></Field>
      <div className="grid grid-cols-3 gap-3">
        <Field label="Quantity"><TextInput type="number" step="any" value={f.quantity} onChange={num("quantity")} /></Field>
        <Field label="Unit"><TextInput value={f.unit} onChange={txt("unit")} /></Field>
        <Field label="Rate" hint="Blank = unknown"><TextInput type="number" step="any" value={f.rateText} onChange={txt("rateText")} /></Field>
      </div>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Fringe %"><TextInput type="number" step="any" value={f.fringePercent} onChange={num("fringePercent")} /></Field>
        <Field label="Adjustments"><TextInput type="number" step="any" value={f.adjustments} onChange={num("adjustments")} /></Field>
      </div>
      <p className="border border-line px-3 py-2 text-[12px] text-ink-muted">
        {rate == null ? <span className="text-warn">Estimate unknown until a rate is set.</span> : <>{f.quantity} × {money(rate, report.budget.currency)} × {(1 + (f.fringePercent ?? 0) / 100).toFixed(2)}{f.adjustments ? ` + ${money(f.adjustments, report.budget.currency)}` : ""} = <span className="text-ink">{money(preview, report.budget.currency)}</span></>}
      </p>
      <Field label="Linked resource" hint="Day-rate lines can follow this resource's scheduled days.">
        <Select value={f.resourceId ?? ""} onChange={txt("resourceId")}><option value="">—</option>{resources.data?.map((r) => <option key={r.id} value={r.id}>{r.name} · {r.category}</option>)}</Select>
      </Field>
      <Field label="Source"><TextInput value={f.source} placeholder="quote, rate card, guild minimum…" onChange={txt("source")} /></Field>
      <label className="flex items-center gap-2 text-[13px]"><input type="checkbox" checked={!!f.aboveTheLine} onChange={(e) => setF({ ...f, aboveTheLine: e.target.checked })} /> Above the line</label>
      <Field label="Notes"><TextArea value={f.notes} onChange={txt("notes")} /></Field>
    </Drawer>
  );
}
