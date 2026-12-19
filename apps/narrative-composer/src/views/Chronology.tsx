import { useState } from "react";
import { client, type Certainty, type RelationStrength } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, IconButton, KindTag, PageHeader, Select, TextInput, cx, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

/**
 * Fictional chronology (spec §6), independent of audience order. The list order is a display aid;
 * PRECEDES relations are the semantics, and strict ones must stay acyclic.
 */
export function ChronologyView() {
  const { pid, canEdit, revision, changed, select, selection } = useComposer();
  const announce = useAnnounce();
  const chrono = useAsync(() => client.chronology(pid), [pid, revision]);
  const [title, setTitle] = useState("");
  const [when, setWhen] = useState("");
  const [certainty, setCertainty] = useState<Certainty>("Known");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [strength, setStrength] = useState<RelationStrength>("Strict");
  const [error, setError] = useState<unknown>(null);

  const events = chrono.data?.events ?? [];
  const byId = new Map(events.map((e) => [e.id, e]));
  const inCycle = new Set(chrono.data?.inCycle ?? []);
  const run = async (fn: () => Promise<unknown>, msg: string) => { try { await fn(); announce(msg); changed(); } catch (e) { setError(e); } };

  const moveTo = (idx: number, target: number) => {
    const ev = events[idx];
    if (!ev || target < 0 || target >= events.length) return;
    const others = events.filter((e) => e.id !== ev.id);
    const after = target === 0 ? null : others[target - 1]!.id;
    void run(() => client.moveEvent(pid, ev.id, after, ev.version), `Moved “${ev.title}” to chronology position ${target + 1}`);
  };

  const order = chrono.data?.possibleOrder ?? [];
  const disagrees = order.length === events.length && order.some((id, i) => events[i]?.id !== id);

  return (
    <div>
      <PageHeader title="Chronology" description="What happens, and when, in the story world. Unknown dates, simultaneity and deliberate ambiguity are allowed." />
      <div className="grid gap-6 p-6 lg:grid-cols-[1fr_340px]">
        <section className="space-y-3" aria-labelledby="events-h">
          <h2 id="events-h" className="section-label">Story events</h2>
          <ErrorBanner error={error ?? chrono.error} onDismiss={() => setError(null)} />
          {inCycle.size > 0 && <p role="alert" className="text-sm text-danger">⚠ {inCycle.size} event(s) sit in a strict precedence cycle.</p>}
          {disagrees && (
            <p className="rounded-md bg-warn-soft px-3 py-2 text-sm text-warn">
              The displayed order disagrees with the PRECEDES constraints. One possible consistent order:{" "}
              {order.map((id) => byId.get(id)?.title).join(" → ")}
            </p>
          )}
          {events.length === 0 ? <EmptyState title="No story events yet">Add one below, or promote an idea from the Inbox.</EmptyState> : (
            <ol className="space-y-1.5">
              {events.map((e, idx) => (
                <li key={e.id} className={cx("flex items-center gap-2 rounded-lg border bg-surface px-3 py-2", selection?.id === e.id ? "border-accent ring-1 ring-accent" : "border-line")}
                  onKeyDown={(k) => { if (canEdit && k.altKey && k.key === "ArrowUp") { k.preventDefault(); moveTo(idx, idx - 1); } if (canEdit && k.altKey && k.key === "ArrowDown") { k.preventDefault(); moveTo(idx, idx + 1); } }}>
                  <span className="w-6 text-right font-mono text-xs text-ink-faint">E{idx + 1}</span>
                  <button className="min-w-0 flex-1 text-left" onClick={() => select({ id: e.id, type: "StoryEvent" })}>
                    <div className="flex flex-wrap items-center gap-2">
                      <KindTag kind="event" />
                      <span className="font-medium">{e.title}</span>
                      {e.earliestLabel && <Badge>{e.earliestLabel}{e.latestLabel && e.latestLabel !== e.earliestLabel ? ` – ${e.latestLabel}` : ""}</Badge>}
                      {e.certainty !== "Known" && <Badge tone="warn">? {e.certainty}</Badge>}
                      {inCycle.has(e.id) && <Badge tone="danger">cycle</Badge>}
                    </div>
                  </button>
                  {canEdit && (
                    <span className="flex">
                      <IconButton label={`Move ${e.title} earlier`} disabled={idx === 0} onClick={() => moveTo(idx, idx - 1)}>↑</IconButton>
                      <IconButton label={`Move ${e.title} later`} disabled={idx === events.length - 1} onClick={() => moveTo(idx, idx + 1)}>↓</IconButton>
                    </span>
                  )}
                </li>
              ))}
            </ol>
          )}
          {canEdit && (
            <form className="flex flex-wrap gap-2" onSubmit={(e) => {
              e.preventDefault();
              if (title.trim()) void run(() => client.createEvent(pid, { title: title.trim(), earliestLabel: when || undefined, certainty, afterEventId: events.at(-1)?.id ?? null }).then(() => { setTitle(""); setWhen(""); }), "Event added");
            }}>
              <TextInput className="!w-auto flex-1" aria-label="Event title" placeholder="New story event, e.g. Father disappears" value={title} onChange={(e) => setTitle(e.target.value)} />
              <TextInput className="!w-40" aria-label="When (free text)" placeholder="When? (optional)" value={when} onChange={(e) => setWhen(e.target.value)} />
              <Select className="!w-40" aria-label="Certainty" value={certainty} onChange={(e) => setCertainty(e.target.value as Certainty)}>
                {(["Known", "Approximate", "Unknown", "Disputed", "DeliberatelyAmbiguous"] as const).map((c) => <option key={c}>{c}</option>)}
              </Select>
              <Button type="submit" variant="primary" disabled={!title.trim()}>Add event</Button>
            </form>
          )}
        </section>

        <section className="space-y-3" aria-labelledby="precedes-h">
          <h2 id="precedes-h" className="section-label">Precedence constraints</h2>
          <p className="text-xs text-ink-muted">Only add the constraints the story needs. Strict edges must not form cycles; use “ambiguous” for deliberate contradictions.</p>
          <ul className="space-y-1 text-sm">
            {(chrono.data?.precedes ?? []).map((r) => (
              <li key={r.id} className="flex items-center gap-2 border border-line bg-surface px-2 py-1">
                <span className="flex-1">{byId.get(r.sourceId)?.title ?? "?"} <span className="text-ink-faint">→</span> {byId.get(r.targetId)?.title ?? "?"}</span>
                {r.strength !== "Strict" && <Badge tone="warn">{r.strength}</Badge>}
                {canEdit && <IconButton label="Remove constraint" onClick={() => run(() => client.retireRelation(pid, r.id, r.version), "Constraint removed")}>✕</IconButton>}
              </li>
            ))}
          </ul>
          {canEdit && events.length >= 2 && (
            <form className="space-y-2 rounded-lg border border-line bg-surface p-3" onSubmit={(e) => {
              e.preventDefault();
              void run(() => client.createRelation(pid, { type: "PRECEDES", sourceId: from, targetId: to, strength }).then(() => { setFrom(""); setTo(""); }), "Constraint added");
            }}>
              <Select aria-label="Earlier event" value={from} onChange={(e) => setFrom(e.target.value)}>
                <option value="">Earlier event…</option>
                {events.map((e) => <option key={e.id} value={e.id}>{e.title}</option>)}
              </Select>
              <Select aria-label="Later event" value={to} onChange={(e) => setTo(e.target.value)}>
                <option value="">…happens before</option>
                {events.filter((e) => e.id !== from).map((e) => <option key={e.id} value={e.id}>{e.title}</option>)}
              </Select>
              <Select aria-label="Strength" value={strength} onChange={(e) => setStrength(e.target.value as RelationStrength)}>
                <option value="Strict">Strict</option><option value="NonStrict">Non-strict</option><option value="Ambiguous">Ambiguous</option>
              </Select>
              <Button type="submit" className="w-full justify-center" disabled={!from || !to}>Add constraint</Button>
            </form>
          )}
        </section>
      </div>
    </div>
  );
}
