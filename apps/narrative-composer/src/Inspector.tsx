import { useEffect, useState } from "react";
import { client, type Certainty, type ObjectDetail, type RelationStrength, type TimePrecision } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, Field, KindTag, Select, TextArea, TextInput, formatTime, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "./context";

const PRECISIONS: TimePrecision[] = ["Unknown", "Era", "Year", "Month", "Day", "PartOfDay", "Hour", "Minute", "Exact", "Relative"];
const CERTAINTIES: Certainty[] = ["Known", "Approximate", "Unknown", "Disputed", "DeliberatelyAmbiguous"];

/** Contextual inspector (spec §7 three-pane workspace): details, temporal/character metadata, keyboard relation editing, provenance. */
export function Inspector() {
  const { pid, selection, revision } = useComposer();
  const detail = useAsync(() => (selection ? client.object(pid, selection.id) : Promise.resolve(null)), [pid, selection?.id, revision]);
  if (!selection) {
    return (
      <div className="p-4 text-sm text-ink-muted">
        <p className="font-medium text-ink">Nothing selected</p>
        <p className="mt-1">Select a card, scene, event or character to see its details, links and source.</p>
      </div>
    );
  }
  if (detail.error) return <div className="p-4"><ErrorBanner error={detail.error} /></div>;
  if (!detail.data) return <p className="p-4 text-sm text-ink-muted">Loading…</p>;
  return <InspectorBody key={detail.data.summary.id + detail.data.summary.updatedAt} d={detail.data} />;
}

