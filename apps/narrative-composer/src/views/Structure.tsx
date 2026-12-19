import { useEffect, useMemo, useState, type KeyboardEvent } from "react";
import { DndContext, KeyboardSensor, PointerSensor, closestCenter, useSensor, useSensors, type DragEndEvent } from "@dnd-kit/core";
import { SortableContext, arrayMove, sortableKeyboardCoordinates, useSortable, verticalListSortingStrategy } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { client, downloadJson, type NarrativeItem, type NarrativeVersionDetail, type Sequence } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, IconButton, KindTag, PageHeader, Select, TextInput, cx, formatDuration, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

/**
 * Audience-facing order (spec §5 Structure mode, §6) with Sequences/Acts grouping, undoable reorders,
 * modal branching (no window.prompt), and portable narrative JSON export (§34).
 */
export function StructureView() {
  const { pid, project, canEdit, versionId, setVersionId, revision, changed, select, selection } = useComposer();
  const announce = useAnnounce();
  const versions = useAsync(() => client.versions(pid), [pid, revision]);
  const detail = useAsync(() => (versionId ? client.version(pid, versionId) : Promise.resolve(null)), [pid, versionId, revision]);
  const sequences = useAsync(() => client.sequences(pid), [pid, revision]);
  const [items, setItems] = useState<NarrativeItem[]>([]);
  const [undoStack, setUndoStack] = useState<{ itemId: string; prevAfterId: string | null; label: string }[]>([]);
  const [branching, setBranching] = useState(false);
  const [branchLabel, setBranchLabel] = useState("");
  const [seqDrawer, setSeqDrawer] = useState(false);
  const [filterKind, setFilterKind] = useState<string>("all");
  const [error, setError] = useState<unknown>(null);
  const [newLabel, setNewLabel] = useState("");
  useEffect(() => { if (detail.data) setItems(detail.data.items); }, [detail.data]);

  const d = detail.data as NarrativeVersionDetail | null | undefined;
  const editable = canEdit && d?.version.state === "Draft";
  const seqMap = useMemo(() => new Map((sequences.data ?? []).map((s) => [s.id, s])), [sequences.data]);
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }), useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }));

  const move = async (itemId: string, toIndex: number, recordUndo = true) => {
    if (!d || !versionId) return;
    const from = items.findIndex((i) => i.id === itemId);
    if (from < 0 || toIndex < 0 || toIndex >= items.length || from === toIndex) return;
    const prevAfterId = from === 0 ? null : items[from - 1]!.id;
    const next = arrayMove(items, from, toIndex);
    setItems(next);
    const after = toIndex === 0 ? null : next[toIndex - 1]!.id;
    try {
      await client.reorder(pid, { versionId, itemId, afterItemId: after, expectedVersion: d.version.version });
      if (recordUndo) setUndoStack((s) => [...s.slice(-19), { itemId, prevAfterId, label: items[from]!.displayTitle }]);
      announce(`Moved “${items[from]!.displayTitle}” to position ${toIndex + 1} of ${items.length}`);
      changed();
    } catch (e) {
      setItems(items);
      setError(e);
      changed();
    }
  };

  const undoLastMove = async () => {
    const last = undoStack[undoStack.length - 1];
    if (!last || !d || !versionId) return;
    try {
      await client.reorder(pid, { versionId, itemId: last.itemId, afterItemId: last.prevAfterId, expectedVersion: d.version.version });
      setUndoStack((s) => s.slice(0, -1));
      announce(`Undid reorder of “${last.label}”`);
      changed();
    } catch (e) { setError(e); }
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

  const visibleItems = filterKind === "all" ? items : items.filter((i) => i.kind === filterKind);

  return (
    <div>
      <PageHeader
        title="Structure"
        description="The order the audience experiences. Reordering here changes neither story chronology nor any schedule."
        actions={
          <>
            <Select aria-label="Narrative version" className="!w-52" value={versionId ?? ""} onChange={(e) => { setVersionId(e.target.value); setUndoStack([]); }}>
              {(versions.data ?? []).map((v) => <option key={v.id} value={v.id}>{v.label} · {v.itemCount} items{v.state !== "Draft" ? ` (${v.state.toLowerCase()})` : ""}</option>)}
            </Select>
            <Button size="sm" onClick={async () => {
              try {
                const payload = await client.exportProject(pid);
                downloadJson(`${project.title.toLowerCase().replace(/[^a-z0-9]+/g, "-") || "project"}-narrative.json`, payload);
                announce("Exported portable narrative JSON");
              } catch (e) { setError(e); }
            }}>Export JSON</Button>
            {canEdit && <Button size="sm" onClick={() => setSeqDrawer(true)}>Sequences ({sequences.data?.length ?? 0})</Button>}
            {editable && undoStack.length > 0 && <Button size="sm" onClick={undoLastMove}>Undo move</Button>}
            {canEdit && versionId && (
              <>
                <Button size="sm" onClick={() => { setBranchLabel(`${d?.version.label ?? "Version"} — alt`); setBranching(true); }}>Branch…</Button>
                {d?.version.state === "Draft"
                  ? <Button size="sm" variant="ghost" onClick={() => run(() => client.updateVersion(pid, versionId, { state: "Locked", expectedVersion: d.version.version }), "Version locked")}>Lock</Button>
                  : <Badge tone="warn">🔒 locked: branch to edit</Badge>}
              </>
            )}
          </>
        }
      />
      <div className="space-y-4 p-6">
        <ErrorBanner error={error ?? detail.error ?? versions.error} onDismiss={() => setError(null)} />
        {d && (
          <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-ink-muted">
            <p>
              Estimated runtime <strong className="text-ink">{formatDuration(d.estimatedRuntimeSeconds)}</strong>
              {d.itemsWithoutDuration > 0 && <> · {d.itemsWithoutDuration} item(s) without estimate (unknown, not zero)</>}
              {editable && <> · Focus a row and press <kbd className="font-mono">Alt</kbd>+<kbd className="font-mono">↑/↓</kbd> to move it.</>}
            </p>
            <Select aria-label="Filter by kind" className="!h-7 !w-40 !text-xs" value={filterKind} onChange={(e) => setFilterKind(e.target.value)}>
              <option value="all">All kinds ({items.length})</option>
              <option value="scene">Scenes only</option>
              <option value="event">Events only</option>
              <option value="idea">Ideas only</option>
              <option value="provisional">Provisional only</option>
            </Select>
          </div>
        )}
        {visibleItems.length === 0 && !detail.loading ? (
          <EmptyState title="No placements match">Place ideas from the Inbox, add scenes below, or import a script.</EmptyState>
        ) : (
          <DndContext sensors={sensors} collisionDetection={closestCenter} onDragEnd={onDragEnd}>
            <SortableContext items={visibleItems.map((i) => i.id)} strategy={verticalListSortingStrategy} disabled={!editable || filterKind !== "all"}>
              <ol className="space-y-1.5" aria-label={`Narrative order: ${d?.version.label ?? ""}`}>
                {visibleItems.map((item) => {
                  const idx = items.findIndex((x) => x.id === item.id);
                  const prevSeq = idx > 0 ? items[idx - 1]!.sequenceId : null;
                  const seq = item.sequenceId ? seqMap.get(item.sequenceId) : null;
                  const showSeqHeader = seq && item.sequenceId !== prevSeq;
                  return (
                    <div key={item.id}>
                      {showSeqHeader && (
                        <div className="mb-1 mt-3 flex items-center gap-2 border-b border-line pb-1 text-xs">
                          <KindTag kind="sequence" />
                          <span className="font-medium text-ink">{seq.title}</span>
                          {seq.description && <span className="truncate text-ink-faint">— {seq.description}</span>}
                        </div>
                      )}
                      <Row
                        item={item}
                        index={idx}
                        count={items.length}
                        editable={!!editable}
                        sequences={sequences.data ?? []}
                        selected={selection?.id === (item.sceneId ?? item.eventId ?? item.ideaId ?? item.id)}
                        onKey={(e) => onRowKey(e, idx, item)}
                        onSelect={() => select(item.sceneId ? { id: item.sceneId, type: "Scene" } : item.eventId ? { id: item.eventId, type: "StoryEvent" } : item.ideaId ? { id: item.ideaId, type: "Idea" } : { id: item.id, type: "NarrativeItem" })}
                        onMove={(to) => move(item.id, to)}
                        onSequence={(seqId) => run(() => client.updateItem(pid, versionId!, item.id, seqId ? { sequenceId: seqId, expectedVersion: item.version } : { clearSequence: true, expectedVersion: item.version }), "Sequence updated")}
                        onRemove={() => run(() => client.removeItem(pid, versionId!, item.id), `Removed placement “${item.displayTitle}”. The underlying object is kept.`)}
                      />
                    </div>
                  );
                })}
              </ol>
            </SortableContext>
          </DndContext>
        )}
        {editable && <AddPlacement versionId={versionId!} sequences={sequences.data ?? []} onDone={changed} />}
        {editable && (
          <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (newLabel.trim()) void run(() => client.addItem(pid, versionId!, { label: newLabel.trim() }).then(() => setNewLabel("")), "Provisional card added"); }}>
            <TextInput aria-label="Provisional card" placeholder="Add a provisional card (no scene yet)…" value={newLabel} onChange={(e) => setNewLabel(e.target.value)} />
            <Button type="submit" disabled={!newLabel.trim()}>Add card</Button>
          </form>
        )}
      </div>

      {branching && versionId && (
        <Drawer title="Branch narrative version" onClose={() => setBranching(false)} footer={
          <>
            <Button onClick={() => setBranching(false)}>Cancel</Button>
            <Button variant="primary" disabled={!branchLabel.trim()} onClick={async () => {
              await run(async () => {
                const b = await client.branch(pid, versionId, branchLabel.trim());
                setVersionId(b.id);
                setBranching(false);
              }, `Branched “${branchLabel.trim()}”`);
            }}>Create branch</Button>
          </>
        }>
          <p className="text-xs text-ink-muted">Copies placements into an independent draft without touching the original version.</p>
          <Field label="Branch name"><TextInput value={branchLabel} onChange={(e) => setBranchLabel(e.target.value)} /></Field>
        </Drawer>
      )}

      {seqDrawer && (
        <SequencesDrawer pid={pid} sequences={sequences.data ?? []} onChanged={changed} onClose={() => setSeqDrawer(false)} />
      )}
    </div>
  );
}

