import { useState } from "react";
import { client, downloadCsv, parseCsv, type ManifestEntry, type ManifestIngestResult, type MediaAsset, type MediaKind } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, Tabs, TextArea, TextInput, cx, table, useAction, useAsync, useProduct } from "@filmos/design-system";

const KINDS: MediaKind[] = ["CameraOriginal", "Proxy", "Audio", "Vfx", "Graphics", "Music", "EditExport", "Master"];
const STATUSES: MediaAsset["status"][] = ["Registered", "Verified", "Missing", "Archived"];
const kindLabel = (k: string) => k.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase();
const bytes = (n: number | null) => (n == null ? "—" : n >= 1e9 ? `${(n / 1e9).toFixed(1)} GB` : `${(n / 1e6).toFixed(0)} MB`);

export function MediaView() {
  const { pid, revision, canEdit } = useProduct();
  const [kind, setKind] = useState<MediaKind | "all">("all");
  const media = useAsync(() => client.mediaAssets(pid), [pid, revision]);
  const [ingest, setIngest] = useState(false);
  const [editing, setEditing] = useState<MediaAsset | "new" | null>(null);
  const all = media.data ?? [];
  const rows = all.filter((m) => kind === "all" || m.kind === kind);
  const counts = new Map<string, number>();
  for (const m of all) counts.set(m.kind, (counts.get(m.kind) ?? 0) + 1);
  const proxySource = (id: string | null) => all.find((x) => x.id === id)?.name;

  const exportCsv = () => {
    const csvRows = rows.map((m) => [
      m.name, m.kind, m.uri, m.checksum ?? "", m.codec ?? "", m.resolution ?? "", m.frameRate ?? "",
      m.durationFrames ?? "", m.sizeBytes ?? "", m.takeLabel ?? "", m.shotNumber ?? "", proxySource(m.proxyOfId) ?? "", m.assetVersion, m.status,
    ]);
    downloadCsv("media-assets.csv", [["Name", "Kind", "URI", "Checksum", "Codec", "Resolution", "Frame Rate", "Duration Frames", "Size Bytes", "Take", "Shot", "Proxy Of", "Version", "Status"], ...csvRows]);
  };

  return (
    <div>
      <PageHeader title="Media" description="Storage references with checksums. Camera originals link to the take they record; proxies link to their source."
        actions={
          <>
            <Button onClick={exportCsv} disabled={rows.length === 0}>Export CSV</Button>
            {canEdit && <Button onClick={() => setEditing("new")}>Register media</Button>}
            {canEdit && <Button variant="primary" onClick={() => setIngest(true)}>Ingest manifest</Button>}
          </>
        } />
      <div className="space-y-4 p-6">
        <ErrorBanner error={media.error} />
        <Tabs label="Kind" value={kind} onChange={setKind} options={[{ id: "all" as const, label: `all (${all.length})` }, ...KINDS.filter((k) => counts.has(k)).map((k) => ({ id: k, label: `${kindLabel(k)} (${counts.get(k)})` }))]} />
        <table className={table.wrap}>
          <thead className={table.head}>
            <tr>
              <th className={table.th}>Name</th>
              <th className={table.th}>Kind</th>
              <th className={table.th}>Take / Lineage</th>
              <th className={table.th}>Format</th>
              <th className={`${table.th} text-right`}>Size</th>
              <th className={table.th}>Status</th>
              {canEdit && <th className={table.th}><span className="sr-only">Actions</span></th>}
            </tr>
          </thead>
          <tbody>
            {rows.map((m) => (
              <tr key={m.id} className={table.row}>
                <td className={table.td}>
                  {m.name}{m.assetVersion > 1 && <span className="text-ink-faint"> v{m.assetVersion}</span>}
                  <span className="block truncate text-[11px] text-ink-faint" title={m.uri}>{m.uri}</span>
                  {m.checksum && <span className="block truncate font-mono text-[10px] text-ink-faint">{m.checksum}</span>}
                </td>
                <td className={table.td}>{kindLabel(m.kind)}</td>
                <td className={cx(table.td, !m.takeLabel && m.kind === "CameraOriginal" && "text-warn")}>
                  {m.takeLabel ?? (m.kind === "CameraOriginal" ? "unlinked" : "—")}
                  {m.shotNumber && <span className="block text-[11px] text-ink-faint">shot {m.shotNumber}</span>}
                  {m.proxyOfId && <span className="block text-[11px] text-ink-muted">proxy of {proxySource(m.proxyOfId) ?? m.proxyOfId.slice(0, 8)}</span>}
                </td>
                <td className={cx(table.td, "text-ink-muted")}>{[m.codec, m.resolution, m.frameRate && `${m.frameRate} fps`].filter(Boolean).join(" · ") || "—"}</td>
                <td className={table.num}>{bytes(m.sizeBytes)}</td>
                <td className={table.td}><Badge tone={m.status === "Verified" ? "ok" : m.status === "Missing" ? "danger" : "neutral"}>{m.status}</Badge></td>
                {canEdit && (
                  <td className={`${table.td} text-right`}>
                    <Button size="sm" variant="ghost" onClick={() => setEditing(m)}>Edit</Button>
                  </td>
                )}
              </tr>
            ))}
            {rows.length === 0 && (
              <tr><td colSpan={canEdit ? 7 : 6} className="px-4 py-6 text-center text-[12px] text-ink-faint">No media assets registered.</td></tr>
            )}
          </tbody>
        </table>
      </div>
      {ingest && <IngestDrawer onClose={() => setIngest(false)} />}
      {editing && <MediaDrawer asset={editing === "new" ? null : editing} allAssets={all} onClose={() => setEditing(null)} />}
    </div>
  );
}

