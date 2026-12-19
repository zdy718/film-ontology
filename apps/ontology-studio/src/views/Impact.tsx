import { useState } from "react";
import { client, type ImpactPreview } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, Field, PageHeader, Select, TextInput, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const classTone = { DefinitelyStale: "danger", PotentiallyAffected: "warn", Informational: "neutral" } as const;
const classLabel = { DefinitelyStale: "definitely stale", PotentiallyAffected: "potentially affected", Informational: "informational" } as const;

/** Impact laboratory (spec §18, §38). Previews are read-only: nothing changes until an authorised commit. */
export function ImpactView() {
  const { pid, revision } = useStudio();
  const scenes = useAsync(() => client.scenes(pid), [pid, revision]);
  const revisions = useAsync(() => client.screenplayRevisions(pid), [pid, revision]);
  const [sceneId, setSceneId] = useState("");
  const [heading, setHeading] = useState("");
  const [revId, setRevId] = useState("");
  const [result, setResult] = useState<ImpactPreview | null>(null);
  const [error, setError] = useState<unknown>(null);

  return (
    <div>
      <PageHeader title="Impact laboratory" description="Ask “what would this change affect?” before committing it. Classifications come with paths, rule IDs and confidence." />
      <div className="grid gap-6 p-6 xl:grid-cols-[360px_1fr]">
        <div className="space-y-4">
          <form className="space-y-2 rounded-lg border border-line bg-surface p-4" onSubmit={async (e) => {
            e.preventDefault();
            try { setResult(await client.previewSceneChange(pid, { sceneId, proposedHeading: heading || undefined })); } catch (err) { setError(err); }
          }}>
            <h2 className="section-label">Proposed scene change</h2>
            <Field label="Scene">
              <Select value={sceneId} onChange={(e) => { setSceneId(e.target.value); setHeading(scenes.data?.find((s) => s.id === e.target.value)?.heading ?? ""); }}>
                <option value="">Choose a scene…</option>
                {(scenes.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.title}</option>)}
              </Select>
            </Field>
            <Field label="Proposed heading" hint="e.g. change INT. FACTORY - DAY to EXT. FACTORY - NIGHT">
              <TextInput className="font-mono" value={heading} onChange={(e) => setHeading(e.target.value)} />
            </Field>
            <Button type="submit" variant="primary" disabled={!sceneId}>Preview impact</Button>
          </form>
          <form className="space-y-2 rounded-lg border border-line bg-surface p-4" onSubmit={async (e) => {
            e.preventDefault();
            try { setResult(await client.previewRevisionImpact(pid, revId)); } catch (err) { setError(err); }
          }}>
            <h2 className="section-label">Screenplay revision versus its parent</h2>
            <Select aria-label="Revision" value={revId} onChange={(e) => setRevId(e.target.value)}>
              <option value="">Choose a revision…</option>
              {(revisions.data ?? []).map((r) => <option key={r.id} value={r.id}>{r.label} ({r.sceneCount} scenes) · {formatTime(r.createdAt)}</option>)}
            </Select>
            <Button type="submit" disabled={!revId}>Compare and preview</Button>
          </form>
        </div>
        <div className="space-y-4">
          <ErrorBanner error={error} onDismiss={() => setError(null)} />
          {!result ? <EmptyState title="No preview yet">Choose a proposed change on the left.</EmptyState> : (
            <>
              {result.unknowns.length > 0 && <ul className="space-y-1 rounded-md bg-warn-soft p-3 text-sm text-warn">{result.unknowns.map((u) => <li key={u}>ⓘ {u}</li>)}</ul>}
              {result.operational && result.operational.length > 0 && (
                <section>
                  <h2 className="section-label mb-2">Production impact</h2>
                  <table className="w-full border border-line text-[13px]">
                    <tbody>
                      {result.operational.map((o, i) => (
                        <tr key={i} className="border-t border-line first:border-0">
                          <td className="w-28 px-3 py-1.5 text-[11px] uppercase tracking-[0.06em] text-ink-faint">{o.area.replace("_", " ")}</td>
                          <td className="px-3 py-1.5">{o.item}</td>
                          <td className="px-3 py-1.5 text-ink-muted">{o.detail}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </section>
              )}
              <section>
                <h3 className="section-label mb-3">Semantic diff</h3>
                <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
                  <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Scene</th><th className="px-3 py-2">Change</th><th className="px-3 py-2">Fields</th><th className="px-3 py-2">Heading</th></tr></thead>
                  <tbody>
                    {result.diff.map((d) => (
                      <tr key={d.sceneId + d.change} className="border-t border-line">
                        <td className="px-3 py-1.5">{d.title}</td>
                        <td className="px-3 py-1.5"><Badge tone={d.change === "missing" ? "danger" : d.change === "new" ? "ok" : "accent"}>{d.change.replace(/_/g, " ")}</Badge></td>
                        <td className="px-3 py-1.5 text-xs">{d.changedFields.join(", ") || "—"}</td>
                        <td className="px-3 py-1.5 font-mono text-xs">{d.oldHeading !== d.newHeading ? <>{d.oldHeading ?? "—"} → {d.newHeading ?? "—"}</> : d.newHeading}</td>
                      </tr>
                    ))}
                    {result.diff.length === 0 && <tr><td className="px-3 py-2 text-ink-muted" colSpan={4}>No semantic differences.</td></tr>}
                  </tbody>
                </table>
              </section>
              <section>
                <h3 className="section-label mb-3">Affected objects ({result.impacted.length}{result.truncated ? ", truncated" : ""})</h3>
                <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
                  <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Object</th><th className="px-3 py-2">Class</th><th className="px-3 py-2">Why</th><th className="px-3 py-2">Path</th><th className="px-3 py-2">Conf.</th></tr></thead>
                  <tbody>
                    {result.impacted.map((i) => (
                      <tr key={i.objectId} className="border-t border-line align-top">
                        <td className="px-3 py-1.5">{i.title}<br /><span className="text-xs text-ink-muted">{i.objectType}</span></td>
                        <td className="px-3 py-1.5"><Badge tone={classTone[i.class]}>{classLabel[i.class]}</Badge></td>
                        <td className="px-3 py-1.5 text-xs">{i.reason}</td>
                        <td className="px-3 py-1.5 font-mono text-[11px]">{i.path.map((p) => `${p.relationType} (${p.ruleId})`).join(" → ")}</td>
                        <td className="px-3 py-1.5 font-mono text-xs">{i.confidence.toFixed(2)}</td>
                      </tr>
                    ))}
                    {result.impacted.length === 0 && <tr><td className="px-3 py-2 text-ink-muted" colSpan={5}>Nothing linked is affected.</td></tr>}
                  </tbody>
                </table>
              </section>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
