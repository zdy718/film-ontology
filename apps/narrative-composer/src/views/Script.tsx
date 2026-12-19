import { useState } from "react";
import { client, downloadJson, type FountainExport, type ImportResult, type ReconciliationCase } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, Field, PageHeader, Select, formatTime, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

const outcomeTone = { created: "ok", changed: "accent", unchanged: "neutral", needs_review: "warn" } as const;

function download(name: string, text: string, type = "text/plain") {
  const url = URL.createObjectURL(new Blob([text], { type }));
  const a = Object.assign(document.createElement("a"), { href: url, download: name });
  a.click();
  URL.revokeObjectURL(url);
}

/** External round trip (spec §37 Fountain P0): import → review identities → rearrange → export → reimport. */
export function ScriptView() {
  const { pid, canEdit, revision, changed, setVersionId } = useComposer();
  const announce = useAnnounce();
  const [file, setFile] = useState<File | null>(null);
  const [manifest, setManifest] = useState<File | null>(null);
  const [result, setResult] = useState<ImportResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const runs = useAsync(() => client.importRuns(pid), [pid, revision]);
  const cases = useAsync(() => client.reconciliationCases(pid, "Open"), [pid, revision]);

  const doImport = async () => {
    if (!file) return;
    setBusy(true);
    try {
      const r = await client.importFountain(pid, file, file.name, manifest);
      setResult(r);
      if (r.run.narrativeVersionId) setVersionId(r.run.narrativeVersionId);
      announce(r.run.status === "Duplicate" ? "This exact file was already imported. Nothing changed." : `Imported ${r.scenes.length} scenes`);
      changed();
    } catch (e) { setError(e); } finally { setBusy(false); }
  };

  return (
    <div>
      <PageHeader title="Script interchange" description="Bring in scripts from any Fountain-capable tool and send your narrative order back out. Scene identity survives the round trip." />
      <div className="grid gap-8 p-6 2xl:grid-cols-2">
        <section className="space-y-3" aria-labelledby="imp-h">
          <h2 id="imp-h" className="section-label">Import Fountain</h2>
          <ErrorBanner error={error} onDismiss={() => setError(null)} />
          {canEdit ? (
            <form className="space-y-3 rounded-lg border border-line bg-surface p-4" onSubmit={(e) => { e.preventDefault(); void doImport(); }}>
              <Field label="Screenplay (.fountain, UTF-8, ≤ 5 MB)">
                <input type="file" accept=".fountain,.spmd,.txt,text/plain" onChange={(e) => setFile(e.target.files?.[0] ?? null)} className="block text-sm" />
              </Field>
              <Field label="Identity manifest (optional)" hint="The .filmos.json written by an earlier export. It improves matching when the other tool drops notes.">
                <input type="file" accept=".json,application/json" onChange={(e) => setManifest(e.target.files?.[0] ?? null)} className="block text-sm" />
              </Field>
              <Button type="submit" variant="primary" disabled={!file || busy}>{busy ? "Importing…" : "Import"}</Button>
            </form>
          ) : <p className="text-sm text-ink-muted">Viewers cannot import.</p>}

          {result && <ImportReport result={result} />}
          <ReconciliationInbox cases={cases.data ?? []} onResolved={changed} />
          <RunHistory runs={runs.data ?? []} />
        </section>
        <ExportPanel />
      </div>
    </div>
  );
}

