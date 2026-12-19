import { useState } from "react";
import { client, type DeriveResult } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, Meter, PageHeader, Stat, cx, formatTime, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { BudgetPicker, useBudget } from "../App";

export function TopSheetView() {
  const { pid, canEdit } = useProduct();
  const { report } = useBudget();
  const b = report.budget;
  const t = b.totals;
  const act = useAction();
  const schedules = useAsync(() => client.schedules(pid), [pid]);
  const [derive, setDerive] = useState<DeriveResult | null>(null);
  const cur = b.currency;
  const atl = report.departments.filter((d) => d.aboveTheLine);
  const btl = report.departments.filter((d) => !d.aboveTheLine);
  return (
    <div>
      <PageHeader title={b.name}
        description={<>{b.kind === "Scenario" ? "Scenario for comparison" : "Baseline"} · {b.status.toLowerCase()}{b.approvedAt ? ` ${formatTime(b.approvedAt)}` : ""} · contingency {b.contingencyPercent}% · {cur}</>}
        actions={
          <>
            <BudgetPicker />
            <Button size="sm" onClick={() => client.download(client.budgetCsvUrl(pid, b.id), `${b.name}.csv`)}>Export CSV</Button>
            {canEdit && b.kind === "Baseline" && b.status === "Draft" && (
              <Button size="sm" variant="primary" disabled={!t.complete || act.busy} title={t.complete ? "" : "Resolve unknown rates first"}
                onClick={() => act.run(() => client.updateBudget(pid, b.id, { status: "Approved", expectedVersion: b.version }), "Budget approved as baseline")}>Approve</Button>
            )}
          </>
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={act.error} onDismiss={act.clear} />
        {report.warnings.length > 0 && (
          <ul className="space-y-1 border border-warn/40 bg-warn-soft px-4 py-2 text-[12px] text-warn">{report.warnings.map((w) => <li key={w}>⚠ {w}</li>)}</ul>
        )}
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-5">
          <Stat label="Total" value={money(t.total, cur, { compact: true })} hint={t.complete ? "incl. contingency" : `incomplete · ${t.unknownLines} unknown`} tone={t.complete ? undefined : "warn"} />
          <Stat label="Above the line" value={money(t.aboveTheLine, cur, { compact: true })} />
          <Stat label="Below the line" value={money(t.belowTheLine, cur, { compact: true })} />
          <Stat label="Committed" value={money(t.committed, cur, { compact: true })} hint={`actual ${money(t.actual, cur, { compact: true })}`} />
          <Stat label="Forecast at completion" value={money(t.forecast, cur, { compact: true })} tone={t.forecast > t.total ? "danger" : "ok"} hint={t.forecast > t.total ? `${money(t.forecast - t.total, cur, { compact: true })} over` : "within budget"} />
        </div>
        <table className={table.wrap}>
          <thead className={table.head}>
            <tr><th className={table.th}>Department</th><th className={`${table.th} text-right`}>Estimate</th><th className={`${table.th} text-right`}>Committed</th><th className={`${table.th} text-right`}>Actual</th><th className={`${table.th} w-48`}>Spent</th><th className={`${table.th} text-right`}>Forecast</th></tr>
          </thead>
          <tbody>
            <Group title="Above the line" rows={atl} cur={cur} />
            <Group title="Below the line" rows={btl} cur={cur} />
            <tr className="border-t border-line-strong"><td className={table.td}>Subtotal</td><td className={table.num}>{money(t.subtotal, cur)}</td><td className={table.num}>{money(t.committed, cur)}</td><td className={table.num}>{money(t.actual, cur)}</td><td /><td className={table.num}>{money(t.forecast - t.contingency, cur)}</td></tr>
            <tr className="border-t border-line"><td className={table.td}>Contingency ({b.contingencyPercent}%)</td><td className={table.num}>{money(t.contingency, cur)}</td><td colSpan={3} /><td className={table.num}>{money(t.contingency, cur)}</td></tr>
            <tr className="border-t border-line-strong text-ink"><td className={cx(table.td, "font-medium")}>Total{!t.complete && <span className="ml-2 text-warn">(incomplete)</span>}</td><td className={cx(table.num, "font-medium")}>{money(t.total, cur)}</td><td colSpan={3} /><td className={cx(table.num, "font-medium")}>{money(t.forecast, cur)}</td></tr>
          </tbody>
        </table>
        <div className="grid gap-6 lg:grid-cols-2">
          <section>
            <h2 className="section-label mb-2">Assumptions</h2>
            {b.assumptions.length === 0 ? <p className="text-[12px] text-ink-faint">None recorded.</p> : <ul className="list-inside list-disc space-y-1 text-[12px] text-ink-muted">{b.assumptions.map((a) => <li key={a}>{a}</li>)}</ul>}
            {b.notes && <p className="mt-3 text-[12px] text-ink-muted">{b.notes}</p>}
          </section>
          <section>
            <h2 className="section-label mb-2">Schedule link</h2>
            <p className="text-[12px] text-ink-muted">{b.scheduleVersionId ? <>Linked to <span className="text-ink">{schedules.data?.find((s) => s.id === b.scheduleVersionId)?.label ?? "a schedule"}</span>. Day-rate lines tied to a resource can follow its scheduled days.</> : "Not linked to a schedule."}</p>
            {b.scheduleVersionId && (
              <div className="mt-2 flex gap-2">
                <Button size="sm" onClick={async () => setDerive((await act.run(() => client.deriveBudget(pid, b.id, false))) ?? null)}>Preview schedule changes</Button>
                {canEdit && derive && derive.changes.length > 0 && b.status === "Draft" && <Button size="sm" variant="primary" onClick={async () => { await act.run(() => client.deriveBudget(pid, b.id, true), "Quantities updated from schedule"); setDerive(null); }}>Apply {derive.changes.length}</Button>}
              </div>
            )}
            {derive && (
              <ul className="mt-3 space-y-1 text-[12px]">
                {derive.changes.length === 0 && <li className="text-ok">Quantities already match the schedule.</li>}
                {derive.changes.map((c) => <li key={c.lineId}><span className="text-ink-faint">{c.accountCode}</span> {c.description}: {c.oldQuantity} → <span className="text-ink">{c.newQuantity}</span> <span className="text-ink-faint">({c.basis})</span></li>)}
                {derive.notes.map((n) => <li key={n} className="text-warn">{n}</li>)}
              </ul>
            )}
          </section>
        </div>
      </div>
    </div>
  );
}

function Group({ title, rows, cur }: { title: string; rows: ReturnType<typeof useBudget>["report"]["departments"]; cur: string }) {
  if (rows.length === 0) return null;
  return (
    <>
      <tr className="border-t border-line"><td colSpan={6} className="px-3 pb-1 pt-3 text-[11px] uppercase tracking-[0.08em] text-ink-faint">{title}</td></tr>
      {rows.map((d) => (
        <tr key={d.department} className={table.row}>
          <td className={table.td}>{d.department}{d.unknownLines > 0 && <Badge tone="warn">{d.unknownLines} unknown</Badge>}</td>
          <td className={table.num}>{money(d.estimate, cur)}</td>
          <td className={table.num}>{money(d.committed, cur)}</td>
          <td className={table.num}>{money(d.actual, cur)}</td>
          <td className={table.td}><Meter value={d.actual} max={d.estimate} label={`${d.department} spent`} tone={d.actual > d.estimate ? "danger" : d.committed > d.estimate ? "warn" : undefined} /></td>
          <td className={cx(table.num, d.forecast > d.estimate && "text-danger")}>{money(d.forecast, cur)}</td>
        </tr>
      ))}
    </>
  );
}
