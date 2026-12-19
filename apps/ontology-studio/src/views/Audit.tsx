import { client } from "@filmos/ontology-sdk";
import { ErrorBanner, PageHeader, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

export function AuditView() {
  const { pid, revision, inspect } = useStudio();
  const audit = useAsync(() => client.audit(pid, undefined, 300), [pid, revision]);
  return (
    <div>
      <PageHeader title="Audit" description="Who did what, when, and under which correlation ID. Script text is never recorded here." />
      <div className="p-6">
        <ErrorBanner error={audit.error} />
        <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
          <thead className="bg-sunken text-left text-xs text-ink-muted"><tr><th className="px-3 py-2">When</th><th className="px-3 py-2">Actor</th><th className="px-3 py-2">Action</th><th className="px-3 py-2">Object</th><th className="px-3 py-2">Correlation</th></tr></thead>
          <tbody>
            {(audit.data ?? []).map((a) => (
              <tr key={a.id} className="border-t border-line align-top">
                <td className="px-3 py-1.5 text-xs">{formatTime(a.at)}</td>
                <td className="px-3 py-1.5 text-xs">{a.actorName ?? "system"}</td>
                <td className="px-3 py-1.5 font-mono text-xs">{a.action}</td>
                <td className="px-3 py-1.5 text-xs">{a.objectId ? <button className="font-mono hover:underline" onClick={() => inspect(a.objectId!)}>{a.objectType ?? "object"} {a.objectId.slice(0, 8)}</button> : "—"}</td>
                <td className="px-3 py-1.5 font-mono text-[11px] text-ink-muted">{a.correlationId?.slice(0, 12)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
