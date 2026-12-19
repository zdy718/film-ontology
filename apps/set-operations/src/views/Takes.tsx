import { useState } from "react";
import { client, type TakeStatus } from "@filmos/ontology-sdk";
import { Badge, ErrorBanner, PageHeader, SceneNo, Tabs, TextInput, cx, formatDuration, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { TAKE_TONE, takeLabel } from "../shared";

export function TakesView() {
  const { pid, revision, canEdit } = useProduct();
  const takes = useAsync(() => client.takes(pid), [pid, revision]);
  const [filter, setFilter] = useState<"all" | TakeStatus>("all");
  const [q, setQ] = useState("");
  const act = useAction();
  const rows = (takes.data ?? []).filter((t) => (filter === "all" || t.status === filter) && (!q || `${t.slate} ${t.sceneNumber} ${t.notes ?? ""}`.toLowerCase().includes(q.toLowerCase())));
  return (
    <div>
      <PageHeader title="Take log" description="Every take, linked to its shot and scene. Circled takes travel on to Post Studio and PreCut."
        actions={<TextInput aria-label="Search takes" placeholder="slate, scene, note…" className="w-56" value={q} onChange={(e) => setQ(e.target.value)} />} />
      <div className="space-y-4 p-6">
        <ErrorBanner error={takes.error ?? act.error} onDismiss={act.clear} />
        <Tabs label="Status" value={filter} onChange={setFilter} options={[{ id: "all" as const, label: `all (${takes.data?.length ?? 0})` },
          ...(["Circled", "Good", "NoGood", "Incomplete", "Wild"] as TakeStatus[]).map((s) => ({ id: s, label: `${takeLabel(s)} (${takes.data?.filter((t) => t.status === s).length ?? 0})` }))]} />
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Sc</th><th className={table.th}>Slate</th><th className={table.th}>Cam</th><th className={table.th}>Day</th><th className={`${table.th} text-right`}>Dur</th><th className={table.th}>Status</th><th className={`${table.th} text-right`}>Media</th><th className={table.th}>Notes</th></tr></thead>
          <tbody>
            {rows.map((t) => (
              <tr key={t.id} className={table.row}>
                <td className={table.td}><SceneNo n={t.sceneNumber} /></td>
                <td className={cx(table.td, "tabular-nums")}>{t.slate}-{t.takeNumber}</td>
                <td className={table.td}>{t.camera}</td>
                <td className={table.td}>{t.dayNumber ? `day ${t.dayNumber}` : "—"}</td>
                <td className={table.num}>{formatDuration(t.durationSeconds)}</td>
                <td className={table.td}>
                  {canEdit ? (
                    <select aria-label={`Status of ${t.slate}-${t.takeNumber}`} className="bg-transparent text-[12px]" value={t.status}
                      onChange={(e) => act.run(() => client.updateTake(pid, t.id, { status: e.target.value as TakeStatus, expectedVersion: t.version }), "Take updated")}>
                      {(["Circled", "Good", "NoGood", "Incomplete", "Wild"] as TakeStatus[]).map((s) => <option key={s} value={s}>{takeLabel(s)}</option>)}
                    </select>
                  ) : <Badge tone={TAKE_TONE[t.status]}>{takeLabel(t.status)}</Badge>}
                </td>
                <td className={table.num}>{t.mediaCount || <span className="text-ink-faint">0</span>}</td>
                <td className={cx(table.td, "text-ink-muted")}>{t.notes}</td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={8} className="px-3 py-6 text-center text-[12px] text-ink-faint">No takes.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  );
}