function MediaDrawer({ asset, allAssets, onClose }: { asset: MediaAsset | null; allAssets: MediaAsset[]; onClose: () => void }) {
  const { pid } = useProduct();
  const takes = useAsync(() => client.takes(pid), [pid]);
  const shots = useAsync(() => client.shots(pid), [pid]);
  const act = useAction();
  const [f, setF] = useState({
    name: asset?.name ?? "",
    kind: (asset?.kind ?? "CameraOriginal") as MediaKind,
    uri: asset?.uri ?? "",
    checksum: asset?.checksum ?? "",
    codec: asset?.codec ?? "",
    resolution: asset?.resolution ?? "",
    frameRate: asset?.frameRate ?? "",
    durationFrames: asset?.durationFrames != null ? String(asset.durationFrames) : "",
    sizeBytes: asset?.sizeBytes != null ? String(asset.sizeBytes) : "",
    assetVersion: String(asset?.assetVersion ?? 1),
    status: (asset?.status ?? "Registered") as MediaAsset["status"],
    takeId: asset?.takeId ?? "",
    shotId: asset?.shotId ?? "",
    proxyOfId: asset?.proxyOfId ?? "",
  });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const save = async () => {
    const body = {
      name: f.name.trim(),
      kind: f.kind,
      uri: f.uri.trim(),
      checksum: f.checksum || undefined,
      codec: f.codec || undefined,
      resolution: f.resolution || undefined,
      frameRate: f.frameRate || undefined,
      durationFrames: f.durationFrames.trim() ? Number(f.durationFrames) : undefined,
      sizeBytes: f.sizeBytes.trim() ? Number(f.sizeBytes) : undefined,
      assetVersion: Number(f.assetVersion) || 1,
      status: f.status,
      takeId: f.takeId || undefined,
      shotId: f.shotId || undefined,
      proxyOfId: f.proxyOfId || undefined,
    };
    const r = await act.run(
      () => asset
        ? client.updateMedia(pid, asset.id, { ...body, expectedVersion: asset.version })
        : client.createMedia(pid, body),
      asset ? "Media asset updated" : "Media asset registered",
    );
    if (r) onClose();
  };

  return (
    <Drawer title={asset ? `Edit ${asset.name}` : "Register media asset"} onClose={onClose} footer={
      <>
        <Button onClick={onClose}>Cancel</Button>
        <Button variant="primary" disabled={act.busy || !f.name.trim() || !f.uri.trim()} onClick={save}>Save</Button>
      </>
    }>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <Field label="Name"><TextInput value={f.name} onChange={set("name")} placeholder="e.g. A001C010_250114.mov" /></Field>
      <Field label="Storage URI" hint="Absolute storage reference (https, s3, gs, azure, smb, nfs, or file).">
        <TextInput className="font-mono" value={f.uri} onChange={set("uri")} placeholder="s3://dailies/A001/A001C010.mov" />
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Kind">
          <Select value={f.kind} onChange={(e) => setF({ ...f, kind: e.target.value as MediaKind })}>
            {KINDS.map((k) => <option key={k} value={k}>{kindLabel(k)}</option>)}
          </Select>
        </Field>
        <Field label="Status">
          <Select value={f.status} onChange={(e) => setF({ ...f, status: e.target.value as MediaAsset["status"] })}>
            {STATUSES.map((s) => <option key={s}>{s}</option>)}
          </Select>
        </Field>
        <Field label="Codec"><TextInput value={f.codec} onChange={set("codec")} placeholder="ARRIRAW / ProRes 422 HQ" /></Field>
        <Field label="Resolution"><TextInput value={f.resolution} onChange={set("resolution")} placeholder="4096x2160" /></Field>
        <Field label="Frame rate"><TextInput value={f.frameRate} onChange={set("frameRate")} placeholder="23.976" /></Field>
        <Field label="Asset version"><TextInput type="number" min={1} value={f.assetVersion} onChange={set("assetVersion")} /></Field>
        <Field label="Duration (frames)"><TextInput type="number" min={0} value={f.durationFrames} onChange={set("durationFrames")} /></Field>
        <Field label="Size (bytes)"><TextInput type="number" min={0} value={f.sizeBytes} onChange={set("sizeBytes")} /></Field>
      </div>
      <Field label="Checksum"><TextInput className="font-mono" value={f.checksum} onChange={set("checksum")} placeholder="sha256:…" /></Field>
      <Field label="Linked take" hint="Links camera original or audio directly to a logged take.">
        <Select value={f.takeId} onChange={set("takeId")}>
          <option value="">— none —</option>
          {(takes.data ?? []).map((t) => <option key={t.id} value={t.id}>{t.slate}-{t.takeNumber}{t.camera} (shot {t.shotNumber}{t.sceneNumber ? ` · sc. ${t.sceneNumber}` : ""})</option>)}
        </Select>
      </Field>
      <Field label="Linked shot">
        <Select value={f.shotId} onChange={set("shotId")}>
          <option value="">— none —</option>
          {(shots.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.sceneNumber ? `Sc. ${s.sceneNumber} · ` : ""}Shot {s.number} — {s.description.slice(0, 48)}</option>)}
        </Select>
      </Field>
      <Field label="Proxy of (master lineage)" hint="If this is a proxy or render derivative, pick its source asset.">
        <Select value={f.proxyOfId} onChange={set("proxyOfId")}>
          <option value="">— none —</option>
          {allAssets.filter((m) => m.id !== asset?.id).map((m) => <option key={m.id} value={m.id}>{m.name} ({kindLabel(m.kind)})</option>)}
        </Select>
      </Field>
    </Drawer>
  );
}

