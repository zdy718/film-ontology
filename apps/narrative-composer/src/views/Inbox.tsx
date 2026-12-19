import { useState } from "react";
import { client, type Certainty, type Idea, type ObjectType } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, KindTag, PageHeader, Select, TextArea, TextInput, cx, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

const KIND_HINTS = ["", "event", "scene", "character", "dialogue", "image", "theme", "question"];

/** Capture before classify (spec §2, §5): an idea needs nothing but a title. */
export function InboxView() {
  const { pid, canEdit, versionId, revision, changed, select, selection } = useComposer();
  const announce = useAnnounce();
  const [filter, setFilter] = useState<"inbox" | "all" | "promoted" | "archived">("inbox");
  const ideas = useAsync(() => client.ideas(pid), [pid, revision]);
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [kind, setKind] = useState("");
  const [priv, setPriv] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [showMore, setShowMore] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const capture = async () => {
    try {
      await client.createIdea(pid, {
        title: title.trim(),
        body: body.trim() || undefined,
        kindSuggestion: kind || undefined,
        visibility: priv ? "Private" : "Project",
        certainty: (uncertain ? "Unknown" : "Known") as Certainty,
      });
      setTitle(""); setBody("");
      announce(`Captured “${title.trim()}”`);
      changed();
      document.getElementById("quick-capture")?.focus();
    } catch (e) { setError(e); }
  };

  const act = async (fn: () => Promise<unknown>, msg: string) => {
    try { await fn(); announce(msg); changed(); } catch (e) { setError(e); }
  };

  const list = (ideas.data ?? []).filter((i) =>
    filter === "all" ? true : filter === "inbox" ? i.status === "Inbox" : filter === "promoted" ? i.status === "Promoted" : i.status === "Archived");

  return (
    <div>
      <PageHeader title="Inbox" description="Capture fragments in any order. Nothing needs a scene, a position or a duration until you decide." />
      <div className="space-y-4 p-6">
        {canEdit && (
          <form className="space-y-2 rounded-lg border border-line bg-surface p-3" onSubmit={(e) => { e.preventDefault(); if (title.trim()) void capture(); }}>
            <div className="flex gap-2">
              <TextInput id="quick-capture" aria-label="Capture an idea" placeholder="Capture an idea… (press i from anywhere)" value={title}
                onChange={(e) => setTitle(e.target.value)} autoComplete="off" />
              <Button variant="primary" type="submit" disabled={!title.trim()}>Capture</Button>
            </div>
            <button type="button" className="text-xs text-ink-muted underline" onClick={() => setShowMore((s) => !s)} aria-expanded={showMore}>
              {showMore ? "Fewer options" : "More options"}
            </button>
            {showMore && (
              <div className="grid gap-2 sm:grid-cols-[1fr_auto]">
                <TextArea aria-label="Details" placeholder="Details, dialogue fragment, source quote…" value={body} onChange={(e) => setBody(e.target.value)} />
                <div className="space-y-2 text-sm">
                  <Select aria-label="Kind hint" value={kind} onChange={(e) => setKind(e.target.value)}>
                    {KIND_HINTS.map((k) => <option key={k} value={k}>{k ? `Kind: ${k}` : "Kind: unclassified"}</option>)}
                  </Select>
                  <label className="flex items-center gap-2"><input type="checkbox" checked={priv} onChange={(e) => setPriv(e.target.checked)} /> Private note</label>
                  <label className="flex items-center gap-2"><input type="checkbox" checked={uncertain} onChange={(e) => setUncertain(e.target.checked)} /> Uncertain</label>
                </div>
              </div>
            )}
          </form>
        )}
        <ErrorBanner error={error ?? ideas.error} onDismiss={() => setError(null)} />

        <div role="tablist" aria-label="Filter ideas" className="flex gap-1">
          {(["inbox", "all", "promoted", "archived"] as const).map((f) => (
            <button key={f} role="tab" aria-selected={filter === f} onClick={() => setFilter(f)}
              className={cx("px-1 py-1 text-[13px] lowercase underline-offset-[6px]", filter === f ? "text-ink underline decoration-ink" : "text-ink-muted hover:text-ink")}>{f}</button>
          ))}
        </div>

        {ideas.loading && !ideas.data ? <p className="text-sm text-ink-muted">Loading…</p> : list.length === 0 ? (
          <EmptyState title={filter === "inbox" ? "Inbox is empty" : "Nothing here"}>Capture a fragment above, or import a script from Script interchange.</EmptyState>
        ) : (
          <ul className="space-y-2" aria-label="Ideas">
            {list.map((idea) => (
              <IdeaCard key={idea.id} idea={idea} selected={selection?.id === idea.id} canEdit={canEdit}
                onSelect={() => select({ id: idea.id, type: "Idea" })}
                onPromote={(t) => act(() => client.promoteIdea(pid, idea.id, t, idea.version), `Promoted “${idea.title}” to ${t}`)}
                onPlace={versionId ? () => act(() => client.addItem(pid, versionId, { ideaId: idea.id }), `Placed “${idea.title}” at the end of the structure`) : undefined}
                onArchive={() => act(() => client.updateIdea(pid, idea.id, { status: idea.status === "Archived" ? "Inbox" : "Archived", expectedVersion: idea.version }),
                  idea.status === "Archived" ? "Restored to inbox" : "Archived")}
                onToggleVisibility={() => act(() => client.updateIdea(pid, idea.id, { visibility: idea.visibility === "Private" ? "Project" : "Private", expectedVersion: idea.version }),
                  idea.visibility === "Private" ? "Shared with project" : "Made private")}
              />
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}

function IdeaCard({ idea, selected, canEdit, onSelect, onPromote, onPlace, onArchive, onToggleVisibility }: {
  idea: Idea; selected: boolean; canEdit: boolean; onSelect: () => void; onPromote: (t: ObjectType) => void;
  onPlace?: () => void; onArchive: () => void; onToggleVisibility: () => void;
}) {
  return (
    <li className={cx("rounded-lg border bg-surface p-3", selected ? "border-accent ring-1 ring-accent" : "border-line")}>
      <div className="flex items-start gap-3">
        <button type="button" className="min-w-0 flex-1 text-left" onClick={onSelect} aria-pressed={selected}>
          <div className="flex flex-wrap items-center gap-2">
            <KindTag kind="idea" />
            <span className="font-medium">{idea.title}</span>
            {idea.kindSuggestion && <Badge>{idea.kindSuggestion}</Badge>}
            {idea.visibility === "Private" && <Badge tone="warn" title="Only you can see this">🔒 private</Badge>}
            {idea.certainty !== "Known" && <Badge tone="warn">? {idea.certainty.toLowerCase()}</Badge>}
            {idea.placementCount > 0 && <Badge tone="accent">placed ×{idea.placementCount}</Badge>}
            {idea.status !== "Inbox" && <Badge tone={idea.status === "Promoted" ? "ok" : "neutral"}>{idea.status.toLowerCase()}</Badge>}
          </div>
          {idea.body && <p className="mt-1 line-clamp-2 text-sm text-ink-muted">{idea.body}</p>}
        </button>
        {canEdit && (
          <div className="flex shrink-0 flex-wrap justify-end gap-1">
            {idea.status === "Inbox" && (
              <>
                <Button size="sm" onClick={() => onPromote("StoryEvent")} title="Promote to story event">→ Event</Button>
                <Button size="sm" onClick={() => onPromote("Scene")} title="Promote to scene card">→ Scene</Button>
                <Button size="sm" onClick={() => onPromote("Character")} title="Promote to character">→ Character</Button>
                {onPlace && <Button size="sm" onClick={onPlace} title="Place in the current narrative version">Place</Button>}
              </>
            )}
            <Button size="sm" variant="ghost" onClick={onToggleVisibility}>{idea.visibility === "Private" ? "Share" : "Make private"}</Button>
            <Button size="sm" variant="ghost" onClick={onArchive}>{idea.status === "Archived" ? "Restore" : "Archive"}</Button>
          </div>
        )}
      </div>
    </li>
  );
}