function InspectorBody({ d }: { d: ObjectDetail }) {
  const { pid, canEdit, changed, select } = useComposer();
  const announce = useAnnounce();
  const f = d.fields as Record<string, unknown>;
  const [title, setTitle] = useState(String(f.title ?? f.name ?? f.label ?? ""));
  const [text, setText] = useState(String(f.summary ?? f.body ?? f.description ?? "") || "");
  const [heading, setHeading] = useState(String(f.heading ?? ""));
  const [duration, setDuration] = useState(f.estimatedDurationSeconds != null ? String(f.estimatedDurationSeconds) : "");
  // StoryEvent temporal fields
  const [earliestLabel, setEarliestLabel] = useState(String(f.earliestLabel ?? ""));
  const [latestLabel, setLatestLabel] = useState(String(f.latestLabel ?? ""));
  const [earliest, setEarliest] = useState(f.earliest ? String(f.earliest).slice(0, 16) : "");
  const [latest, setLatest] = useState(f.latest ? String(f.latest).slice(0, 16) : "");
  const [precision, setPrecision] = useState<TimePrecision>((f.precision as TimePrecision) ?? "Unknown");
  const [certainty, setCertainty] = useState<Certainty>((f.certainty as Certainty) ?? "Known");
  const [anchorId, setAnchorId] = useState(String(f.relativeAnchorEventId ?? ""));
  // Character rich fields
  const [aliases, setAliases] = useState(Array.isArray(f.aliases) ? (f.aliases as string[]).join(", ") : "");
  const [motivation, setMotivation] = useState(String(f.motivation ?? ""));
  const [arc, setArc] = useState(String(f.arc ?? ""));
  // Keyboard relation builder
  const [addingLink, setAddingLink] = useState(false);
  const [relType, setRelType] = useState("");
  const [relTarget, setRelTarget] = useState("");
  const [relStrength, setRelStrength] = useState<RelationStrength>("Strict");
  const [error, setError] = useState<unknown>(null);

  const scene = useAsync(() => (d.summary.type === "Scene" ? client.scene(pid, d.summary.id) : Promise.resolve(null)), [pid, d.summary.id]);
  const events = useAsync(() => (d.summary.type === "StoryEvent" ? client.events(pid) : Promise.resolve([])), [pid, d.summary.type]);
  const prov = useAsync(() => client.provenance(pid, d.summary.id), [pid, d.summary.id]);
  const relTypes = useAsync(() => (addingLink ? client.relationTypes() : Promise.resolve([])), [addingLink]);
  const allObjects = useAsync(() => (addingLink ? client.objects(pid, { limit: 250 }) : Promise.resolve([])), [pid, addingLink]);

  useEffect(() => { setError(null); }, [d.summary.id]);

  const editable = canEdit && ["Idea", "StoryEvent", "Scene", "Character"].includes(d.summary.type);
  const save = async () => {
    const v = f.version as number;
    try {
      switch (d.summary.type) {
        case "Idea":
          await client.updateIdea(pid, d.summary.id, { title, body: text, certainty, expectedVersion: v });
          break;
        case "StoryEvent":
          await client.updateEvent(pid, d.summary.id, {
            title,
            description: text,
            earliestLabel,
            latestLabel,
            earliest: earliest ? new Date(earliest).toISOString() : undefined,
            latest: latest ? new Date(latest).toISOString() : undefined,
            clearEarliest: !earliest && !!f.earliest,
            clearLatest: !latest && !!f.latest,
            precision,
            certainty,
            relativeAnchorEventId: anchorId || undefined,
            expectedVersion: v,
          });
          break;
        case "Scene":
          await client.updateScene(pid, d.summary.id, {
            title,
            summary: text,
            heading: heading || undefined,
            estimatedDurationSeconds: duration === "" ? undefined : Number(duration),
            expectedVersion: v,
          });
          break;
        case "Character":
          await client.updateCharacter(pid, d.summary.id, {
            name: title,
            aliases: aliases.split(",").map((s) => s.trim()).filter(Boolean),
            description: text,
            motivation,
            arc,
            expectedVersion: v,
          });
          break;
      }
      announce("Saved");
      changed();
    } catch (e) { setError(e); }
  };

  const toggleRetire = async () => {
    const v = f.version as number;
    try {
      if (d.summary.type === "Scene") {
        await client.updateScene(pid, d.summary.id, { status: d.summary.retired ? "Draft" : "Retired", expectedVersion: v });
      } else if (d.summary.type === "StoryEvent") {
        await client.updateEvent(pid, d.summary.id, { status: d.summary.retired ? "Active" : "Retired", expectedVersion: v });
      } else if (d.summary.type === "Idea") {
        await client.updateIdea(pid, d.summary.id, { status: d.summary.status === "Archived" ? "Inbox" : "Archived", expectedVersion: v });
      }
      announce(d.summary.retired ? "Restored" : "Retired");
      changed();
    } catch (e) { setError(e); }
  };

  const validRelTypes = (relTypes.data ?? []).filter((t) => t.sourceTypes.includes(d.summary.type));
  const activeRelDef = validRelTypes.find((t) => t.name === relType);
  const validTargets = (allObjects.data ?? []).filter(
    (o) => o.id !== d.summary.id && (!activeRelDef || activeRelDef.targetTypes.includes(o.type)),
  );

  const createLink = async () => {
    if (!relType || !relTarget) return;
    try {
      await client.createRelation(pid, { type: relType, sourceId: d.summary.id, targetId: relTarget, strength: relStrength });
      setAddingLink(false);
      setRelType("");
      setRelTarget("");
      announce("Link created");
      changed();
    } catch (e) { setError(e); }
  };

  return (
    <div className="space-y-4 p-4 text-sm">
      <div>
        <KindTag kind={d.summary.type === "StoryEvent" ? "event" : d.summary.type.toLowerCase()} />
        <h2 className="text-base font-medium">{d.summary.title}</h2>
        <div className="mt-1 flex flex-wrap gap-1">
          {d.summary.status && <Badge>{d.summary.status}</Badge>}
          {d.summary.retired && <Badge tone="danger">retired</Badge>}
          {prov.data && <Badge tone={prov.data.origin === "imported" ? "accent" : "neutral"}>{prov.data.origin}</Badge>}
        </div>
      </div>
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      {editable ? (
        <form className="space-y-2.5" onSubmit={(e) => { e.preventDefault(); void save(); }}>
          <Field label={d.summary.type === "Character" ? "Name" : "Title"}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} /></Field>
          {d.summary.type === "Scene" && (
            <>
              <Field label="Heading" hint="A label, not identity. Changing it never creates a new scene.">
                <TextInput className="font-mono" value={heading} onChange={(e) => setHeading(e.target.value)} />
              </Field>
              <Field label="Estimated duration (seconds)">
                <TextInput type="number" min={0} placeholder="e.g. 90" value={duration} onChange={(e) => setDuration(e.target.value)} />
              </Field>
            </>
          )}
          {d.summary.type === "Idea" && (
            <Field label="Certainty">
              <Select value={certainty} onChange={(e) => setCertainty(e.target.value as Certainty)}>
                {CERTAINTIES.map((c) => <option key={c} value={c}>{c}</option>)}
              </Select>
            </Field>
          )}
          {d.summary.type === "StoryEvent" && (
            <>
              <div className="grid grid-cols-2 gap-2">
                <Field label="Earliest label"><TextInput value={earliestLabel} placeholder="e.g. Autumn 1999" onChange={(e) => setEarliestLabel(e.target.value)} /></Field>
                <Field label="Latest label"><TextInput value={latestLabel} placeholder="e.g. Winter 1999" onChange={(e) => setLatestLabel(e.target.value)} /></Field>
              </div>
              <div className="grid grid-cols-2 gap-2">
                <Field label="Earliest date"><TextInput type="datetime-local" value={earliest} onChange={(e) => setEarliest(e.target.value)} /></Field>
                <Field label="Latest date"><TextInput type="datetime-local" value={latest} onChange={(e) => setLatest(e.target.value)} /></Field>
              </div>
              <div className="grid grid-cols-2 gap-2">
                <Field label="Precision">
                  <Select value={precision} onChange={(e) => setPrecision(e.target.value as TimePrecision)}>
                    {PRECISIONS.map((p) => <option key={p} value={p}>{p}</option>)}
                  </Select>
                </Field>
                <Field label="Certainty">
                  <Select value={certainty} onChange={(e) => setCertainty(e.target.value as Certainty)}>
                    {CERTAINTIES.map((c) => <option key={c} value={c}>{c}</option>)}
                  </Select>
                </Field>
              </div>
              <Field label="Relative anchor event">
                <Select value={anchorId} onChange={(e) => setAnchorId(e.target.value)}>
                  <option value="">None</option>
                  {(events.data ?? []).filter((ev) => ev.id !== d.summary.id).map((ev) => <option key={ev.id} value={ev.id}>{ev.title}</option>)}
                </Select>
              </Field>
            </>
          )}
          {d.summary.type === "Character" && (
            <>
              <Field label="Aliases (comma-separated)"><TextInput value={aliases} placeholder="e.g. Doc, Mr. Vance" onChange={(e) => setAliases(e.target.value)} /></Field>
              <Field label="Motivation"><TextInput value={motivation} placeholder="What drives them" onChange={(e) => setMotivation(e.target.value)} /></Field>
              <Field label="Arc"><TextInput value={arc} placeholder="How they change" onChange={(e) => setArc(e.target.value)} /></Field>
            </>
          )}
          <Field label={d.summary.type === "Idea" ? "Details" : d.summary.type === "Scene" ? "Summary" : "Description"}>
            <TextArea value={text} onChange={(e) => setText(e.target.value)} />
          </Field>
          <div className="flex items-center justify-between gap-2">
            <Button type="submit" variant="primary" size="sm">Save</Button>
            {(d.summary.type === "Scene" || d.summary.type === "StoryEvent" || d.summary.type === "Idea") && (
              <Button type="button" size="sm" variant={d.summary.retired ? "secondary" : "danger"} onClick={toggleRetire}>
                {d.summary.type === "Idea" ? (d.summary.status === "Archived" ? "Restore" : "Archive") : d.summary.retired ? "Restore" : "Retire"}
              </Button>
            )}
          </div>
        </form>
      ) : null}

      {scene.data && scene.data.blocks.length > 0 && (
        <details>
          <summary className="cursor-pointer font-medium">Script content ({scene.data.blocks.length} blocks)</summary>
          <div className="mt-2 max-h-72 space-y-1 overflow-auto border border-line bg-canvas p-2 text-xs" style={{ fontFamily: "var(--font-script)" }}>
            {scene.data.blocks.map((b, i) => (
              <p key={i} className={b.type === "character" ? "mt-2 text-center font-bold" : b.type === "dialogue" ? "mx-6" : b.type === "parenthetical" ? "mx-10 italic" : b.type === "transition" ? "text-right" : ""}>{b.text}</p>
            ))}
          </div>
        </details>
      )}

      <section>
        <div className="mb-2 flex items-center justify-between">
          <h3 className="section-label">Links ({d.links.length})</h3>
          {canEdit && (
            <button type="button" className="text-[11px] text-ink-muted underline underline-offset-4 hover:text-ink" onClick={() => setAddingLink((a) => !a)}>
              {addingLink ? "cancel" : "+ add link"}
            </button>
          )}
        </div>
        {addingLink && (
          <div className="mb-3 space-y-2 border border-line bg-surface p-2.5 text-xs">
            <Select aria-label="Relation type" value={relType} onChange={(e) => { setRelType(e.target.value); setRelTarget(""); }}>
              <option value="">Relation type…</option>
              {validRelTypes.map((t) => <option key={t.name} value={t.name}>{t.name.toLowerCase().replace(/_/g, " ")}</option>)}
            </Select>
            <Select aria-label="Target object" value={relTarget} disabled={!relType} onChange={(e) => setRelTarget(e.target.value)}>
              <option value="">Target object…</option>
              {validTargets.map((o) => <option key={o.id} value={o.id}>[{o.type}] {o.title}</option>)}
            </Select>
            <Select aria-label="Strength" value={relStrength} onChange={(e) => setRelStrength(e.target.value as RelationStrength)}>
              <option value="Strict">Strict</option>
              <option value="NonStrict">Non-strict</option>
              <option value="Ambiguous">Ambiguous</option>
            </Select>
            <Button size="sm" variant="primary" disabled={!relType || !relTarget} onClick={createLink}>Create link</Button>
          </div>
        )}
        {d.links.length === 0 ? <p className="text-ink-muted">No links yet. Add one above or connect cards on the Canvas.</p> : (
          <ul className="space-y-1">
            {d.links.map((l) => (
              <li key={l.relationId} className="flex items-center gap-2">
                <span className="w-24 shrink-0 text-xs text-ink-muted">{l.label}</span>
                <button type="button" className="min-w-0 flex-1 truncate text-left hover:underline" onClick={() => select({ id: l.other.id, type: l.other.type })}>{l.other.title}</button>
                {l.strength !== "Strict" && <Badge tone="warn">{l.strength}</Badge>}
                {l.origin === "Import" && <Badge>import</Badge>}
                {canEdit && (
                  <button type="button" aria-label={`Retire link to ${l.other.title}`} className="text-[11px] text-ink-faint hover:text-danger"
                    onClick={() => client.retireRelation(pid, l.relationId).then(() => { announce("Link retired"); changed(); }, setError)}>✕</button>
                )}
              </li>
            ))}
          </ul>
        )}
      </section>

      {prov.data && prov.data.records.length > 0 && (
        <section>
          <h3 className="section-label mb-2">Source evidence</h3>
          <ul className="space-y-1 text-xs">
            {prov.data.records.slice(0, 5).map((r) => (
              <li key={r.id} className="border border-line p-2">
                <p>{r.fileName ?? "—"} · matched by <strong>{r.matchMethod}</strong></p>
                <p className="font-mono text-ink-muted">sha {r.artifactSha256?.slice(0, 12)} · {r.parserVersion}</p>
                <p className="text-ink-muted">fields: {r.fieldPaths.join(", ")} · {formatTime(r.recordedAt)}</p>
              </li>
            ))}
          </ul>
        </section>
      )}

      <section>
        <h3 className="section-label mb-2">History</h3>
        <ul className="space-y-0.5 text-xs text-ink-muted">
          {d.recentAudit.slice(0, 8).map((a) => <li key={a.id}>{formatTime(a.at)} · {a.action} · {a.actorName ?? "system"}</li>)}
        </ul>
      </section>
      <p className="break-all font-mono text-[10px] text-ink-faint">id {d.summary.id}</p>
    </div>
  );
}
