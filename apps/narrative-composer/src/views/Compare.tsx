import { useEffect, useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { Badge, EmptyState, ErrorBanner, PageHeader, Select, formatDuration, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

const changeTone = { same: "neutral", moved: "accent", only_in_a: "warn", only_in_b: "ok" } as const;
const changeLabel = { same: "same position", moved: "moved", only_in_a: "only in A", only_in_b: "only in B" } as const;

/** Compare alternative presentations side by side (spec §5 Compare mode; decision overload → compare and restore, §9). */
export function CompareView() {
  const { pid, revision } = useComposer();
  const versions = useAsync(() => client.versions(pid), [pid, revision]);
  const [a, setA] = useState("");
  const [b, setB] = useState("");
  useEffect(() => {
    const v = versions.data ?? [];
    if (!a && v[0]) setA(v[0].id);
    if (!b && v[1]) setB(v[1].id);
  }, [versions.data, a, b]);
  const result = useAsync(() => (a && b && a !== b ? client.compare(pid, a, b) : Promise.resolve(null)), [pid, a, b, revision]);
  const label = (id: string) => versions.data?.find((v) => v.id === id)?.label ?? "";

  return (
    <div>
      <PageHeader title="Compare" description="See how two narrative versions differ, by the identity of what they place rather than by text." />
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
        <ErrorBanner error={result.error ?? versions.error} />
        {(versions.data?.length ?? 0) < 2 ? <EmptyState title="You need two versions to compare">Branch a version from Structure.</EmptyState> : result.data && (
          <>
            <p className="text-sm text-ink-muted">Runtime: A {formatDuration(result.data.runtimeA)} · B {formatDuration(result.data.runtimeB)}</p>
            <table className="w-full border-collapse overflow-hidden rounded-lg border border-line bg-surface text-sm">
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
