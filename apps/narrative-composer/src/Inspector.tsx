import { useEffect, useState } from "react";
import { client, type ObjectDetail } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, Field, KindTag, TextArea, TextInput, formatTime, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "./context";

/** Contextual inspector (spec §7 three-pane workspace): details, links, provenance and edits for the selection. */
export function Inspector() {
  const { pid, selection, revision } = useComposer();
  const detail = useAsync(() => (selection ? client.object(pid, selection.id) : Promise.resolve(null)), [pid, selection?.id, revision]);
  if (!selection) {
    return (
      <div className="p-4 text-sm text-ink-muted">
        <p className="font-medium text-ink">Nothing selected</p>
        <p className="mt-1">Select a card, scene or event to see its details, links and source.</p>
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
  const [error, setError] = useState<unknown>(null);
  const scene = useAsync(() => (d.summary.type === "Scene" ? client.scene(pid, d.summary.id) : Promise.resolve(null)), [pid, d.summary.id]);
  const prov = useAsync(() => client.provenance(pid, d.summary.id), [pid, d.summary.id]);
  useEffect(() => { setError(null); }, [d.summary.id]);

  const editable = canEdit && ["Idea", "StoryEvent", "Scene", "Character"].includes(d.summary.type);
  const save = async () => {
    const v = f.version as number;
    try {
      switch (d.summary.type) {
        case "Idea": await client.updateIdea(pid, d.summary.id, { title, body: text, expectedVersion: v }); break;
        case "StoryEvent": await client.updateEvent(pid, d.summary.id, { title, description: text, expectedVersion: v }); break;
        case "Scene": await client.updateScene(pid, d.summary.id, { title, summary: text, heading: heading || undefined, expectedVersion: v }); break;
        case "Character": await client.updateCharacter(pid, d.summary.id, { name: title, description: text, expectedVersion: v }); break;
      }
      announce("Saved");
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
        <form className="space-y-2" onSubmit={(e) => { e.preventDefault(); void save(); }}>
          <Field label={d.summary.type === "Character" ? "Name" : "Title"}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} /></Field>
          {d.summary.type === "Scene" && <Field label="Heading" hint="A label, not identity. Changing it never creates a new scene."><TextInput className="font-mono" value={heading} onChange={(e) => setHeading(e.target.value)} /></Field>}
          <Field label={d.summary.type === "Idea" ? "Details" : d.summary.type === "Scene" ? "Summary" : "Description"}><TextArea value={text} onChange={(e) => setText(e.target.value)} /></Field>
          <Button type="submit" variant="primary" size="sm">Save</Button>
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
        <h3 className="section-label mb-2">Links ({d.links.length})</h3>
        {d.links.length === 0 ? <p className="text-ink-muted">No links yet. Connect cards on the Canvas.</p> : (
          <ul className="space-y-1">
            {d.links.map((l) => (
              <li key={l.relationId} className="flex items-center gap-2">
                <span className="w-24 shrink-0 text-xs text-ink-muted">{l.label}</span>
                <button className="truncate text-left hover:underline" onClick={() => select({ id: l.other.id, type: l.other.type })}>{l.other.title}</button>
                {l.strength !== "Strict" && <Badge tone="warn">{l.strength}</Badge>}
                {l.origin === "Import" && <Badge>import</Badge>}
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