function ImportReport({ result }: { result: ImportResult }) {
  const c = result.run.counts;
  return (
    <div className="space-y-2 rounded-lg border border-line bg-surface p-4" aria-live="polite">
      <div className="flex flex-wrap items-center gap-2">
        <Badge tone={result.run.status === "Succeeded" ? "ok" : result.run.status === "Duplicate" ? "neutral" : "danger"}>{result.run.status}</Badge>
        {result.noSemanticChanges && <Badge>no semantic changes</Badge>}
        <span className="text-sm text-ink-muted">{result.run.fileName}</span>
      </div>
      {result.run.status !== "Duplicate" && (
        <p className="text-sm">
          {String(c.scenes ?? 0)} scenes · {String(c.created ?? 0)} new · {String(c.changed ?? 0)} changed · {String(c.unchanged ?? 0)} unchanged · {String(c.ambiguous ?? 0)} need review · {String(c.missing ?? 0)} missing
        </p>
      )}
      {result.scenes.length > 0 && (
        <table className="w-full text-sm">
          <thead className="text-left text-xs text-ink-muted"><tr><th>#</th><th>Heading</th><th>Outcome</th><th>Matched by</th></tr></thead>
          <tbody>
            {result.scenes.map((s) => (
              <tr key={`${s.ordinal}`} className="border-t border-line">
                <td className="py-1 font-mono text-xs">{s.ordinal}</td>
                <td className="py-1 font-mono text-xs">{s.heading}</td>
                <td className="py-1"><Badge tone={outcomeTone[s.outcome]}>{s.outcome.replace("_", " ")}</Badge>{s.changedFields.length > 0 && <span className="ml-1 text-xs text-ink-muted">{s.changedFields.join(", ")}</span>}</td>
                <td className="py-1 text-xs text-ink-muted">{s.method}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {result.run.diagnostics.length > 0 && (
        <details className="text-sm">
          <summary className="cursor-pointer text-ink-muted">{result.run.diagnostics.length} parser diagnostic(s)</summary>
          <ul className="mt-1 space-y-0.5 text-xs">{result.run.diagnostics.map((d, i) => <li key={i}><Badge tone={d.severity === "Warning" ? "warn" : "neutral"}>{d.severity}</Badge> line {d.line}: {d.message}</li>)}</ul>
        </details>
      )}
    </div>
  );
}

/** Uncertain identities: a human confirms, links, creates or rejects (spec §36). */
export function ReconciliationInbox({ cases, onResolved }: { cases: ReconciliationCase[]; onResolved: () => void }) {
  const { pid, canEdit } = useComposer();
  const announce = useAnnounce();
  const [error, setError] = useState<unknown>(null);
  const scenes = useAsync(() => client.scenes(pid), [pid, cases.length]);
  const title = (id: string) => scenes.data?.find((s) => s.id === id)?.title ?? id.slice(0, 8);
  if (cases.length === 0) return null;
  const resolve = async (c: ReconciliationCase, resolution: "LinkExisting" | "CreateNew" | "Reject", sceneId?: string) => {
    try { await client.resolveCase(pid, c.id, { resolution, sceneId, expectedVersion: c.version }); announce("Identity decision recorded"); onResolved(); }
    catch (e) { setError(e); }
  };
  return (
    <div className="space-y-2 rounded-lg border border-warn/40 bg-warn-soft/40 p-4">
      <h3 className="section-label">Needs your decision ({cases.length})</h3>
      <p className="text-xs text-ink-muted">These scenes look similar to existing ones, but the evidence is not conclusive. Nothing was merged automatically.</p>
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      {cases.map((c) => (
        <div key={c.id} className="space-y-2 border border-line bg-surface p-3 text-sm">
          <p><span className="font-mono">{c.sourceLabel}</span> <span className="text-ink-muted">(scene {c.sourceOrdinal} in the file)</span></p>
          <p className="text-xs text-ink-muted">{c.reason}</p>
          <ul className="space-y-1">
            {c.candidates.map((cand) => (
              <li key={cand.sceneId} className="flex flex-wrap items-center gap-2">
                <Badge tone="accent">{Math.round(cand.score * 100)}%</Badge>
                <span className="font-medium">{title(cand.sceneId)}</span>
                <span className="text-xs text-ink-muted">{cand.evidence.join(" · ")}</span>
                {canEdit && <Button size="sm" onClick={() => resolve(c, "LinkExisting", cand.sceneId)}>Same scene</Button>}
              </li>
            ))}
          </ul>
          {canEdit && (
            <div className="flex gap-2">
              <Button size="sm" onClick={() => resolve(c, "CreateNew")}>It's a new scene</Button>
              <Button size="sm" variant="danger" onClick={() => resolve(c, "Reject")}>Reject</Button>
            </div>
          )}
        </div>
      ))}
    </div>
  );
}

function RunHistory({ runs }: { runs: { id: string; status: string; fileName: string | null; startedAt: string; counts: Record<string, unknown> }[] }) {
  if (runs.length === 0) return null;
  return (
    <details className="rounded-lg border border-line bg-surface p-3 text-sm">
      <summary className="cursor-pointer font-medium">Import history ({runs.length})</summary>
      <ul className="mt-2 space-y-1">
        {runs.map((r) => (
          <li key={r.id} className="flex items-center gap-2 text-xs">
            <Badge tone={r.status === "Succeeded" ? "ok" : r.status === "Failed" ? "danger" : "neutral"}>{r.status}</Badge>
            <span className="flex-1 truncate">{r.fileName ?? "—"}</span>
            <span className="text-ink-muted">{formatTime(r.startedAt)}</span>
          </li>
        ))}
      </ul>
    </details>
  );
}

function ExportPanel() {
  const { pid, project, versionId, revision } = useComposer();
  const announce = useAnnounce();
  const versions = useAsync(() => client.versions(pid), [pid, revision]);
  const [vid, setVid] = useState<string>(versionId ?? "");
  const [mode, setMode] = useState<"Screenplay" | "Outline">("Screenplay");
  const [markers, setMarkers] = useState(true);
  const [preview, setPreview] = useState<FountainExport | null>(null);
  const [error, setError] = useState<unknown>(null);
  const req = { narrativeVersionId: vid || null, mode, includeIdMarkers: markers };

  return (
    <section className="space-y-3" aria-labelledby="exp-h">
      <h2 id="exp-h" className="section-label">Export Fountain &amp; Narrative JSON</h2>
      <div className="space-y-3 rounded-lg border border-line bg-surface p-4">
        <Field label="Order">
          <Select value={vid} onChange={(e) => { setVid(e.target.value); setPreview(null); }}>
            <option value="">Latest imported screenplay order</option>
            {(versions.data ?? []).map((v) => <option key={v.id} value={v.id}>Narrative version: {v.label}</option>)}
          </Select>
        </Field>
        <Field label="Mode">
          <Select value={mode} onChange={(e) => { setMode(e.target.value as "Screenplay" | "Outline"); setPreview(null); }}>
            <option value="Screenplay">Screenplay (scene content)</option>
            <option value="Outline">Outline (headings, synopses, provisional cards)</option>
          </Select>
        </Field>
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={markers} onChange={(e) => setMarkers(e.target.checked)} /> Include identity markers as Fountain notes</label>
        <div className="flex flex-wrap gap-2">
          <Button onClick={async () => { try { setPreview(await client.exportPreview(pid, req)); } catch (e) { setError(e); } }}>Preview fidelity</Button>
          <Button variant="primary" onClick={async () => {
            try {
              const r = await client.exportFountain(pid, req);
              download(r.fileName, r.fountain);
              download(r.manifestFileName, r.manifest, "application/json");
              announce(`Exported ${r.fidelity.scenesExported} scenes`);
              setPreview(r);
            } catch (e) { setError(e); }
          }}>Export .fountain + manifest</Button>
          <Button onClick={async () => {
            try {
              const payload = await client.exportProject(pid);
              downloadJson(`${project.title.toLowerCase().replace(/[^a-z0-9]+/g, "-") || "project"}-narrative.json`, payload);
              announce("Exported portable narrative JSON");
            } catch (e) { setError(e); }
          }}>Export portable JSON</Button>
        </div>
        <ErrorBanner error={error ?? versions.error} onDismiss={() => setError(null)} />
      </div>
      {preview ? (
        <div className="space-y-3">
          {preview.fidelity.warnings.length > 0 && (
            <ul className="space-y-1 rounded-md bg-warn-soft p-3 text-sm text-warn">{preview.fidelity.warnings.map((w) => <li key={w}>⚠ {w}</li>)}</ul>
          )}
          <details className="rounded-lg border border-line bg-surface p-3 text-sm" open>
            <summary className="cursor-pointer font-medium">Field fidelity ({preview.fidelity.fieldMappings.length})</summary>
            <table className="mt-2 w-full table-fixed text-xs">
              <colgroup><col className="w-[45%]" /><col className="w-28" /><col /></colgroup>
              <tbody>
                {preview.fidelity.fieldMappings.map((f) => (
                  <tr key={f.field} className="border-t border-line">
                    <td className="py-1 font-mono">{f.field}</td>
                    <td className="py-1"><Badge tone={f.fidelity === "Exact" ? "ok" : f.fidelity === "Unsupported" || f.fidelity === "Excluded" ? "warn" : "accent"}>{f.fidelity}</Badge></td>
                    <td className="py-1 text-ink-muted">{f.note}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </details>
          <pre className="max-h-[480px] overflow-auto rounded-lg border border-line bg-surface p-4 text-xs leading-relaxed" style={{ fontFamily: "var(--font-script)" }}>{preview.fountain}</pre>
        </div>
      ) : <EmptyState title="Preview before you export">The preview lists anything that cannot be represented in Fountain. Nothing is written until you export.</EmptyState>}
    </section>
  );
}
