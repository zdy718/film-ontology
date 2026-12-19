import { useState } from "react";
import { client, downloadJson, type ConnectorCapabilities, type ReconciliationCase } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, PageHeader, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

function formatCapabilities(caps: ConnectorCapabilities | string[] | null | undefined): string {
  if (!caps) return "—";
  if (Array.isArray(caps)) return caps.join(" · ") || "—";
  const labels: string[] = [];
  if (caps.importFile) labels.push("import file");
  if (caps.exportFile) labels.push("export file");
  if (caps.incrementalRead) labels.push("incremental read");
  if (caps.write) labels.push("write");
  if (caps.webhook) labels.push("webhook");
  return labels.join(" · ") || "—";
}

/** Integration center plus reconciliation inbox (spec §38). An external-only production can import here without any authoring app. */
export function IntegrationView() {
  const { pid, project, revision, changed, inspect } = useStudio();
  const connectorTypes = useAsync(() => client.connectorTypes(), []);
  const connections = useAsync(() => client.connections(pid), [pid, revision]);
  const runs = useAsync(() => client.importRuns(pid), [pid, revision]);
  const cases = useAsync(() => client.reconciliationCases(pid), [pid, revision]);
  const scenes = useAsync(() => client.scenes(pid, true), [pid, revision]);
  const [file, setFile] = useState<File | null>(null);
  const [manifest, setManifest] = useState<File | null>(null);
  const [error, setError] = useState<unknown>(null);
  const canEdit = project.myRole !== "Viewer";
  const title = (id: string | null) => scenes.data?.find((s) => s.id === id)?.title ?? id?.slice(0, 8) ?? "—";

  const resolve = async (c: ReconciliationCase, resolution: "LinkExisting" | "CreateNew" | "Reject", sceneId?: string) => {
    try { await client.resolveCase(pid, c.id, { resolution, sceneId, expectedVersion: c.version }); changed(); } catch (e) { setError(e); }
  };

  return (
    <div>
      <PageHeader title="Integration center" description="Live connector manifests, active project connections, import runs and identity decisions. Connectors start read-only; nothing is written back to external tools."
        actions={
          <Button onClick={() => downloadJson("integration-report.json", {
            connectorTypes: connectorTypes.data ?? [],
            connections: connections.data ?? [],
            importRuns: runs.data ?? [],
            reconciliationCases: cases.data ?? [],
          })}>Export JSON</Button>
        } />
      <div className="space-y-6 p-6">
        <ErrorBanner error={error ?? connectorTypes.error ?? connections.error ?? runs.error ?? cases.error} onDismiss={() => setError(null)} />

        <section className="space-y-2">
          <h2 className="section-label">Active project connections</h2>
          {(connections.data ?? []).length === 0 ? (
            <p className="text-sm text-ink-muted">No external connections have run on this project yet. Import a screenplay below to initialize a Fountain connection.</p>
          ) : (
            <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
              <thead className="bg-sunken text-left text-xs text-ink-muted">
                <tr>
                  <th className="px-3 py-2">Connection</th>
                  <th className="px-3 py-2">Connector</th>
                  <th className="px-3 py-2">Status</th>
                  <th className="px-3 py-2 text-right">Runs</th>
                  <th className="px-3 py-2 text-right">Bound objects</th>
                  <th className="px-3 py-2">Last sync</th>
                </tr>
              </thead>
              <tbody>
                {connections.data!.map((c) => (
                  <tr key={c.id} className="border-t border-line">
                    <td className="px-3 py-2 font-medium">{c.name}</td>
                    <td className="px-3 py-2 font-mono text-xs">{c.connectorType} <span className="text-ink-muted">v{c.connectorVersion}</span></td>
                    <td className="px-3 py-2"><Badge tone={c.status === "Enabled" ? "ok" : "neutral"}>{c.status.toLowerCase()}</Badge></td>
                    <td className="px-3 py-2 text-right tabular-nums">{c.runCount}</td>
                    <td className="px-3 py-2 text-right tabular-nums">{c.boundObjects}</td>
                    <td className="px-3 py-2 text-xs">
                      {c.lastRunAt ? (
                        <><Badge tone={c.lastRunStatus === "Succeeded" ? "ok" : c.lastRunStatus === "Failed" ? "danger" : "neutral"}>{c.lastRunStatus ?? "—"}</Badge> {formatTime(c.lastRunAt)}</>
                      ) : "—"}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        <section className="space-y-2">
          <h2 className="section-label">Registered connector types</h2>
          <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
            <thead className="bg-sunken text-left text-xs text-ink-muted">
              <tr>
                <th className="px-3 py-2">Connector</th>
                <th className="px-3 py-2">Supported types</th>
                <th className="px-3 py-2">Capabilities</th>
                <th className="px-3 py-2 text-right">Field mappings</th>
              </tr>
            </thead>
            <tbody>
              {(connectorTypes.data ?? []).map((ct) => (
                <tr key={ct.id} className="border-t border-line">
                  <td className="px-3 py-2 font-mono text-xs">
                    <span className="font-medium text-ink">{ct.id}</span>{" "}
                    <span className="text-ink-muted">v{ct.version}</span>
                    {ct.supportedSourceVersions?.length > 0 && (
                      <span className="block text-[11px] text-ink-faint">{ct.supportedSourceVersions.join(", ")}</span>
                    )}
                  </td>
                  <td className="px-3 py-2 text-xs">{ct.supportedTypes?.join(" · ") || "—"}</td>
                  <td className="px-3 py-2 text-xs">{formatCapabilities(ct.capabilities)}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{ct.fieldMappings?.length ?? 0}</td>
                </tr>
              ))}
              {(connectorTypes.data ?? []).length === 0 && (
                <tr><td className="px-3 py-2 text-ink-muted" colSpan={4}>No connector types registered.</td></tr>
              )}
            </tbody>
          </table>
        </section>

        {canEdit && (
          <section className="space-y-2">
            <h2 className="section-label">Import an external screenplay</h2>
            <form className="flex flex-wrap items-center gap-3 rounded-lg border border-line bg-surface p-3 text-sm" onSubmit={async (e) => {
              e.preventDefault();
              if (!file) return;
              try { await client.importFountain(pid, file, file.name, manifest); changed(); } catch (err) { setError(err); }
            }}>
              <label>Fountain <input type="file" accept=".fountain,.txt" onChange={(e) => setFile(e.target.files?.[0] ?? null)} /></label>
              <label>Manifest (optional) <input type="file" accept=".json" onChange={(e) => setManifest(e.target.files?.[0] ?? null)} /></label>
              <Button type="submit" variant="primary" disabled={!file}>Import</Button>
            </form>
          </section>
        )}

        <section className="space-y-2">
          <h2 className="section-label">Reconciliation inbox</h2>
          {(cases.data ?? []).length === 0 ? <EmptyState title="No identity decisions">Ambiguous scene matches from imports would appear here.</EmptyState> : (
            <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
              <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Incoming</th><th className="px-3 py-2">Reason</th><th className="px-3 py-2">Candidates</th><th className="px-3 py-2">Status</th></tr></thead>
              <tbody>
                {cases.data!.map((c) => (
                  <tr key={c.id} className="border-t border-line align-top">
                    <td className="px-3 py-2 font-mono text-xs">{c.sourceLabel}<br /><span className="text-ink-muted">#{c.sourceOrdinal}</span></td>
                    <td className="px-3 py-2 text-xs">{c.reason}</td>
                    <td className="px-3 py-2 text-xs">
                      {c.candidates.map((k) => (
                        <div key={k.sceneId} className="mb-1 flex flex-wrap items-center gap-1">
                          <Badge tone="accent">{Math.round(k.score * 100)}%</Badge>
                          <button className="hover:underline" onClick={() => inspect(k.sceneId)}>{title(k.sceneId)}</button>
                          <span className="text-ink-muted">{k.evidence.join(" · ")}</span>
                          {canEdit && c.status === "Open" && <Button size="sm" onClick={() => resolve(c, "LinkExisting", k.sceneId)}>Link</Button>}
                        </div>
                      ))}
                      {canEdit && c.status === "Open" && (
                        <div className="mt-1 flex gap-1"><Button size="sm" onClick={() => resolve(c, "CreateNew")}>New scene</Button><Button size="sm" variant="danger" onClick={() => resolve(c, "Reject")}>Reject</Button></div>
                      )}
                    </td>
                    <td className="px-3 py-2"><Badge tone={c.status === "Open" ? "warn" : "ok"}>{c.status}</Badge>{c.resolution && <p className="mt-1 text-xs text-ink-muted">{c.resolution} → {title(c.resolvedSceneId)}</p>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        <section className="space-y-2">
          <h2 className="section-label">Sync runs</h2>
          <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
            <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">Started</th><th className="px-3 py-2">File</th><th className="px-3 py-2">Status</th><th className="px-3 py-2">Counts</th><th className="px-3 py-2">Parser / mapping</th></tr></thead>
            <tbody>
              {(runs.data ?? []).map((r) => (
                <tr key={r.id} className="border-t border-line align-top">
                  <td className="px-3 py-2 text-xs">{formatTime(r.startedAt)}</td>
                  <td className="px-3 py-2 text-xs">{r.fileName ?? "—"}<br /><span className="font-mono text-ink-muted">{r.artifactSha256?.slice(0, 12)}</span></td>
                  <td className="px-3 py-2"><Badge tone={r.status === "Succeeded" ? "ok" : r.status === "Failed" ? "danger" : "neutral"}>{r.status}</Badge></td>
                  <td className="px-3 py-2 font-mono text-xs">{Object.entries(r.counts).map(([k, v]) => `${k}: ${String(v)}`).join(" · ")}</td>
                  <td className="px-3 py-2 font-mono text-xs">{r.parserVersion}<br />{r.mappingVersion}</td>
                </tr>
              ))}
              {(runs.data ?? []).length === 0 && <tr><td className="px-3 py-2 text-ink-muted" colSpan={5}>No runs yet.</td></tr>}
            </tbody>
          </table>
        </section>
      </div>
    </div>
  );
}
