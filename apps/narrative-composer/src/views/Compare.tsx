import { useEffect, useState } from "react";
import { client, downloadCsv } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, PageHeader, Select, formatDuration, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

const changeTone = { same: "neutral", moved: "accent", only_in_a: "warn", only_in_b: "ok" } as const;
const changeLabel = { same: "same position", moved: "moved", only_in_a: "only in A", only_in_b: "only in B" } as const;

/** Compare alternative presentations side by side with branch/restore actions (spec §5, §9). */
export function CompareView() {
  const { pid, canEdit, revision, changed, setVersionId } = useComposer();
  const announce = useAnnounce();
  const versions = useAsync(() => client.versions(pid), [pid, revision]);
  const [a, setA] = useState("");
  const [b, setB] = useState("");
  const [error, setError] = useState<unknown>(null);
  useEffect(() => {
    const v = versions.data ?? [];
    if (!a && v[0]) setA(v[0].id);
    if (!b && v[1]) setB(v[1].id);
  }, [versions.data, a, b]);
  const result = useAsync(() => (a && b && a !== b ? client.compare(pid, a, b) : Promise.resolve(null)), [pid, a, b, revision]);
  const label = (id: string) => versions.data?.find((v) => v.id === id)?.label ?? "";

  const restoreAsBranch = async (sourceId: string) => {
    try {
      const created = await client.branch(pid, sourceId, `${label(sourceId)} (restored)`);
      setVersionId(created.id);
      announce(`Created new draft branch from “${label(sourceId)}”`);
      changed();
    } catch (e) { setError(e); }
  };

  return (
    <div>
      <PageHeader
        title="Compare"
        description="See how two narrative versions differ by identity, and branch either version to restore or continue editing."
        actions={
          result.data && (
            <>
              {canEdit && a && <Button size="sm" onClick={() => restoreAsBranch(a)}>Restore A as draft</Button>}
              {canEdit && b && <Button size="sm" onClick={() => restoreAsBranch(b)}>Restore B as draft</Button>}
              <Button size="sm" onClick={() => downloadCsv("narrative-compare.csv", [
                ["Item", `#A (${label(a)})`, `#B (${label(b)})`, "Change"],
                ...result.data!.entries.map((e) => [e.title, e.positionA == null ? "" : e.positionA + 1, e.positionB == null ? "" : e.positionB + 1, e.change]),
              ])}>Export CSV</Button>
            </>
          )
        }
      />
      <div className="space-y-4 p-6">
        <div className="flex flex-wrap items-center gap-2">
          <Select aria-label="Version A" className="!w-64" value={a} onChange={(e) => setA(e.target.value)}>
            {(versions.data ?? []).map((v) => <option key={v.id} value={v.id}>A: {v.label}</option>)}
          </Select>
          <span className="text-ink-faint">vs</span>
          <Select aria-label="Version B" className="!w-64" value={b} onChange={(e) => setB(e.target.value)}>
            {(versions.data ?? []).map((v) => <option key={v.id} value={v.id}>B: {v.label}</option>)}
          </Select>
        </div>
        <ErrorBanner error={error ?? result.error ?? versions.error} onDismiss={() => setError(null)} />
        {(versions.data?.length ?? 0) < 2 ? <EmptyState title="You need two versions to compare">Branch a version from Structure.</EmptyState> : result.data && (
          <>
            <p className="text-sm text-ink-muted">Runtime: A {formatDuration(result.data.runtimeA)} · B {formatDuration(result.data.runtimeB)}</p>
            <table className="w-full border-collapse overflow-hidden border border-line bg-surface text-sm">
              <caption className="sr-only">Comparison of {label(a)} and {label(b)}</caption>
              <thead className="bg-sunken text-left text-xs text-ink-muted">
                <tr><th className="px-3 py-2">Item</th><th className="px-3 py-2">#A ({label(a)})</th><th className="px-3 py-2">#B ({label(b)})</th><th className="px-3 py-2">Change</th></tr>
              </thead>
              <tbody>
                {result.data.entries.map((e) => (
                  <tr key={e.key} className="border-t border-line">
                    <td className="px-3 py-2">{e.title}</td>
                    <td className="px-3 py-2 font-mono">{e.positionA == null ? "—" : e.positionA + 1}</td>
                    <td className="px-3 py-2 font-mono">{e.positionB == null ? "—" : e.positionB + 1}</td>
                    <td className="px-3 py-2"><Badge tone={changeTone[e.change]}>{changeLabel[e.change]}</Badge></td>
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
