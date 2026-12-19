import { useState } from "react";
import { client, type ManifestEntry, type ManifestIngestResult, type MediaKind } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Tabs, TextArea, cx, table, useAction, useAsync, useProduct } from "@filmos/design-system";

const KINDS: MediaKind[] = ["CameraOriginal", "Proxy", "Audio", "Vfx", "Graphics", "Music", "EditExport", "Master"];
const kindLabel = (k: string) => k.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase();
const bytes = (n: number | null) => (n == null ? "—" : n >= 1e9 ? `${(n / 1e9).toFixed(1)} GB` : `${(n / 1e6).toFixed(0)} MB`);

export function MediaView() {
  const { pid, revision, canEdit } = useProduct();
  const [kind, setKind] = useState<MediaKind | "all">("all");
  const media = useAsync(() => client.mediaAssets(pid), [pid, revision]);
  const [ingest, setIngest] = useState(false);
  const rows = (media.data ?? []).filter((m) => kind === "all" || m.kind === kind);
  const counts = new Map<string, number>();
  for (const m of media.data ?? []) counts.set(m.kind, (counts.get(m.kind) ?? 0) + 1);
  return (
    <div>
      <PageHeader title="Media" description="Storage references with checksums. Camera originals link to the take they record; proxies link to their source."
        actions={canEdit && <Button variant="primary" onClick={() => setIngest(true)}>Ingest manifest</Button>} />
      <div className="space-y-4 p-6">
        <ErrorBanner error={media.error} />
        <Tabs label="Kind" value={kind} onChange={setKind} options={[{ id: "all" as const, label: `all (${media.data?.length ?? 0})` }, ...KINDS.filter((k) => counts.has(k)).map((k) => ({ id: k, label: `${kindLabel(k)} (${counts.get(k)})` }))]} />
        <table className={table.wrap}>
          <thead className={table.head}><tr><th className={table.th}>Name</th><th className={table.th}>Kind</th><th className={table.th}>Take</th><th className={table.th}>Format</th><th className={`${table.th} text-right`}>Size</th><th className={table.th}>Status</th></tr></thead>
          <tbody>
            {rows.map((m) => (
              <tr key={m.id} className={table.row}>
                <td className={table.td}>{m.name}{m.assetVersion > 1 && <span className="text-ink-faint"> v{m.assetVersion}</span>}<span className="block truncate text-[11px] text-ink-faint" title={m.uri}>{m.uri}</span></td>
                <td className={table.td}>{kindLabel(m.kind)}</td>
                <td className={cx(table.td, !m.takeLabel && m.kind === "CameraOriginal" && "text-warn")}>{m.takeLabel ?? (m.kind === "CameraOriginal" ? "unlinked" : "—")}</td>
                <td className={cx(table.td, "text-ink-muted")}>{[m.codec, m.resolution, m.frameRate && `${m.frameRate} fps`].filter(Boolean).join(" · ") || "—"}</td>
                <td className={table.num}>{bytes(m.sizeBytes)}</td>
                <td className={table.td}><Badge tone={m.status === "Verified" ? "ok" : m.status === "Missing" ? "danger" : "neutral"}>{m.status}</Badge></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {ingest && <IngestDrawer onClose={() => setIngest(false)} />}
    </div>
  );
}

/** Accepts JSON (array of entries) or CSV with a header row: name,uri,kind,slate,take,camera,codec,resolution,frameRate,sizeBytes,checksum */
function parseManifest(text: string): ManifestEntry[] {
  const t = text.trim();
  if (t.startsWith("[")) return JSON.parse(t) as ManifestEntry[];
  const [head, ...lines] = t.split(/\r?\n/).filter(Boolean);
  const cols = (head ?? "").split(",").map((c) => c.trim());
  return lines.map((l) => {
    const v = l.split(",").map((c) => c.trim());
    const o: Record<string, unknown> = {};
    cols.forEach((c, i) => { if (v[i]) o[c] = ["take", "sizeBytes", "durationFrames"].includes(c) ? Number(v[i]) : v[i]; });
    return o as unknown as ManifestEntry;
  });
}

function IngestDrawer({ onClose }: { onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [text, setText] = useState("name,uri,slate,take,camera,codec\nA001C010_250114.mov,s3://dailies/A001/A001C010.mov,12A,3,A,ARRIRAW");
  const [result, setResult] = useState<ManifestIngestResult | null>(null);
  const [parseError, setParseError] = useState<string | null>(null);
  return (
    <Drawer title="Ingest media manifest" onClose={onClose} footer={<><Button onClick={onClose}>Close</Button><Button variant="primary" disabled={act.busy} onClick={async () => {
      setParseError(null);
      let entries: ManifestEntry[];
      try { entries = parseManifest(text); } catch (e) { setParseError((e as Error).message); return; }
      setResult((await act.run(() => client.ingestManifest(pid, entries), "Manifest ingested")) ?? null);
    }}>Ingest</Button></>}>
      <p className="text-[12px] text-ink-muted">Paste a JSON array or CSV. Files are not transferred: only references, metadata and checksums are recorded. Entries with slate and take are linked to the logged take.</p>
      <ErrorBanner error={act.error ?? parseError} onDismiss={() => { act.clear(); setParseError(null); }} />
      <Field label="Manifest"><TextArea className="min-h-60 font-mono text-[11px]" value={text} onChange={(e) => setText(e.target.value)} /></Field>
      {result && (
        <div className="space-y-1 border border-line p-3 text-[12px]">
          <p>{result.created} created · {result.linkedToTakes} linked to takes · {result.duplicates} duplicates skipped</p>
          {result.unmatched.map((u) => <p key={u} className="text-warn">{u}</p>)}
        </div>
      )}
    </Drawer>
  );
}
