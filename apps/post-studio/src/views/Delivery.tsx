import { useState } from "react";
import { client, downloadCsv, downloadJson, type Deliverable, type DeliverableStatus, type RightsRecord, type RightsStatus } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, Tabs, TextArea, TextInput, cx, formatDate, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";

const DSTATUS: DeliverableStatus[] = ["Planned", "InProgress", "Delivered", "Accepted", "Rejected"];
const RSTATUS: RightsStatus[] = ["Requested", "Negotiating", "Cleared", "Denied", "Expired"];
const RIGHTS_KINDS = ["Music", "Stock footage", "Archival", "Location release", "Talent likeness", "Artwork / props", "Trademark / brand", "Other"];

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

function Deliverables() {
  const { pid, revision, canEdit } = useProduct();
  const data = useAsync(() => client.deliverables(pid), [pid, revision]);
  const media = useAsync(() => client.mediaAssets(pid), [pid, revision]);
  const act = useAction();
  const [editing, setEditing] = useState<Deliverable | "new" | null>(null);
  const assetName = (id: string | null) => media.data?.find((m) => m.id === id)?.name;

  const exportCsv = () => {
    const rows = (data.data ?? []).map((d) => [
      d.name, d.versionLabel ?? "", d.format, d.resolution ?? "", d.audioConfig ?? "", d.language ?? "",
      d.destination ?? "", d.dueDate ?? "", d.status, d.checksum ?? "", assetName(d.assetId) ?? "", d.approvedBy ?? "", d.notes ?? "",
    ]);
    downloadCsv("deliverables.csv", [["Name", "Version", "Format", "Resolution", "Audio", "Language", "Destination", "Due", "Status", "Checksum", "Asset", "Approved By", "Notes"], ...rows]);
  };

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-[12px] text-ink-muted">{data.data?.length ?? 0} deliverable{(data.data?.length ?? 0) === 1 ? "" : "s"} tracked.</p>
        <div className="flex gap-2">
          <Button size="sm" onClick={exportCsv} disabled={!data.data?.length}>Export CSV</Button>
          {canEdit && <Button size="sm" variant="primary" onClick={() => setEditing("new")}>New deliverable</Button>}
        </div>
      </div>
      <ErrorBanner error={data.error ?? act.error} onDismiss={act.clear} />
      <table className={table.wrap}>
        <thead className={table.head}>
          <tr>
            <th className={table.th}>Deliverable</th>
            <th className={table.th}>Format</th>
            <th className={table.th}>Audio</th>
            <th className={table.th}>Destination</th>
            <th className={table.th}>Due</th>
            <th className={table.th}>Status</th>
            {canEdit && <th className={table.th}><span className="sr-only">Actions</span></th>}
          </tr>
        </thead>
        <tbody>
          {data.data?.map((d) => (
            <tr key={d.id} className={table.row}>
              <td className={table.td}>
                {d.name}{d.versionLabel && <span className="text-ink-faint"> · {d.versionLabel}</span>}
                {assetName(d.assetId) && <span className="block text-[11px] text-ink-muted">asset: {assetName(d.assetId)}</span>}
                {d.checksum && <span className="block font-mono text-[11px] text-ink-faint">{d.checksum}</span>}
                {d.notes && <span className="block text-[11px] text-ink-faint">{d.notes}</span>}
              </td>
              <td className={table.td}>{d.format}{d.resolution && <span className="block text-[11px] text-ink-faint">{d.resolution}</span>}</td>
              <td className={table.td}>{d.audioConfig ?? "—"}{d.language && <span className="block text-[11px] text-ink-faint">{d.language}</span>}</td>
              <td className={table.td}>{d.destination ?? "—"}{d.approvedBy && <span className="block text-[11px] text-ink-faint">approved by {d.approvedBy}</span>}</td>
              <td className={table.td}>{formatDate(d.dueDate)}</td>
              <td className={table.td}>
                {canEdit ? (
                  <select aria-label={`Status of ${d.name}`} className="bg-transparent text-[12px]" value={d.status} onChange={(e) => act.run(() => client.updateDeliverable(pid, d.id, { status: e.target.value as DeliverableStatus, expectedVersion: d.version }), "Deliverable updated")}>
                    {DSTATUS.map((s) => <option key={s} value={s}>{s === "InProgress" ? "in progress" : s.toLowerCase()}</option>)}
                  </select>
                ) : <Badge>{d.status}</Badge>}
              </td>
              {canEdit && (
                <td className={`${table.td} text-right`}>
                  <Button size="sm" variant="ghost" onClick={() => setEditing(d)}>Edit</Button>
                </td>
              )}
            </tr>
          ))}
          {data.data?.length === 0 && (
            <tr><td colSpan={canEdit ? 7 : 6} className="px-4 py-6 text-center text-[12px] text-ink-faint">No deliverables yet.</td></tr>
          )}
        </tbody>
      </table>
      {editing && <DeliverableDrawer item={editing === "new" ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

function DeliverableDrawer({ item, onClose }: { item: Deliverable | null; onClose: () => void }) {
  const { pid } = useProduct();
  const media = useAsync(() => client.mediaAssets(pid), [pid]);
  const act = useAction();
  const [f, setF] = useState({
    name: item?.name ?? "",
    format: item?.format ?? "",
    resolution: item?.resolution ?? "",
    audioConfig: item?.audioConfig ?? "",
    language: item?.language ?? "",
    versionLabel: item?.versionLabel ?? "",
    destination: item?.destination ?? "",
    status: (item?.status ?? "Planned") as DeliverableStatus,
    checksum: item?.checksum ?? "",
    assetId: item?.assetId ?? "",
    dueDate: item?.dueDate ?? "",
    approvedBy: item?.approvedBy ?? "",
    notes: item?.notes ?? "",
  });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const save = async () => {
    const body = {
      name: f.name.trim(),
      format: f.format.trim(),
      resolution: f.resolution || undefined,
      audioConfig: f.audioConfig || undefined,
      language: f.language || undefined,
      versionLabel: f.versionLabel || undefined,
      destination: f.destination || undefined,
      status: f.status,
      checksum: f.checksum || undefined,
      assetId: f.assetId || undefined,
      dueDate: f.dueDate || undefined,
      approvedBy: f.approvedBy || undefined,
      notes: f.notes || undefined,
    };
    const r = await act.run(
      () => item
        ? client.updateDeliverable(pid, item.id, { ...body, expectedVersion: item.version })
        : client.addDeliverable(pid, body),
      item ? "Deliverable updated" : "Deliverable created",
    );
    if (r) onClose();
  };

  return (
    <Drawer title={item ? `Edit ${item.name}` : "New deliverable"} onClose={onClose} footer={
      <>
        <Button onClick={onClose}>Cancel</Button>
        <Button variant="primary" disabled={act.busy || !f.name.trim() || !f.format.trim()} onClick={save}>Save</Button>
      </>
    }>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Name"><TextInput value={f.name} onChange={set("name")} placeholder="e.g. Festival DCP 4K" /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Format"><TextInput value={f.format} onChange={set("format")} placeholder="e.g. 4K SMPTE DCP / ProRes 4444" /></Field>
        <Field label="Version label"><TextInput value={f.versionLabel} onChange={set("versionLabel")} placeholder="e.g. v2.1" /></Field>
        <Field label="Resolution"><TextInput value={f.resolution} onChange={set("resolution")} placeholder="4096x2160" /></Field>
        <Field label="Audio config"><TextInput value={f.audioConfig} onChange={set("audioConfig")} placeholder="5.1 + 2.0 LtRt" /></Field>
        <Field label="Language"><TextInput value={f.language} onChange={set("language")} placeholder="en-US" /></Field>
        <Field label="Status">
          <Select value={f.status} onChange={(e) => setF({ ...f, status: e.target.value as DeliverableStatus })}>
            {DSTATUS.map((s) => <option key={s} value={s}>{s === "InProgress" ? "in progress" : s.toLowerCase()}</option>)}
          </Select>
        </Field>
        <Field label="Destination"><TextInput value={f.destination} onChange={set("destination")} placeholder="e.g. Sundance Tech Ops" /></Field>
        <Field label="Due date"><TextInput type="date" value={f.dueDate} onChange={set("dueDate")} /></Field>
      </div>
      <Field label="Linked master / media asset">
        <Select value={f.assetId} onChange={set("assetId")}>
          <option value="">— none —</option>
          {(media.data ?? []).map((m) => <option key={m.id} value={m.id}>{m.name} ({m.kind})</option>)}
        </Select>
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Checksum"><TextInput className="font-mono" value={f.checksum} onChange={set("checksum")} placeholder="sha256:…" /></Field>
        <Field label="Approved by"><TextInput value={f.approvedBy} onChange={set("approvedBy")} placeholder="Producer / QC lab" /></Field>
      </div>
      <Field label="Notes"><TextArea value={f.notes} onChange={set("notes")} /></Field>
    </Drawer>
  );
}

function Rights() {
  const { pid, revision, canEdit } = useProduct();
  const data = useAsync(() => client.rights(pid), [pid, revision]);
  const act = useAction();
  const [editing, setEditing] = useState<RightsRecord | "new" | null>(null);

  const exportCsv = () => {
    const rows = (data.data ?? []).map((r) => [
      r.item, r.kind, r.licensor ?? "", r.territory ?? "", r.media ?? "", r.termStart ?? "", r.termEnd ?? "",
      r.status, r.fee ?? "", r.evidenceUri ?? "", r.alert ?? "", r.notes ?? "",
    ]);
    downloadCsv("rights-clearances.csv", [["Item", "Kind", "Licensor", "Territory", "Media", "Term Start", "Term End", "Status", "Fee", "Evidence URI", "Alert", "Notes"], ...rows]);
  };

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="border border-line px-3 py-1.5 text-[12px] text-ink-muted">These records track evidence of permission. They are not legal advice and do not confirm that material is cleared for use.</p>
        <div className="flex gap-2">
          <Button size="sm" onClick={exportCsv} disabled={!data.data?.length}>Export CSV</Button>
          <Button size="sm" onClick={() => downloadJson("rights-clearances.json", data.data ?? [])} disabled={!data.data?.length}>Export JSON</Button>
          {canEdit && <Button size="sm" variant="primary" onClick={() => setEditing("new")}>New rights record</Button>}
        </div>
      </div>
      <ErrorBanner error={data.error ?? act.error} onDismiss={act.clear} />
      <table className={table.wrap}>
        <thead className={table.head}>
          <tr>
            <th className={table.th}>Item</th>
            <th className={table.th}>Licensor</th>
            <th className={table.th}>Territory / media</th>
            <th className={table.th}>Term</th>
            <th className={`${table.th} text-right`}>Fee</th>
            <th className={table.th}>Status</th>
            {canEdit && <th className={table.th}><span className="sr-only">Actions</span></th>}
          </tr>
        </thead>
        <tbody>
          {data.data?.map((r) => (
            <tr key={r.id} className={table.row}>
              <td className={table.td}>
                {r.item}
                <span className="block text-[11px] text-ink-faint">{r.kind}</span>
                {r.evidenceUri && <span className="block truncate font-mono text-[11px] text-ink-faint" title={r.evidenceUri}>evidence: {r.evidenceUri}</span>}
                {r.alert && <span className={cx("block text-[11px]", r.status === "Denied" ? "text-danger" : "text-warn")}>⚠ {r.alert}</span>}
              </td>
              <td className={table.td}>{r.licensor ?? "—"}</td>
              <td className={table.td}>{r.territory ?? "—"}<span className="block text-[11px] text-ink-faint">{r.media}</span></td>
              <td className={table.td}>{r.termStart ? `${formatDate(r.termStart)} – ${r.termEnd ? formatDate(r.termEnd) : "perpetual"}` : "—"}</td>
              <td className={table.num}>{r.fee != null ? money(r.fee) : "—"}</td>
              <td className={table.td}>
                {canEdit ? (
                  <select aria-label={`Status of ${r.item}`} className="bg-transparent text-[12px]" value={r.status} onChange={(e) => act.run(() => client.updateRights(pid, r.id, { status: e.target.value as RightsStatus, expectedVersion: r.version }), "Rights record updated")}>
                    {RSTATUS.map((s) => <option key={s}>{s}</option>)}
                  </select>
                ) : <Badge tone={r.status === "Cleared" ? "ok" : "warn"}>{r.status}</Badge>}
              </td>
              {canEdit && (
                <td className={`${table.td} text-right`}>
                  <Button size="sm" variant="ghost" onClick={() => setEditing(r)}>Edit</Button>
                </td>
              )}
            </tr>
          ))}
          {data.data?.length === 0 && (
            <tr><td colSpan={canEdit ? 7 : 6} className="px-4 py-6 text-center text-[12px] text-ink-faint">No rights records yet.</td></tr>
          )}
        </tbody>
      </table>
      {editing && <RightsDrawer item={editing === "new" ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

function RightsDrawer({ item, onClose }: { item: RightsRecord | null; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [f, setF] = useState({
    item: item?.item ?? "",
    kind: item?.kind ?? "Music",
    licensor: item?.licensor ?? "",
    territory: item?.territory ?? "",
    media: item?.media ?? "",
    termStart: item?.termStart ?? "",
    termEnd: item?.termEnd ?? "",
    status: (item?.status ?? "Requested") as RightsStatus,
    fee: item?.fee != null ? String(item.fee) : "",
    evidenceUri: item?.evidenceUri ?? "",
    notes: item?.notes ?? "",
  });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const save = async () => {
    const fee = f.fee.trim() ? Number(f.fee) : undefined;
    const body = {
      item: f.item.trim(),
      kind: f.kind.trim(),
      licensor: f.licensor || undefined,
      territory: f.territory || undefined,
      media: f.media || undefined,
      termStart: f.termStart || undefined,
      termEnd: f.termEnd || undefined,
      status: f.status,
      fee: Number.isFinite(fee) ? fee : undefined,
      evidenceUri: f.evidenceUri || undefined,
      notes: f.notes || undefined,
    };
    const r = await act.run(
      () => item
        ? client.updateRights(pid, item.id, { ...body, expectedVersion: item.version })
        : client.addRights(pid, body),
      item ? "Rights record updated" : "Rights record created",
    );
    if (r) onClose();
  };

  return (
    <Drawer title={item ? `Edit ${item.item}` : "New rights record"} onClose={onClose} footer={
      <>
        <Button onClick={onClose}>Cancel</Button>
        <Button variant="primary" disabled={act.busy || !f.item.trim() || !f.kind.trim()} onClick={save}>Save</Button>
      </>
    }>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Item"><TextInput value={f.item} onChange={set("item")} placeholder="e.g. 'Blue Moon' sync & master" /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Kind">
          <TextInput list="rights-kinds" value={f.kind} onChange={set("kind")} />
          <datalist id="rights-kinds">{RIGHTS_KINDS.map((k) => <option key={k} value={k} />)}</datalist>
        </Field>
        <Field label="Status">
          <Select value={f.status} onChange={(e) => setF({ ...f, status: e.target.value as RightsStatus })}>
            {RSTATUS.map((s) => <option key={s}>{s}</option>)}
          </Select>
        </Field>
        <Field label="Licensor"><TextInput value={f.licensor} onChange={set("licensor")} /></Field>
        <Field label="Fee"><TextInput type="number" min={0} step="0.01" value={f.fee} onChange={set("fee")} /></Field>
        <Field label="Territory"><TextInput value={f.territory} onChange={set("territory")} placeholder="Worldwide" /></Field>
        <Field label="Media"><TextInput value={f.media} onChange={set("media")} placeholder="All media incl. SVOD & theatrical" /></Field>
        <Field label="Term start"><TextInput type="date" value={f.termStart} onChange={set("termStart")} /></Field>
        <Field label="Term end" hint="Leave blank for perpetual"><TextInput type="date" value={f.termEnd} onChange={set("termEnd")} /></Field>
      </div>
      <Field label="Evidence URI" hint="Reference to executed license PDF or correspondence">
        <TextInput className="font-mono" value={f.evidenceUri} onChange={set("evidenceUri")} placeholder="https://… or s3://…" />
      </Field>
      <Field label="Notes"><TextArea value={f.notes} onChange={set("notes")} /></Field>
    </Drawer>
  );
}
