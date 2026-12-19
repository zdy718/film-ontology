import { useState } from "react";
import { client, downloadJson } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, PageHeader, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const ORDER = ["Idea", "StoryEvent", "Scene", "Character", "Sequence", "NarrativeVersion", "NarrativeItem", "ScreenplayRevision", "Requirement", "Shot", "Resource", "Take", "MediaAsset"];

export function OverviewView() {
  const { pid, project, revision } = useStudio();
  const o = useAsync(() => client.overview(pid), [pid, revision]);
  const [exportErr, setExportErr] = useState<unknown>(null);
  const [exporting, setExporting] = useState(false);
  const d = o.data;

  const exportFullProject = async () => {
    setExporting(true);
    setExportErr(null);
    try {
      const bundle = await client.exportProject(pid);
      downloadJson(`${project.title.toLowerCase().replace(/[^a-z0-9]+/g, "-") || "project"}-ontology-export.json`, bundle);
    } catch (e) {
      setExportErr(e);
    } finally {
      setExporting(false);
    }
  };

  return (
    <div>
      <PageHeader title="Production overview" description="Source coverage, freshness and unresolved decisions. Absent data is reported as unknown, never as zero."
        actions={
          <>
            {d && <Button onClick={() => downloadJson("overview.json", d)}>Export overview JSON</Button>}
            <Button variant="primary" disabled={exporting} onClick={exportFullProject}>{exporting ? "Exporting…" : "Export full project JSON"}</Button>
          </>
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={o.error ?? exportErr} onDismiss={() => setExportErr(null)} />
        {d && (
          <>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <Stat label="Active relations" value={d.relationCount} />
              <Stat label="Narrative versions" value={d.narrativeVersions} />
              <Stat label="Screenplay revisions" value={d.screenplayRevisions} />
              <Stat label="Open identity decisions" value={d.openReconciliationCases} tone={d.openReconciliationCases > 0 ? "warn" : "ok"} />
            </div>
            <section>
              <h2 className="section-label mb-3">Objects by type</h2>
              <table className="w-full max-w-xl overflow-hidden rounded-lg border border-line bg-surface text-sm">
                <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Type</th><th className="px-3 py-2 text-right">Active</th></tr></thead>
                <tbody>
                  {ORDER.map((t) => (
                    <tr key={t} className="border-t border-line">
                      <td className="px-3 py-1.5">{t}</td>
                      <td className="px-3 py-1.5 text-right font-mono">{d.objectCounts[t] ?? <span className="text-ink-faint" title="No records of this type exist yet">— none</span>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
            <section>
              <h2 className="section-label mb-3">Freshness</h2>
              <ul className="space-y-1 text-sm">
                {d.freshness.map((f) => <li key={f}>• {f}</li>)}
                {d.lastImport && <li>• Last import: <Badge tone={d.lastImport.status === "Succeeded" ? "ok" : "neutral"}>{d.lastImport.status}</Badge> {d.lastImport.fileName} · {formatTime(d.lastImport.startedAt)}</li>}
                <li>• {d.unplacedIdeas} idea(s) not yet placed in any narrative version.</li>
              </ul>
            </section>
          </>
        )}
      </div>
    </div>
  );
}

function Stat({ label, value, tone }: { label: string; value: number; tone?: "ok" | "warn" }) {
  return (
    <div className="rounded-lg border border-line bg-surface p-4">
      <p className="text-xs text-ink-muted">{label}</p>
      <p className="mt-1 flex items-center gap-2 text-2xl font-medium tabular-nums">{value}{tone && <Badge tone={tone}>{tone === "ok" ? "clear" : "review"}</Badge>}</p>
    </div>
  );
}
