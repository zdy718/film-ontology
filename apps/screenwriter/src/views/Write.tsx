import { useCallback, useEffect, useLayoutEffect, useRef, useState, type KeyboardEvent } from "react";
import { ApiError, client, type DraftScene, type ScriptBlock, type ScriptDraft } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, PageHeader, TextInput, cx, useAnnounce, useAsync, useProduct } from "@filmos/design-system";
import { BLOCK_TYPES, NEXT, blockClass, pageEighths, pages } from "../format";

export function WriteView() {
  const { pid, revision } = useProduct();
  const draft = useAsync(() => client.myDraft(pid), [pid, revision]);
  if (draft.error) return <div className="p-6"><ErrorBanner error={draft.error} /></div>;
  if (!draft.data) return <p className="p-6 text-sm text-ink-muted">Loading draft…</p>;
  return <Editor key={draft.data.id} initial={draft.data} />;
}

type SaveState = "saved" | "dirty" | "saving" | "conflict" | "error";

function Editor({ initial }: { initial: ScriptDraft }) {
  const { pid, go } = useProduct();
  const announce = useAnnounce();
  const [scenes, setScenes] = useState<DraftScene[]>(initial.scenes);
  const [title, setTitle] = useState(initial.title);
  const [active, setActive] = useState<string | null>(initial.scenes[0]?.sceneId ?? null);
  const [focus, setFocus] = useState<{ scene: string; block: number } | null>(null);
  const [state, setState] = useState<SaveState>("saved");
  const [shared, setShared] = useState(initial.visibility === "Project");
  const [error, setError] = useState<unknown>(null);
  const version = useRef(initial.version);
  const timer = useRef<number | undefined>(undefined);

  const save = useCallback(async (next: DraftScene[], nextTitle: string) => {
    setState("saving");
    try {
      const r = await client.saveDraft(pid, initial.id, { title: nextTitle, scenes: next, expectedVersion: version.current });
      version.current = r.version;
      setState("saved");
      setError(null);
    } catch (e) {
      setError(e);
      setState(e instanceof ApiError && e.status === 409 ? "conflict" : "error");
    }
  }, [pid, initial.id]);

  const change = (next: DraftScene[], nextTitle = title) => {
    setScenes(next);
    setState("dirty");
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => save(next, nextTitle), 900);
  };
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const updateScene = (id: string, patch: Partial<DraftScene>) => change(scenes.map((s) => (s.sceneId === id ? { ...s, ...patch } : s)));
  const addScene = () => {
    const s: DraftScene = { sceneId: crypto.randomUUID(), heading: "INT. NEW LOCATION - DAY", blocks: [{ type: "action", text: "", dual: false }] };
    const i = scenes.findIndex((x) => x.sceneId === active);
    const next = [...scenes];
    next.splice(i < 0 ? next.length : i + 1, 0, s);
    change(next);
    setActive(s.sceneId);
    announce("Scene added");
  };
  const removeScene = (id: string) => {
    const next = scenes.filter((s) => s.sceneId !== id);
    change(next);
    setActive(next[0]?.sceneId ?? null);
    announce("Scene removed from draft. It will be retired when you publish.");
  };
  const moveScene = (id: string, dir: -1 | 1) => {
    const i = scenes.findIndex((s) => s.sceneId === id);
    const j = i + dir;
    if (j < 0 || j >= scenes.length) return;
    const next = [...scenes];
    [next[i], next[j]] = [next[j]!, next[i]!];
    change(next);
    announce(`Scene moved to position ${j + 1}`);
  };

  const eighths = pageEighths(scenes);
  const scene = scenes.find((s) => s.sceneId === active) ?? null;
  return (
    <div className="flex h-full flex-col">
      <PageHeader title={title}
        description={<>{scenes.length} scenes · ~{pages(eighths)} pages · {shared ? "draft shared with the project" : "draft private to you"} · <SaveBadge state={state} /></>}
        actions={<>
          <Button size="sm" disabled={state !== "saved"} onClick={async () => {
            try {
              const r = await client.saveDraft(pid, initial.id, { visibility: shared ? "Private" : "Project", expectedVersion: version.current });
              version.current = r.version;
              setShared(r.visibility === "Project");
              announce(r.visibility === "Project" ? "Draft shared read-only with the project" : "Draft is private again");
            } catch (e) { setError(e); }
          }}>{shared ? "Make private" : "Share read-only"}</Button>
          <Button size="sm" onClick={async () => { const t = await client.draftFountain(pid, initial.id, true); const url = URL.createObjectURL(new Blob([t], { type: "text/plain" })); const a = document.createElement("a"); a.href = url; a.download = `${title}.fountain`; a.click(); URL.revokeObjectURL(url); }}>Download .fountain</Button>
          <Button size="sm" variant="primary" onClick={() => go("revisions")} disabled={state !== "saved"}>Publish…</Button>
        </>} />
      {error ? <div className="px-6 pt-3"><ErrorBanner error={error} onDismiss={() => setError(null)} />{state === "conflict" && <p className="mt-1 text-[12px] text-ink-muted">Someone (or another tab) saved this draft. Reload to get the latest version; your unsaved text is still on screen.</p>}</div> : null}
      <div className="flex min-h-0 flex-1">
        <nav aria-label="Scenes" className="flex w-72 shrink-0 flex-col border-r border-line">
          <div className="border-b border-line p-3"><TextInput aria-label="Title" value={title} onChange={(e) => { setTitle(e.target.value); change(scenes, e.target.value); }} /></div>
          <ol className="flex-1 overflow-y-auto">
            {scenes.map((s, i) => (
              <li key={s.sceneId} className={cx("group flex items-start gap-2 border-l-2 px-3 py-2 text-[12px]", active === s.sceneId ? "border-ink bg-sunken" : "border-transparent")}>
                <span className="w-6 shrink-0 text-right tabular-nums text-ink-faint">{i + 1}</span>
                <button className="min-w-0 flex-1 text-left" onClick={() => setActive(s.sceneId)}>
                  <span className={cx("block truncate uppercase", active === s.sceneId ? "text-ink" : "text-ink-muted")}>{s.heading}</span>
                  <span className="text-[11px] text-ink-faint">{pages(pageEighths([s]))} pg</span>
                </button>
                <span className="hidden gap-1 text-[11px] group-hover:flex group-focus-within:flex">
                  <button aria-label="Move scene up" onClick={() => moveScene(s.sceneId, -1)}>↑</button>
                  <button aria-label="Move scene down" onClick={() => moveScene(s.sceneId, 1)}>↓</button>
                </span>
              </li>
            ))}
          </ol>
          <div className="border-t border-line p-3"><Button size="sm" className="w-full" onClick={addScene}>Add scene after current</Button></div>
        </nav>
        <div className="min-w-0 flex-1 overflow-y-auto">
          {scene ? (
            <div className="mx-auto max-w-[46rem] px-10 py-10 font-mono text-[13px] leading-[1.55]">
              <div className="mb-4 flex items-center gap-3">
                <input aria-label="Scene heading" className="flex-1 border-b border-transparent bg-transparent uppercase text-ink outline-none focus:border-line-strong"
                  value={scene.heading} onChange={(e) => updateScene(scene.sceneId, { heading: e.target.value.toUpperCase() })} />
                <button className="text-[11px] text-ink-faint underline underline-offset-4 hover:text-danger" onClick={() => removeScene(scene.sceneId)}>remove scene</button>
              </div>
              <Blocks key={scene.sceneId} scene={scene} focus={focus?.scene === scene.sceneId ? focus.block : null}
                onChange={(blocks, f) => { updateScene(scene.sceneId, { blocks }); if (f != null) setFocus({ scene: scene.sceneId, block: f }); }} />
            </div>
          ) : <p className="p-10 text-[13px] text-ink-muted">No scenes. Add one to begin.</p>}
        </div>
      </div>
    </div>
  );
}

