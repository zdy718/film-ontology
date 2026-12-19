import { useState } from "react";
import { client, type DeliverableStatus, type RightsStatus } from "@filmos/ontology-sdk";
import { Badge, ErrorBanner, PageHeader, Tabs, cx, formatDate, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";

export function DeliveryView() {
  const [tab, setTab] = useState<"deliverables" | "rights">("deliverables");
  return (
    <div>
      <PageHeader title="Delivery" description="Deliverable manifests and the rights evidence behind them." />
      <div className="space-y-4 p-6">
        <Tabs label="Section" value={tab} onChange={setTab} options={[{ id: "deliverables", label: "deliverables" }, { id: "rights", label: "rights & clearances" }]} />
        {tab === "deliverables" ? <Deliverables /> : <Rights />}
      </div>
    </div>
  );
}

const DSTATUS: DeliverableStatus[] = ["Planned", "InProgress", "Delivered", "Accepted", "Rejected"];

function Deliverables() {
  const { pid, revision, canEdit } = useProduct();
  const data = useAsync(() => client.deliverables(pid), [pid, revision]);
  const act = useAction();
  return (
    <>
      <ErrorBanner error={data.error ?? act.error} onDismiss={act.clear} />
      <table className={table.wrap}>
        <thead className={table.head}><tr><th className={table.th}>Deliverable</th><th className={table.th}>Format</th><th className={table.th}>Audio</th><th className={table.th}>Destination</th><th className={table.th}>Due</th><th className={table.th}>Status</th></tr></thead>
        <tbody>
          {data.data?.map((d) => (
            <tr key={d.id} className={table.row}>
              <td className={table.td}>{d.name}{d.versionLabel && <span className="text-ink-faint"> · {d.versionLabel}</span>}{d.notes && <span className="block text-[11px] text-ink-faint">{d.notes}</span>}</td>
              <td className={table.td}>{d.format}{d.resolution && <span className="block text-[11px] text-ink-faint">{d.resolution}</span>}</td>
              <td className={table.td}>{d.audioConfig ?? "—"}{d.language && <span className="block text-[11px] text-ink-faint">{d.language}</span>}</td>
              <td className={table.td}>{d.destination ?? "—"}</td>
              <td className={table.td}>{formatDate(d.dueDate)}</td>
              <td className={table.td}>
                {canEdit ? (
                  <select aria-label={`Status of ${d.name}`} className="bg-transparent text-[12px]" value={d.status} onChange={(e) => act.run(() => client.updateDeliverable(pid, d.id, { status: e.target.value as DeliverableStatus, expectedVersion: d.version }), "Deliverable updated")}>
                    {DSTATUS.map((s) => <option key={s} value={s}>{s === "InProgress" ? "in progress" : s.toLowerCase()}</option>)}
                  </select>
                ) : <Badge>{d.status}</Badge>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  );
}

function Rights() {
  const { pid, revision, canEdit } = useProduct();
  const data = useAsync(() => client.rights(pid), [pid, revision]);
  const act = useAction();
  return (
    <>
      <p className="border border-line px-4 py-2 text-[12px] text-ink-muted">These records track evidence of permission. They are not legal advice and do not confirm that material is cleared for use.</p>
      <ErrorBanner error={data.error ?? act.error} onDismiss={act.clear} />
      <table className={table.wrap}>
        <thead className={table.head}><tr><th className={table.th}>Item</th><th className={table.th}>Licensor</th><th className={table.th}>Territory / media</th><th className={table.th}>Term</th><th className={`${table.th} text-right`}>Fee</th><th className={table.th}>Status</th></tr></thead>
        <tbody>
          {data.data?.map((r) => (
            <tr key={r.id} className={table.row}>
              <td className={table.td}>{r.item}<span className="block text-[11px] text-ink-faint">{r.kind}</span>{r.alert && <span className={cx("block text-[11px]", r.status === "Denied" ? "text-danger" : "text-warn")}>⚠ {r.alert}</span>}</td>
              <td className={table.td}>{r.licensor ?? "—"}</td>
              <td className={table.td}>{r.territory ?? "—"}<span className="block text-[11px] text-ink-faint">{r.media}</span></td>
              <td className={table.td}>{r.termStart ? `${formatDate(r.termStart)} – ${r.termEnd ? formatDate(r.termEnd) : "perpetual"}` : "—"}</td>
              <td className={table.num}>{r.fee != null ? money(r.fee) : "—"}</td>
              <td className={table.td}>
                {canEdit ? (
                  <select aria-label={`Status of ${r.item}`} className="bg-transparent text-[12px]" value={r.status} onChange={(e) => act.run(() => client.updateRights(pid, r.id, { status: e.target.value as RightsStatus, expectedVersion: r.version }), "Rights record updated")}>
                    {(["Requested", "Negotiating", "Cleared", "Denied", "Expired"] as RightsStatus[]).map((s) => <option key={s}>{s}</option>)}
                  </select>
                ) : <Badge tone={r.status === "Cleared" ? "ok" : "warn"}>{r.status}</Badge>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  );
}
