import { useState } from "react";
import { client, downloadCsv, downloadJson, type ImpactPreview } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, Field, PageHeader, Select, TextInput, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const classTone = { DefinitelyStale: "danger", PotentiallyAffected: "warn", Informational: "neutral" } as const;
const classLabel = { DefinitelyStale: "definitely stale", PotentiallyAffected: "potentially affected", Informational: "informational" } as const;

const CHANGE_SCENARIOS = [
  { id: "retire", label: "Retire / omit object", defaultFields: ["status"] },
  { id: "field_change", label: "Modify key fields", defaultFields: ["setting", "location", "timeOfDay"] },
  { id: "unavailable", label: "Resource / cast unavailable", defaultFields: ["availability", "status"] },
  { id: "recast", label: "Character recast / removal", defaultFields: ["characters", "status"] },
];

/** Impact laboratory (spec §18, §38). Previews are read-only: nothing changes until an authorised commit. */
export function ImpactView() {
  const { pid, revision, inspect } = useStudio();
  const scenes = useAsync(() => client.scenes(pid), [pid, revision]);
  const revisions = useAsync(() => client.screenplayRevisions(pid), [pid, revision]);
  const objects = useAsync(() => client.objects(pid, { limit: 300 }), [pid, revision]);
  const [sceneId, setSceneId] = useState("");
  const [heading, setHeading] = useState("");
  const [revId, setRevId] = useState("");
  const [objectId, setObjectId] = useState("");
  const [changeKind, setChangeKind] = useState("retire");
  const [customFields, setCustomFields] = useState("status");
  const [maxDepth, setMaxDepth] = useState(3);
  const [result, setResult] = useState<ImpactPreview | null>(null);
  const [error, setError] = useState<unknown>(null);

  const exportCsv = () => {
    if (!result) return;
    const rows = result.impacted.map((i) => [
      i.objectType, i.title, i.objectId, i.class, i.depth, i.confidence.toFixed(2), i.reason,
      i.path.map((p) => `${p.relationType} (${p.ruleId})`).join(" -> "),
    ]);
    downloadCsv("impact-report.csv", [["Object Type", "Title", "Object ID", "Classification", "Depth", "Confidence", "Reason", "Path"], ...rows]);
  };

  return (
    <div>
      <PageHeader title="Impact laboratory" description="Ask “what would this change affect?” before committing it. Classifications come with paths, rule IDs and confidence."
        actions={
          result && (
            <>
              <Button onClick={exportCsv}>Export CSV</Button>
              <Button onClick={() => downloadJson("impact-report.json", result)}>Export JSON</Button>
            </>
          )
        } />
      <div className="grid gap-6 p-6 xl:grid-cols-[380px_1fr]">
        <div className="space-y-4">
          <form className="space-y-2 rounded-lg border border-line bg-surface p-4" onSubmit={async (e) => {
            e.preventDefault();
            setError(null);
            try { setResult(await client.previewSceneChange(pid, { sceneId, proposedHeading: heading || undefined, maxDepth })); } catch (err) { setError(err); }
          }}>
            <h2 className="section-label">Proposed scene change</h2>
            <Field label="Scene">
              <Select value={sceneId} onChange={(e) => { setSceneId(e.target.value); setHeading(scenes.data?.find((s) => s.id === e.target.value)?.heading ?? ""); }}>
                <option value="">Choose a scene…</option>
                {(scenes.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ? `${s.sceneNumber} · ` : ""}{s.title}</option>)}
              </Select>
            </Field>
            <Field label="Proposed heading" hint="e.g. change INT. FACTORY - DAY to EXT. FACTORY - NIGHT">
              <TextInput className="font-mono" value={heading} onChange={(e) => setHeading(e.target.value)} />
            </Field>
            <Button type="submit" variant="primary" disabled={!sceneId}>Preview impact</Button>
          </form>

          <form className="space-y-2 rounded-lg border border-line bg-surface p-4" onSubmit={async (e) => {
            e.preventDefault();
            setError(null);
            const changedFields = customFields.split(",").map((s) => s.trim()).filter(Boolean);
            try {
              setResult(await client.previewObjectChange(pid, {
                objectId,
                changeKind,
                changedFields: changedFields.length > 0 ? changedFields : undefined,
                maxDepth,
              }));
            } catch (err) {
              setError(err);
            }
          }}>
            <h2 className="section-label">Object change simulator</h2>
            <p className="text-xs text-ink-muted">Simulate retiring a Scene, removing a Character, losing a Resource, or modifying any canonical object.</p>
            <Field label="Object">
              <Select value={objectId} onChange={(e) => setObjectId(e.target.value)}>
                <option value="">Choose any object…</option>
                {(objects.data ?? []).map((o) => <option key={o.id} value={o.id}>{o.type}: {o.title}</option>)}
              </Select>
            </Field>
            <div className="grid grid-cols-2 gap-2">
              <Field label="Scenario">
                <Select value={changeKind} onChange={(e) => {
                  const id = e.target.value;
                  setChangeKind(id);
                  const found = CHANGE_SCENARIOS.find((s) => s.id === id);
                  if (found) setCustomFields(found.defaultFields.join(", "));
                }}>
                  {CHANGE_SCENARIOS.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}
                </Select>
              </Field>
              <Field label="Max depth">
                <Select value={maxDepth} onChange={(e) => setMaxDepth(Number(e.target.value))}>
                  {[1, 2, 3, 4].map((d) => <option key={d} value={d}>{d} hop{d === 1 ? "" : "s"}</option>)}
                </Select>
              </Field>
            </div>
            <Field label="Changed fields" hint="Comma-separated (e.g. status, setting, location, timeOfDay, availability)">
              <TextInput className="font-mono text-xs" value={customFields} onChange={(e) => setCustomFields(e.target.value)} />
            </Field>
            <Button type="submit" disabled={!objectId}>Simulate object change</Button>
          </form>

          <form className="space-y-2 rounded-lg border border-line bg-surface p-4" onSubmit={async (e) => {
            e.preventDefault();
            setError(null);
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
                  <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Subject</th><th className="px-3 py-2">Change</th><th className="px-3 py-2">Fields</th><th className="px-3 py-2">Heading / detail</th></tr></thead>
                  <tbody>
                    {result.diff.map((d) => (
                      <tr key={d.sceneId + d.change} className="border-t border-line">
                        <td className="px-3 py-1.5"><button className="hover:underline" onClick={() => inspect(d.sceneId)}>{d.title}</button></td>
                        <td className="px-3 py-1.5"><Badge tone={d.change === "missing" || d.change === "retire" ? "danger" : d.change === "new" ? "ok" : "accent"}>{d.change.replace(/_/g, " ")}</Badge></td>
                        <td className="px-3 py-1.5 text-xs">{d.changedFields.join(", ") || "—"}</td>
                        <td className="px-3 py-1.5 font-mono text-xs">{d.oldHeading !== d.newHeading ? <>{d.oldHeading ?? "—"} → {d.newHeading ?? "—"}</> : (d.newHeading ?? "—")}</td>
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
                        <td className="px-3 py-1.5">
                          <button className="text-left hover:underline" onClick={() => inspect(i.objectId)}>{i.title}</button>
                          <br /><span className="text-xs text-ink-muted">{i.objectType}</span>
                        </td>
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
