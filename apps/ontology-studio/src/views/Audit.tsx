import { Fragment, useEffect, useState } from "react";
import { client, downloadCsv, downloadJson, type ObjectType } from "@filmos/ontology-sdk";
import { Button, ErrorBanner, PageHeader, Select, TextInput, formatTime, useAsync } from "@filmos/design-system";
import { useStudio } from "../context";

const OBJECT_TYPES: ObjectType[] = [
  "Idea",
  "StoryEvent",
  "Scene",
  "Character",
  "Sequence",
  "NarrativeVersion",
  "NarrativeItem",
  "ScreenplayRevision",
  "Requirement",
  "Shot",
  "Resource",
  "Take",
  "MediaAsset",
];

export function AuditView() {
  const { pid, revision, inspect } = useStudio();
  const [actionFilter, setActionFilter] = useState("");
  const [debouncedAction, setDebouncedAction] = useState("");
  const [objectType, setObjectType] = useState("");
  const [search, setSearch] = useState("");
  const [expanded, setExpanded] = useState<Set<number>>(() => new Set());

  useEffect(() => {
    const t = setTimeout(() => setDebouncedAction(actionFilter.trim()), 250);
    return () => clearTimeout(t);
  }, [actionFilter]);

  const audit = useAsync(
    () => client.audit(pid, { action: debouncedAction || undefined, objectType: objectType || undefined, limit: 300 }),
    [pid, revision, debouncedAction, objectType],
  );

  const rows = (audit.data ?? []).filter((a) => {
    if (!search.trim()) return true;
    const q = search.trim().toLowerCase();
    return (
      a.action.toLowerCase().includes(q)
      || (a.actorName ?? "system").toLowerCase().includes(q)
      || (a.objectType ?? "").toLowerCase().includes(q)
      || (a.objectId ?? "").toLowerCase().includes(q)
      || (a.correlationId ?? "").toLowerCase().includes(q)
      || JSON.stringify(a.changes ?? "").toLowerCase().includes(q)
    );
  });

  const toggle = (id: number) =>
    setExpanded((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const exportCsv = () => {
    const csvRows = rows.map((a) => [
      a.id, a.at, a.actorName ?? "system", a.action, a.objectType ?? "", a.objectId ?? "",
      a.correlationId ?? "", a.changes != null ? JSON.stringify(a.changes) : "",
    ]);
    downloadCsv("audit-log.csv", [["ID", "Timestamp", "Actor", "Action", "Object Type", "Object ID", "Correlation ID", "Changes JSON"], ...csvRows]);
  };

  return (
    <div>
      <PageHeader title="Audit" description="Who did what, when, and under which correlation ID. Script text is never recorded here."
        actions={
          <>
            <Button onClick={exportCsv} disabled={rows.length === 0}>Export CSV</Button>
            <Button onClick={() => downloadJson("audit-log.json", rows)} disabled={rows.length === 0}>Export JSON</Button>
          </>
        } />
      <div className="space-y-4 p-6">
        <div className="flex flex-wrap items-center gap-2">
          <TextInput aria-label="Filter by action" className="!w-52 font-mono text-xs" placeholder="Action prefix (e.g. scene.)…" value={actionFilter} onChange={(e) => setActionFilter(e.target.value)} />
          <Select aria-label="Filter by object type" className="!w-44" value={objectType} onChange={(e) => setObjectType(e.target.value)}>
            <option value="">All object types</option>
            {OBJECT_TYPES.map((t) => <option key={t}>{t}</option>)}
          </Select>
          <TextInput aria-label="Search audit log" className="min-w-52 flex-1" placeholder="Filter actor, correlation ID, or payload…" value={search} onChange={(e) => setSearch(e.target.value)} />
          {(actionFilter || objectType || search) && (
            <Button size="sm" variant="ghost" onClick={() => { setActionFilter(""); setObjectType(""); setSearch(""); }}>Clear</Button>
          )}
          <span className="text-xs text-ink-muted tabular-nums">{rows.length} entr{rows.length === 1 ? "y" : "ies"}</span>
        </div>
        <ErrorBanner error={audit.error} />
        <table className="w-full overflow-hidden rounded-lg border border-line bg-surface text-sm">
          <thead className="bg-sunken text-left text-xs text-ink-muted">
            <tr>
              <th className="px-3 py-2">When</th>
              <th className="px-3 py-2">Actor</th>
              <th className="px-3 py-2">Action</th>
              <th className="px-3 py-2">Object</th>
              <th className="px-3 py-2">Correlation</th>
              <th className="px-3 py-2 text-right">Details</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((a) => {
              const hasChanges = a.changes != null && (typeof a.changes !== "object" || Object.keys(a.changes as Record<string, unknown>).length > 0);
              const isOpen = expanded.has(a.id);
              return (
                <Fragment key={a.id}>
                  <tr className="border-t border-line align-top">
                    <td className="px-3 py-1.5 text-xs">{formatTime(a.at)}</td>
                    <td className="px-3 py-1.5 text-xs">{a.actorName ?? "system"}</td>
                    <td className="px-3 py-1.5 font-mono text-xs">{a.action}</td>
                    <td className="px-3 py-1.5 text-xs">{a.objectId ? <button className="font-mono hover:underline" onClick={() => inspect(a.objectId!)}>{a.objectType ?? "object"} {a.objectId.slice(0, 8)}</button> : "—"}</td>
                    <td className="px-3 py-1.5 font-mono text-[11px] text-ink-muted">{a.correlationId?.slice(0, 12)}</td>
                    <td className="px-3 py-1.5 text-right">
                      {hasChanges ? (
                        <button type="button" aria-expanded={isOpen} className="text-xs text-accent hover:underline" onClick={() => toggle(a.id)}>
                          {isOpen ? "Hide JSON" : "View JSON"}
                        </button>
                      ) : <span className="text-xs text-ink-faint">—</span>}
                    </td>
                  </tr>
                  {isOpen && hasChanges && (
                    <tr className="border-t border-line bg-sunken/50">
                      <td colSpan={6} className="px-3 py-2">
                        <pre className="max-h-60 overflow-auto font-mono text-[11px] text-ink-muted">{JSON.stringify(a.changes, null, 2)}</pre>
                      </td>
                    </tr>
                  )}
                </Fragment>
              );
            })}
            {rows.length === 0 && (
              <tr><td colSpan={6} className="px-3 py-6 text-center text-xs text-ink-muted">No matching audit entries.</td></tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
