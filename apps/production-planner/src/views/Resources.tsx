import { useState } from "react";
import { client, downloadCsv, type Resource, type ResourceCategory, type ResourceInput } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, Select, TextArea, TextInput, Tabs, formatDate, money, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { CATEGORIES } from "./Breakdown";

export function ResourcesView() {
  const { pid, revision, canEdit } = useProduct();
  const [cat, setCat] = useState<ResourceCategory | "all">("all");
  const data = useAsync(() => client.resources(pid), [pid, revision]);
  const avail = useAsync(() => client.availability(pid), [pid, revision]);
  const [editing, setEditing] = useState<Resource | "new" | null>(null);
  const rows = (data.data ?? []).filter((r) => cat === "all" || r.category === cat);
  const counts = new Map<string, number>();
  for (const r of data.data ?? []) counts.set(r.category, (counts.get(r.category) ?? 0) + 1);
  return (
    <div>
      <PageHeader title="Resources" description="Cast, crew, locations and equipment. Contact details and rates are visible only to editors and owners."
        actions={
          <>
            {rows.length > 0 && (
              <Button size="sm" onClick={() => downloadCsv("resources.csv", [
                ["Name", "Category", "Department", "Role", "Character", "Address", "Rate", "Unit", "Currency", "Status", "Notes"],
                ...rows.map((r) => [r.name, r.category, r.department, r.role, r.characterName, r.address, r.restrictedVisible ? r.rate : "", r.unit, r.currency, r.status, r.notes]),
              ])}>Export CSV</Button>
            )}
            {canEdit && <Button variant="primary" onClick={() => setEditing("new")}>Add resource</Button>}
          </>
        } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={data.error} />
        <Tabs label="Category" value={cat} onChange={setCat} options={[{ id: "all" as const, label: `all (${data.data?.length ?? 0})` },
          ...CATEGORIES.filter((c) => counts.has(c)).map((c) => ({ id: c, label: `${c} (${counts.get(c)})` }))]} />
        {rows.length === 0 ? <EmptyState title="No resources yet" /> : (
          <table className={table.wrap}>
            <thead className={table.head}><tr><th className={table.th}>Name</th><th className={table.th}>Category</th><th className={table.th}>Role</th><th className={table.th}>Availability</th><th className={`${table.th} text-right`}>Rate</th><th className={table.th}>Status</th></tr></thead>
            <tbody>
              {rows.map((r) => {
                const a = (avail.data ?? []).filter((x) => x.resourceId === r.id && x.status !== "Available");
                return (
                  <tr key={r.id} className={table.row}>
                    <td className={table.td}>
                      {canEdit ? <button className="text-left text-ink hover:underline" onClick={() => setEditing(r)}>{r.name}</button> : r.name}
                      {r.contact && <span className="block text-[11px] text-ink-faint">{r.contact}</span>}
                    </td>
                    <td className={table.td}>{r.category}{r.department ? <span className="text-ink-faint"> · {r.department}</span> : null}</td>
                    <td className={table.td}>{r.characterName ? <>plays <span className="text-ink">{r.characterName}</span></> : r.role ?? "—"}</td>
                    <td className={table.td}>{a.length === 0 ? <span className="text-ink-faint">no restrictions</span> : a.map((x) =>
                      <span key={x.id} className={`block text-[11px] ${x.status === "Unavailable" ? "text-danger" : "text-warn"}`}>{x.status.toLowerCase()} {formatDate(x.startDate)}{x.endDate !== x.startDate ? `–${formatDate(x.endDate)}` : ""}{x.reason ? ` (${x.reason})` : ""}</span>)}</td>
                    <td className={table.num}>{r.restrictedVisible ? (r.rate != null ? `${money(r.rate, r.currency ?? "USD", { compact: true })}${r.unit ? `/${r.unit}` : ""}` : "—") : <span className="text-ink-faint">restricted</span>}</td>
                    <td className={table.td}><Badge tone={r.status === "Confirmed" ? "ok" : r.status === "Released" ? "neutral" : "warn"}>{r.status}</Badge></td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        )}
      </div>
      {editing && <ResourceDrawer resource={editing === "new" ? null : editing} onClose={() => setEditing(null)} />}
    </div>
  );
}

function ResourceDrawer({ resource, onClose }: { resource: Resource | null; onClose: () => void }) {
  const { pid } = useProduct();
  const chars = useAsync(() => client.characters(pid), [pid]);
  const avail = useAsync(() => (resource ? client.availability(pid, resource.id) : Promise.resolve([])), [pid, resource?.id]);
  const act = useAction();
  const [f, setF] = useState<ResourceInput>(() => resource
    ? { category: resource.category, name: resource.name, department: resource.department ?? "", role: resource.role ?? "", characterId: resource.characterId ?? undefined, contact: resource.contact ?? "", address: resource.address ?? "", unit: resource.unit ?? "", rate: resource.rate ?? undefined, currency: resource.currency ?? "USD", status: resource.status, notes: resource.notes ?? "" }
    : { category: "Cast", name: "", status: "Proposed", currency: "USD" });
  const [range, setRange] = useState({ startDate: "", endDate: "", status: "Unavailable" as const, reason: "" });
  const set = (k: keyof ResourceInput) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  const save = async () => {
    const body = { ...f, rate: f.rate === undefined || (f.rate as unknown) === "" ? undefined : Number(f.rate), characterId: f.characterId || undefined };
    const r = await act.run(() => resource ? client.updateResource(pid, resource.id, { ...body, expectedVersion: resource.version }) : client.createResource(pid, body), "Saved");
    if (r) onClose();
  };
  return (
    <Drawer title={resource ? resource.name : "New resource"} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" onClick={save} disabled={act.busy || !f.name?.trim()}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Category"><Select value={f.category} onChange={set("category")}>{CATEGORIES.map((c) => <option key={c}>{c}</option>)}</Select></Field>
      <Field label="Name"><TextInput value={f.name} onChange={set("name")} /></Field>
      {f.category === "Cast" && (
        <Field label="Plays"><Select value={f.characterId ?? ""} onChange={set("characterId")}><option value="">—</option>{chars.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}</Select></Field>
      )}
      <div className="grid grid-cols-2 gap-3">
        <Field label="Department"><TextInput value={f.department} onChange={set("department")} /></Field>
        <Field label="Role"><TextInput value={f.role} onChange={set("role")} /></Field>
      </div>
      <Field label="Contact" hint="Restricted: editors and owners only."><TextInput value={f.contact} onChange={set("contact")} /></Field>
      <Field label="Address"><TextInput value={f.address} onChange={set("address")} /></Field>
      <div className="grid grid-cols-3 gap-3">
        <Field label="Rate"><TextInput type="number" value={f.rate ?? ""} onChange={set("rate")} /></Field>
        <Field label="Per"><TextInput value={f.unit} placeholder="day" onChange={set("unit")} /></Field>
        <Field label="Currency"><TextInput value={f.currency} onChange={set("currency")} /></Field>
      </div>
      <Field label="Status"><Select value={f.status} onChange={set("status")}><option>Proposed</option><option>Confirmed</option><option>Released</option></Select></Field>
      <Field label="Notes"><TextArea value={f.notes} onChange={set("notes")} /></Field>
      {resource && (
        <section className="border-t border-line pt-4">
          <h3 className="section-label mb-2">Availability</h3>
          <ul className="mb-3 space-y-1 text-[12px]">
            {avail.data?.map((a) => (
              <li key={a.id} className="flex items-center gap-2">
                <span className={a.status === "Unavailable" ? "text-danger" : a.status === "Tentative" ? "text-warn" : "text-ok"}>{a.status.toLowerCase()}</span>
                <span>{formatDate(a.startDate)} – {formatDate(a.endDate)}</span><span className="text-ink-faint">{a.reason}</span>
                <button className="ml-auto text-[11px] underline underline-offset-4" onClick={async () => { await act.run(() => client.removeAvailability(pid, a.id)); avail.reload(); }}>remove</button>
              </li>
            ))}
            {avail.data?.length === 0 && <li className="text-ink-faint">No restrictions recorded.</li>}
          </ul>
          <div className="grid grid-cols-2 gap-2">
            <TextInput type="date" aria-label="From" value={range.startDate} onChange={(e) => setRange({ ...range, startDate: e.target.value, endDate: range.endDate || e.target.value })} />
            <TextInput type="date" aria-label="To" value={range.endDate} onChange={(e) => setRange({ ...range, endDate: e.target.value })} />
            <Select aria-label="Availability status" value={range.status} onChange={(e) => setRange({ ...range, status: e.target.value as never })}><option>Unavailable</option><option>Tentative</option><option>Available</option></Select>
            <TextInput aria-label="Reason" placeholder="reason" value={range.reason} onChange={(e) => setRange({ ...range, reason: e.target.value })} />
          </div>
          <Button size="sm" className="mt-2" disabled={!range.startDate} onClick={async () => { await act.run(() => client.addAvailability(pid, { resourceId: resource.id, ...range }), "Availability recorded"); avail.reload(); }}>Add range</Button>
        </section>
      )}
    </Drawer>
  );
}