/** Accepts JSON (array of entries) or RFC-4180 CSV with a header row: name,uri,kind,slate,take,camera,codec,resolution,frameRate,sizeBytes,checksum */
function parseManifest(text: string): ManifestEntry[] {
  const t = text.trim();
  if (!t) throw new Error("Manifest is empty.");
  if (t.startsWith("[")) {
    const parsed = JSON.parse(t);
    if (!Array.isArray(parsed)) throw new Error("JSON manifest must be an array.");
    return parsed as ManifestEntry[];
  }
  const rows = parseCsv(t);
  if (rows.length < 2) throw new Error("CSV manifest needs a header row and at least one data row.");
  const [head, ...lines] = rows;
  const cols = head!.map((c) => c.trim());
  const numericCols = new Set(["take", "sizeBytes", "durationFrames"]);
  return lines.map((v) => {
    const o: Record<string, unknown> = {};
    cols.forEach((c, i) => {
      const val = (v[i] ?? "").trim();
      if (val) o[c] = numericCols.has(c) ? Number(val) : val;
    });
    return o as unknown as ManifestEntry;
  });
}

function IngestDrawer({ onClose }: { onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const [text, setText] = useState("name,uri,slate,take,camera,codec\nA001C010_250114.mov,s3://dailies/A001/A001C010.mov,12A,3,A,ARRIRAW");
  const [result, setResult] = useState<ManifestIngestResult | null>(null);
  const [parseError, setParseError] = useState<string | null>(null);

  const onFile = async (file: File | undefined) => {
    if (!file) return;
    setParseError(null);
    setText(await file.text());
  };

  return (
    <Drawer title="Ingest media manifest" onClose={onClose} footer={<><Button onClick={onClose}>Close</Button><Button variant="primary" disabled={act.busy} onClick={async () => {
      setParseError(null);
      let entries: ManifestEntry[];
      try { entries = parseManifest(text); } catch (e) { setParseError((e as Error).message); return; }
      setResult((await act.run(() => client.ingestManifest(pid, entries), "Manifest ingested")) ?? null);
    }}>Ingest</Button></>}>
      <p className="text-[12px] text-ink-muted">Upload or paste a JSON array or RFC-4180 CSV. Files are not transferred: only references, metadata and checksums are recorded. Entries with slate and take are linked to the logged take.</p>
      <ErrorBanner error={act.error ?? parseError} onDismiss={() => { act.clear(); setParseError(null); }} />
      <Field label="Upload manifest file (.csv or .json)">
        <input type="file" accept=".csv,.json,.txt" className="text-[12px]" onChange={(e) => void onFile(e.target.files?.[0])} />
      </Field>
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
