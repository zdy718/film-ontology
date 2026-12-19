import { downloadCsv } from "@filmos/ontology-sdk";
import { Button, ErrorBanner, Meter, PageHeader, SceneNo, Stat, cx, table, useProduct } from "@filmos/design-system";
import { useCoverage } from "../scenes";

export function CoverageView() {
  const { go } = useProduct();
  const coverage = useCoverage();
  const rows = (coverage.data ?? []).filter((c) => !c.retired);
  const shots = rows.reduce((a, c) => a + c.shotCount, 0);
  const setup = rows.reduce((a, c) => a + c.setupMinutes, 0);
  const uncovered = rows.filter((c) => c.shotCount === 0).length;
  const shotScenes = rows.filter((c) => c.takes > 0).length;

  const exportCsv = () => {
    downloadCsv("coverage.csv", [
      ["Scene", "Heading", "Pages", "Shots", "Approved", "Setup (min)", "Storyboard Frames", "Takes", "Circled"],
      ...rows.map((c) => [c.sceneNumber, c.heading ?? c.title, (c.pageEighths / 8).toFixed(2), c.shotCount, c.approvedShots, c.setupMinutes, c.storyboardFrames, c.takes, c.circledTakes]),
    ]);
  };

  return (
    <div>
      <PageHeader
        title="Coverage"
        description="Shots per scene against page count, approval state and what has already been captured."
        actions={<Button size="sm" disabled={rows.length === 0} onClick={exportCsv}>Export CSV</Button>}
      />
      <div className="space-y-6 p-6">
        <ErrorBanner error={coverage.error} />
        <div className="grid gap-3 sm:grid-cols-4">
          <Stat label="Planned shots" value={shots} hint={`${rows.length} scenes`} />
          <Stat label="Scenes without shots" value={uncovered} tone={uncovered ? "warn" : "ok"} />
          <Stat label="Setup time" value={`${Math.round(setup / 6) / 10}h`} hint="sum of estimates" />
          <Stat label="Scenes with takes" value={`${shotScenes}/${rows.length}`} />
        </div>
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Sc</th><th className={table.th}>Scene</th><th className={`${table.th} text-right`}>Pages</th><th className={`${table.th} text-right`}>Shots</th><th className={`${table.th} w-40`}>Approved</th><th className={`${table.th} text-right`}>Setup</th><th className={`${table.th} text-right`}>Frames</th><th className={`${table.th} text-right`}>Takes</th></tr></thead>
          <tbody>
            {rows.map((c) => (
              <tr key={c.sceneId} className={table.row}>
                <td className={table.td}><SceneNo n={c.sceneNumber} /></td>
                <td className={table.td}>
                  <button type="button" className="w-full text-left hover:underline" onClick={() => go("shots", c.sceneId)}>
                    {c.heading ?? c.title}
                  </button>
                </td>
                <td className={table.num}>{(c.pageEighths / 8).toFixed(2).replace(/\.?0+$/, "") || "0"}</td>
                <td className={cx(table.num, c.shotCount === 0 && "text-warn")}>{c.shotCount}</td>
                <td className={table.td}>{c.shotCount ? <Meter value={c.approvedShots} max={c.shotCount} label="Approved shots" tone="ok" /> : <span className="text-[11px] text-ink-faint">—</span>}</td>
                <td className={table.num}>{c.setupMinutes ? `${c.setupMinutes}m` : "—"}</td>
                <td className={table.num}>{c.storyboardFrames || "—"}</td>
                <td className={table.num}>{c.takes ? <>{c.takes}<span className="text-ok"> ({c.circledTakes}◯)</span></> : "—"}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