function SaveBadge({ state }: { state: SaveState }) {
  const map = { saved: ["ok", "saved"], dirty: ["neutral", "editing"], saving: ["neutral", "saving…"], conflict: ["danger", "conflict"], error: ["danger", "not saved"] } as const;
  return <Badge tone={map[state][0]}>{map[state][1]}</Badge>;
}

function Blocks({ scene, focus, onChange }: { scene: DraftScene; focus: number | null; onChange: (blocks: ScriptBlock[], focus?: number) => void }) {
  const refs = useRef<(HTMLTextAreaElement | null)[]>([]);
  useLayoutEffect(() => { if (focus != null) refs.current[focus]?.focus(); }, [focus, scene.blocks.length]);
  useLayoutEffect(() => { refs.current.forEach((r) => { if (r) { r.style.height = "0px"; r.style.height = `${r.scrollHeight}px`; } }); });
  const blocks = scene.blocks;
  const set = (i: number, patch: Partial<ScriptBlock>, f?: number) => onChange(blocks.map((b, j) => (j === i ? { ...b, ...patch } : b)), f);
  const onKey = (i: number) => (e: KeyboardEvent<HTMLTextAreaElement>) => {
    const b = blocks[i]!;
    const el = e.currentTarget;
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      const before = b.text.slice(0, el.selectionStart);
      const after = b.text.slice(el.selectionEnd);
      const next = [...blocks];
      next[i] = { ...b, text: before };
      next.splice(i + 1, 0, { type: NEXT[b.type] ?? "action", text: after, dual: false });
      onChange(next, i + 1);
    } else if (e.key === "Tab") {
      e.preventDefault();
      const idx = BLOCK_TYPES.indexOf(b.type as never);
      const t = BLOCK_TYPES[(idx + (e.shiftKey ? -1 : 1) + BLOCK_TYPES.length) % BLOCK_TYPES.length]!;
      set(i, { type: t }, i);
    } else if (e.key === "Backspace" && b.text === "" && blocks.length > 1) {
      e.preventDefault();
      onChange(blocks.filter((_, j) => j !== i), Math.max(0, i - 1));
    } else if ((e.metaKey || e.ctrlKey) && (e.key === "ArrowUp" || e.key === "ArrowDown")) {
      e.preventDefault();
      refs.current[Math.min(blocks.length - 1, Math.max(0, i + (e.key === "ArrowUp" ? -1 : 1)))]?.focus();
    }
  };
  return (
    <div>
      {blocks.map((b, i) => (
        <div key={i} className="group relative">
          <span className="pointer-events-none absolute -left-24 top-[0.85rem] hidden w-20 text-right text-[10px] uppercase tracking-[0.08em] text-ink-faint group-focus-within:block">{b.type}</span>
          <textarea ref={(el) => { refs.current[i] = el; }} aria-label={`${b.type} block`} rows={1} spellCheck
            className={cx(blockClass(b.type), "resize-none overflow-hidden bg-transparent text-ink outline-none placeholder:text-ink-faint")}
            placeholder={b.type === "character" ? "NAME" : b.type === "action" ? "Action…" : ""}
            value={b.text} onChange={(e) => set(i, { text: b.type === "character" || b.type === "transition" ? e.target.value.toUpperCase() : e.target.value })} onKeyDown={onKey(i)} />
        </div>
      ))}
    </div>
  );
}
