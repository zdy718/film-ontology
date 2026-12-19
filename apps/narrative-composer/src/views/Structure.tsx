import { useEffect, useMemo, useState, type KeyboardEvent } from "react";
import { DndContext, KeyboardSensor, PointerSensor, closestCenter, useSensor, useSensors, type DragEndEvent } from "@dnd-kit/core";
import { SortableContext, arrayMove, sortableKeyboardCoordinates, useSortable, verticalListSortingStrategy } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { client, type NarrativeItem, type NarrativeVersionDetail } from "@filmos/ontology-sdk";
import { Badge, Button, EmptyState, ErrorBanner, IconButton, KindTag, PageHeader, Select, TextInput, cx, formatDuration, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

/**
 * Audience-facing order (spec §5 Structure mode, §6). Every drag has a keyboard and button equivalent (FR-08):
 * focus a row and press Alt+↑/↓, or use the move buttons. Reordering never touches chronology (FR-04).
 */
export function StructureView() {
  const { pid, canEdit, versionId, setVersionId, revision, changed, select, selection } = useComposer();
  const announce = useAnnounce();
  const versions = useAsync(() => client.versions(pid), [pid, revision]);
  const detail = useAsync(() => (versionId ? client.version(pid, versionId) : Promise.resolve(null)), [pid, versionId, revision]);
  const [items, setItems] = useState<NarrativeItem[]>([]);
  const [error, setError] = useState<unknown>(null);
  const [newLabel, setNewLabel] = useState("");
  useEffect(() => { if (detail.data) setItems(detail.data.items); }, [detail.data]);

  const d = detail.data as NarrativeVersionDetail | null | undefined;
  const editable = canEdit && d?.version.state === "Draft";
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }), useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }));

  const move = async (itemId: string, toIndex: number) => {
    if (!d || !versionId) return;
    const from = items.findIndex((i) => i.id === itemId);
    if (from < 0 || toIndex < 0 || toIndex >= items.length || from === toIndex) return;
    const next = arrayMove(items, from, toIndex);
    setItems(next); // optimistic and immediate locally (spec §28)
    const after = toIndex === 0 ? null : next[toIndex - 1]!.id;
    try {
      await client.reorder(pid, { versionId, itemId, afterItemId: after, expectedVersion: d.version.version });
      announce(`Moved “${items[from]!.displayTitle}” to position ${toIndex + 1} of ${items.length}`);
      changed();
    } catch (e) {
      setItems(items);
      setError(e);
      changed();
    }
  };

  const onDragEnd = (e: DragEndEvent) => {
    if (!e.over || e.active.id === e.over.id) return;
    void move(String(e.active.id), items.findIndex((i) => i.id === e.over!.id));
  };

  const onRowKey = (e: KeyboardEvent, idx: number, item: NarrativeItem) => {
    if (!editable || !e.altKey) return;
    if (e.key === "ArrowUp") { e.preventDefault(); void move(item.id, idx - 1); }
    if (e.key === "ArrowDown") { e.preventDefault(); void move(item.id, idx + 1); }
    if (e.key === "Home") { e.preventDefault(); void move(item.id, 0); }
    if (e.key === "End") { e.preventDefault(); void move(item.id, items.length - 1); }
  };

  const run = async (fn: () => Promise<unknown>, msg: string) => { try { await fn(); announce(msg); changed(); } catch (e) { setError(e); } };

  return (
    <div>
      <PageHeader
        title="Structure"
        description="The order the audience experiences. Reordering here changes neither story chronology nor any schedule."
        actions={
          <>
            <Select aria-label="Narrative version" className="!w-56" value={versionId ?? ""} onChange={(e) => setVersionId(e.target.value)}>
              {(versions.data ?? []).map((v) => <option key={v.id} value={v.id}>{v.label} · {v.itemCount} items{v.state !== "Draft" ? ` (${v.state.toLowerCase()})` : ""}</option>)}
            </Select>
            {canEdit && versionId && (
              <>
                <Button onClick={() => { const label = prompt("Name the new branch", `${d?.version.label ?? "Version"} — alt`); if (label) void run(async () => { const b = await client.branch(pid, versionId, label); setVersionId(b.id); }, `Branched “${label}”`); }}>Branch</Button>
                {d?.version.state === "Draft"
                  ? <Button variant="ghost" onClick={() => run(() => client.updateVersion(pid, versionId, { state: "Locked", expectedVersion: d.version.version }), "Version locked")}>Lock</Button>
                  : <Badge tone="warn">🔒 locked: branch to edit</Badge>}
              </>
            )}
          </>
        }
      />
      <div className="space-y-4 p-6">
        <ErrorBanner error={error ?? detail.error ?? versions.error} onDismiss={() => setError(null)} />
        {d && (
          <p className="text-sm text-ink-muted">
            Estimated runtime <strong className="text-ink">{formatDuration(d.estimatedRuntimeSeconds)}</strong>
            {d.itemsWithoutDuration > 0 && <> · {d.itemsWithoutDuration} item(s) without estimate (unknown, not counted as zero)</>}
            {editable && <> · Focus a row and press <kbd className="font-mono">Alt</kbd>+<kbd className="font-mono">↑/↓</kbd> to move it.</>}
          </p>
        )}
        {items.length === 0 && !detail.loading ? (
          <EmptyState title="This version has no placements yet">Place ideas from the Inbox, add scenes below, or import a script.</EmptyState>
        ) : (
          <DndContext sensors={sensors} collisionDetection={closestCenter} onDragEnd={onDragEnd}>
            <SortableContext items={items.map((i) => i.id)} strategy={verticalListSortingStrategy} disabled={!editable}>
              <ol className="space-y-1.5" aria-label={`Narrative order: ${d?.version.label ?? ""}`}>
                {items.map((item, idx) => (
                  <Row key={item.id} item={item} index={idx} count={items.length} editable={!!editable}
                    selected={selection?.id === (item.sceneId ?? item.eventId ?? item.ideaId ?? item.id)}
                    onKey={(e) => onRowKey(e, idx, item)}
                    onSelect={() => select(item.sceneId ? { id: item.sceneId, type: "Scene" } : item.eventId ? { id: item.eventId, type: "StoryEvent" } : item.ideaId ? { id: item.ideaId, type: "Idea" } : { id: item.id, type: "NarrativeItem" })}
                    onMove={(to) => move(item.id, to)}
                    onRemove={() => run(() => client.removeItem(pid, versionId!, item.id), `Removed placement “${item.displayTitle}”. The underlying object is kept.`)}
                  />
                ))}
              </ol>
            </SortableContext>
          </DndContext>
        )}
        {editable && <AddPlacement versionId={versionId!} onDone={changed} />}
        {editable && (
          <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (newLabel.trim()) void run(() => client.addItem(pid, versionId!, { label: newLabel.trim() }).then(() => setNewLabel("")), "Provisional card added"); }}>
            <TextInput aria-label="Provisional card" placeholder="Add a provisional card (no scene yet)…" value={newLabel} onChange={(e) => setNewLabel(e.target.value)} />
            <Button type="submit" disabled={!newLabel.trim()}>Add card</Button>
          </form>
        )}
      </div>
    </div>
  );
}