function Row({ item, index, count, editable, sequences, selected, onKey, onSelect, onMove, onSequence, onRemove }: {
  item: NarrativeItem; index: number; count: number; editable: boolean; sequences: Sequence[]; selected: boolean;
  onKey: (e: KeyboardEvent) => void; onSelect: () => void; onMove: (to: number) => void; onSequence: (seqId: string) => void; onRemove: () => void;
}) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: item.id, disabled: !editable });
  return (
    <li ref={setNodeRef} style={{ transform: CSS.Transform.toString(transform), transition }} onKeyDown={onKey}
      className={cx("flex items-center gap-2 border bg-surface px-2 py-2", selected ? "border-accent ring-1 ring-accent" : "border-line", isDragging && "border-ink bg-sunken opacity-95")}>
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
      {editable && sequences.length > 0 && (
        <Select aria-label={`Sequence for ${item.displayTitle}`} className="!h-6 !w-32 !text-[11px]" value={item.sequenceId ?? ""} onChange={(e) => onSequence(e.target.value)}>
          <option value="">No act/seq</option>
          {sequences.map((s) => <option key={s.id} value={s.id}>{s.title}</option>)}
        </Select>
      )}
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

function SequencesDrawer({ pid, sequences, onChanged, onClose }: { pid: string; sequences: Sequence[]; onChanged: () => void; onClose: () => void }) {
  const announce = useAnnounce();
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [parentId, setParentId] = useState("");
  const [error, setError] = useState<unknown>(null);

  const create = async () => {
    try {
      await client.createSequence(pid, { title: title.trim(), description: description.trim() || undefined, parentId: parentId || null });
      setTitle(""); setDescription(""); setParentId("");
      announce("Sequence created");
      onChanged();
    } catch (e) { setError(e); }
  };

  return (
    <Drawer title="Acts & Sequences" onClose={onClose} footer={<Button onClick={onClose}>Done</Button>}>
      <p className="text-xs text-ink-muted">Group placements into Acts, Sequences, or narrative chapters.</p>
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      {sequences.length > 0 && (
        <ul className="space-y-1.5 border-b border-line pb-4 text-xs">
          {sequences.map((s) => (
            <li key={s.id} className="border border-line px-2.5 py-2">
              <p className="font-medium text-ink">{s.title}</p>
              {s.description && <p className="text-ink-muted">{s.description}</p>}
            </li>
          ))}
        </ul>
      )}
      <div className="space-y-2.5">
        <Field label="Title"><TextInput value={title} placeholder="e.g. Act I — Setup" onChange={(e) => setTitle(e.target.value)} /></Field>
        <Field label="Description / beat objective"><TextInput value={description} placeholder="What this sequence accomplishes" onChange={(e) => setDescription(e.target.value)} /></Field>
        {sequences.length > 0 && (
          <Field label="Parent sequence (optional)">
            <Select value={parentId} onChange={(e) => setParentId(e.target.value)}>
              <option value="">Top-level</option>
              {sequences.map((s) => <option key={s.id} value={s.id}>{s.title}</option>)}
            </Select>
          </Field>
        )}
        <Button variant="primary" size="sm" disabled={!title.trim()} onClick={create}>Add sequence</Button>
      </div>
    </Drawer>
  );
}

/** Place an existing scene, event or idea. Repeated placement of one scene is allowed (spec §8). */
function AddPlacement({ versionId, sequences, onDone }: { versionId: string; sequences: Sequence[]; onDone: () => void }) {
  const { pid, revision } = useComposer();
  const announce = useAnnounce();
  const scenes = useAsync(() => client.scenes(pid), [pid, revision]);
  const events = useAsync(() => client.events(pid), [pid, revision]);
  const ideas = useAsync(() => client.ideas(pid, { status: "Inbox" }), [pid, revision]);
  const [choice, setChoice] = useState("");
  const [seqId, setSeqId] = useState("");
  const [error, setError] = useState<unknown>(null);
  const options = useMemo(() => [
    ...(scenes.data ?? []).map((s) => ({ v: `scene:${s.id}`, l: `Scene: ${s.title}` })),
    ...(events.data ?? []).map((e) => ({ v: `event:${e.id}`, l: `Event: ${e.title}` })),
    ...(ideas.data ?? []).map((i) => ({ v: `idea:${i.id}`, l: `Idea: ${i.title}` })),
  ], [scenes.data, events.data, ideas.data]);
  const add = async () => {
    const [kind, id] = choice.split(":");
    try {
      await client.addItem(pid, versionId, {
        ...(kind === "scene" ? { sceneId: id } : kind === "event" ? { eventId: id } : { ideaId: id }),
        sequenceId: seqId || undefined,
      });
      announce("Placement added at the end");
      setChoice("");
      onDone();
    } catch (e) { setError(e); }
  };
  return (
    <div className="space-y-2">
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      <div className="flex flex-wrap gap-2">
        <Select aria-label="Object to place" className="min-w-60 flex-1" value={choice} onChange={(e) => setChoice(e.target.value)}>
          <option value="">Place a scene, event or idea…</option>
          {options.map((o) => <option key={o.v} value={o.v}>{o.l}</option>)}
        </Select>
        {sequences.length > 0 && (
          <Select aria-label="Sequence" className="!w-44" value={seqId} onChange={(e) => setSeqId(e.target.value)}>
            <option value="">No sequence</option>
            {sequences.map((s) => <option key={s.id} value={s.id}>{s.title}</option>)}
          </Select>
        )}
        <Button onClick={add} disabled={!choice}>Place</Button>
      </div>
    </div>
  );
}
