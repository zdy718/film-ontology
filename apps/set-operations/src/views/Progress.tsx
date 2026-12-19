import { client, downloadCsv } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, Meter, PageHeader, Select, Stat, formatDate, table, useAsync, useProduct } from "@filmos/design-system";
import { useActiveSchedule } from "../shared";

const pages = (e: number) => (e === 0 ? "0" : `${Math.floor(e / 8) || ""}${e % 8 ? `${Math.floor(e / 8) ? " " : ""}${e % 8}/8` : ""}`);

export function ProgressView() {
  const { pid, revision, go } = useProduct();
  const { schedules, scheduleId, setScheduleId, board, error } = useActiveSchedule();
  const p = useAsync(() => (board ? client.progress(pid, board.schedule.id) : Promise.resolve(null)), [pid, board?.schedule.id, revision]);
  const d = p.data;
  if (board === null && !error) return <div><PageHeader title="Progress" /><div className="p-6"><EmptyState title="No schedule yet" /></div></div>;
  const maxEighths = Math.max(1, ...(d?.days.map((x) => x.plannedEighths) ?? [1]));
  return (
    <div>
      <PageHeader title="Production progress" description={d ? `${d.schedule} · completed pages are counted from strip status, partial scenes at half.` : undefined}
        actions={
          <>
            {schedules.length > 1 && (
              <Select aria-label="Schedule" className="w-56" value={scheduleId ?? ""} onChange={(e) => setScheduleId(e.target.value)}>
                {schedules.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}
              </Select>
            )}
            {d && (
              <Button size="sm" onClick={() => downloadCsv("production-progress.csv", [
                ["Day", "Date", "Planned Pages", "Completed Pages", "Scenes Planned", "Scenes Completed", "Setups", "Takes", "Reported"],
                ...d.days.map((x) => [x.dayNumber, x.date, pages(x.plannedEighths), pages(x.completedEighths), x.scenesPlanned, x.scenesCompleted, x.setups, x.takes, x.reported ? "Yes" : "No"]),
              ])}>Export CSV</Button>
            )}
          </>
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={error ?? p.error} />
        {d && (
          <>
            <div className="grid gap-3 sm:grid-cols-4">
              <Stat label="Pages shot" value={`${d.completedLabel} / ${d.pagesLabel}`} />
              <Stat label="Scenes complete" value={`${d.completedScenes} / ${d.totalScenes}`} />
              <Stat label="Days reported" value={`${d.days.filter((x) => x.reported).length} / ${d.days.length}`} />
              <Stat label="Takes" value={d.totalTakes} hint={`${d.circledTakes} circled`} />
            </div>
            <Meter value={d.completedEighths} max={d.totalEighths} label="Pages shot" tone="ok" />
            <table className={table.wrap}>
              <thead className={table.head}><tr><th className={table.th}>Day</th><th className={table.th}>Date</th><th className={`${table.th} w-1/3`}>Pages (planned vs shot)</th><th className={`${table.th} text-right`}>Scenes</th><th className={`${table.th} text-right`}>Setups</th><th className={`${table.th} text-right`}>Takes</th><th className={table.th}>Report</th></tr></thead>
              <tbody>
                {d.days.map((x) => (
                  <tr key={x.dayId} className={table.row}>
                    <td className={table.td}><button type="button" className="hover:underline" onClick={() => go("day", x.dayId)}>Day {x.dayNumber}</button></td>
                    <td className={table.td}>{formatDate(x.date, "long")}</td>
                    <td className={table.td}>
                      <div className="relative h-3 bg-sunken" title={`${pages(x.completedEighths)} of ${pages(x.plannedEighths)} pages`}>
                        <div className="absolute inset-y-0 left-0 border border-line-strong" style={{ width: `${(x.plannedEighths / maxEighths) * 100}%` }} />
                        <div className="absolute inset-y-0 left-0 bg-ok" style={{ width: `${(x.completedEighths / maxEighths) * 100}%` }} />
                      </div>
                      <span className="text-[11px] text-ink-faint">{pages(x.completedEighths)} / {pages(x.plannedEighths)}</span>
                    </td>
                    <td className={table.num}>{x.scenesCompleted}/{x.scenesPlanned}</td>
                    <td className={table.num}>{x.setups}</td>
                    <td className={table.num}>{x.takes}</td>
                    <td className={table.td}>{x.reported ? <Badge tone="ok">reported</Badge> : <span className="text-[11px] text-ink-faint">—</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </>
        )}
      </div>
    </div>
  );
}