function Row({ item, index, count, editable, selected, onKey, onSelect, onMove, onRemove }: {
  item: NarrativeItem; index: number; count: number; editable: boolean; selected: boolean;
  onKey: (e: KeyboardEvent) => void; onSelect: () => void; onMove: (to: number) => void; onRemove: () => void;
}) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: item.id, disabled: !editable });
  return (
    <li ref={setNodeRef} style={{ transform: CSS.Transform.toString(transform), transition }} onKeyDown={onKey}
      className={cx("flex items-center gap-2 rounded-lg border bg-surface px-2 py-2", selected ? "border-accent ring-1 ring-accent" : "border-line", isDragging && "border-ink bg-sunken opacity-95")}>
      {editable && (
        <span {...attributes} {...listeners} aria-label={`Drag handle for ${item.displayTitle}`} className="cursor-grab select-none px-1 text-ink-faint" title="Drag, or use Space then arrow keys">⋮⋮</span>
      )}
      <span className="w-6 text-right font-mono text-xs text-ink-faint">{index + 1}</span>
      <button type="button" className="min-w-0 flex-1 text-left" onClick={onSelect}
        aria-label={`${item.displayTitle}, ${item.kind}, position ${index + 1} of ${count}`}>
        <div className="flex flex-wrap items-center gap-2">
          <KindTag kind={item.kind} />
          <span className="truncate font-medium">{item.displayTitle}</span>
          {item.sceneStatus === "Provisional" && <Badge tone="warn">needs review</Badge>}
          {item.sceneStatus === "Retired" && <Badge tone="danger">retired</Badge>}
        </div>
        {item.sceneHeading && <p className="truncate font-mono text-xs text-ink-muted">{item.sceneHeading}</p>}
      </button>
      <span className="font-mono text-xs text-ink-muted" title="Estimated duration">{formatDuration(item.estimatedDurationSeconds)}</span>
      {editable && (
        <span className="flex">
          <IconButton label={`Move ${item.displayTitle} up`} disabled={index === 0} onClick={() => onMove(index - 1)}>↑</IconButton>
          <IconButton label={`Move ${item.displayTitle} down`} disabled={index === count - 1} onClick={() => onMove(index + 1)}>↓</IconButton>
          <IconButton label={`Remove placement ${item.displayTitle}`} onClick={onRemove}>✕</IconButton>
        </span>
      )}
    </li>
  );
}

/** Place an existing scene, event or idea. Repeated placement of one scene is allowed (spec §8). */
function AddPlacement({ versionId, onDone }: { versionId: string; onDone: () => void }) {
  const { pid, revision } = useComposer();
  const announce = useAnnounce();
  const scenes = useAsync(() => client.scenes(pid), [pid, revision]);
  const events = useAsync(() => client.events(pid), [pid, revision]);
  const ideas = useAsync(() => client.ideas(pid, { status: "Inbox" }), [pid, revision]);
  const [choice, setChoice] = useState("");
  const [error, setError] = useState<unknown>(null);
  const options = useMemo(() => [
    ...(scenes.data ?? []).map((s) => ({ v: `scene:${s.id}`, l: `Scene: ${s.title}` })),
    ...(events.data ?? []).map((e) => ({ v: `event:${e.id}`, l: `Event: ${e.title}` })),
    ...(ideas.data ?? []).map((i) => ({ v: `idea:${i.id}`, l: `Idea: ${i.title}` })),
  ], [scenes.data, events.data, ideas.data]);
  const add = async () => {
    const [kind, id] = choice.split(":");
    try {
      await client.addItem(pid, versionId, kind === "scene" ? { sceneId: id } : kind === "event" ? { eventId: id } : { ideaId: id });
      announce("Placement added at the end");
      setChoice("");
      onDone();
    } catch (e) { setError(e); }
  };
  return (
    <div className="space-y-2">
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      <div className="flex gap-2">
        <Select aria-label="Object to place" value={choice} onChange={(e) => setChoice(e.target.value)}>
          <option value="">Place a scene, event or idea…</option>
          {options.map((o) => <option key={o.v} value={o.v}>{o.l}</option>)}
        </Select>
        <Button onClick={add} disabled={!choice}>Place</Button>
      </div>
    </div>
  );
}
