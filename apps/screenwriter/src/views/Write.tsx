import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent } from "react";
import { ApiError, client, downloadText, type DraftScene, type ScriptBlock, type ScriptDraft } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, ErrorBanner, Field, PageHeader, Select, TextInput, cx, useAnnounce, useAsync, useProduct, useUndoRedo } from "@filmos/design-system";
import { BLOCK_TYPES, NEXT, blockClass, pageEighths, pages, scenePageEighths } from "../format";

export function WriteView() {
  const { pid, revision } = useProduct();
  const draft = useAsync(() => client.myDraft(pid), [pid, revision]);
  if (draft.error) return <div className="p-6"><ErrorBanner error={draft.error} /></div>;
  if (!draft.data) return <p className="p-6 text-sm text-ink-muted">Loading draft…</p>;
  return <Editor key={`${draft.data.id}:${draft.data.baseRevisionId ?? ""}`} initial={draft.data} onReload={draft.reload} />;
}

type SaveState = "saved" | "dirty" | "saving" | "conflict" | "error";

interface DraftSnapshot {
  title: string;
  titlePage: Record<string, string>;
  scenes: DraftScene[];
}

function Editor({ initial, onReload }: { initial: ScriptDraft; onReload: () => void }) {
  const { pid, go, changed } = useProduct();
  const announce = useAnnounce();
  const history = useUndoRedo<DraftSnapshot>({ title: initial.title, titlePage: initial.titlePage, scenes: initial.scenes }, 80);
  const { title, titlePage, scenes } = history.value;
  const [active, setActive] = useState<string | null>(initial.scenes[0]?.sceneId ?? null);
  const [focus, setFocus] = useState<{ scene: string; block: number } | null>(null);
  const [state, setState] = useState<SaveState>("saved");
  const [shared, setShared] = useState(initial.visibility === "Project");
  const [focusMode, setFocusMode] = useState(false);
  const [metaDrawer, setMetaDrawer] = useState<"titlePage" | "import" | "reset" | null>(null);
  const [error, setError] = useState<unknown>(null);
  const version = useRef(initial.version);
  const timer = useRef<number | undefined>(undefined);

  const projectChars = useAsync(() => client.characters(pid), [pid]);
  const characterSuggestions = useMemo(() => {
    const names = new Set<string>();
    for (const c of projectChars.data ?? []) names.add(c.name.toUpperCase());
    for (const s of scenes) {
      for (const b of s.blocks) {
        if (b.type === "character" && b.text.trim()) names.add(b.text.trim().replace(/\s*\([^)]*\)\s*$/, "").toUpperCase());
      }
    }
    return Array.from(names).sort();
  }, [projectChars.data, scenes]);

  const save = useCallback(async (snap: DraftSnapshot, force = false) => {
    setState("saving");
    try {
      const r = await client.saveDraft(pid, initial.id, {
        title: snap.title,
        titlePage: snap.titlePage,
        scenes: snap.scenes,
        expectedVersion: force ? undefined : version.current,
      });
      version.current = r.version;
      setState("saved");
      setError(null);
    } catch (e) {
      setError(e);
      setState(e instanceof ApiError && e.status === 409 ? "conflict" : "error");
    }
  }, [pid, initial.id]);

  const scheduleSave = useCallback((snap: DraftSnapshot) => {
    setState("dirty");
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => void save(snap), 850);
  }, [save]);

  const commit = useCallback((next: DraftSnapshot) => {
    history.set(next);
    scheduleSave(next);
  }, [history, scheduleSave]);

  useEffect(() => () => window.clearTimeout(timer.current), []);

  // Global Undo / Redo shortcuts (⌘Z / ⌘Shift+Z / Ctrl+Y)
  useEffect(() => {
    const onKey = (e: globalThis.KeyboardEvent) => {
      if (!(e.metaKey || e.ctrlKey)) return;
      const k = e.key.toLowerCase();
      if (k === "z" && !e.shiftKey && history.canUndo) {
        e.preventDefault();
        history.undo();
        announce("Undone");
      } else if (((k === "z" && e.shiftKey) || k === "y") && history.canRedo) {
        e.preventDefault();
        history.redo();
        announce("Redone");
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [history, announce]);

  // Trigger autosave after undo/redo changes history.value
  const prevSnap = useRef(history.value);
  useEffect(() => {
    if (prevSnap.current !== history.value) {
      prevSnap.current = history.value;
      scheduleSave(history.value);
    }
  }, [history.value, scheduleSave]);

  const updateScene = (id: string, patch: Partial<DraftScene>) =>
    commit({ ...history.value, scenes: scenes.map((s) => (s.sceneId === id ? { ...s, ...patch } : s)) });

  const addScene = () => {
    const s: DraftScene = { sceneId: crypto.randomUUID(), heading: "INT. NEW LOCATION - DAY", blocks: [{ type: "action", text: "", dual: false }] };
    const i = scenes.findIndex((x) => x.sceneId === active);
    const next = [...scenes];
    next.splice(i < 0 ? next.length : i + 1, 0, s);
    commit({ ...history.value, scenes: next });
    setActive(s.sceneId);
    setFocus({ scene: s.sceneId, block: 0 });
    announce("Scene added");
  };

  const removeScene = (id: string) => {
    const next = scenes.filter((s) => s.sceneId !== id);
    commit({ ...history.value, scenes: next });
    setActive(next[0]?.sceneId ?? null);
    announce("Scene removed from draft. It will be retired when you publish.");
  };

  const moveScene = (id: string, dir: -1 | 1) => {
    const i = scenes.findIndex((s) => s.sceneId === id);
    const j = i + dir;
    if (j < 0 || j >= scenes.length) return;
    const next = [...scenes];
    [next[i], next[j]] = [next[j]!, next[i]!];
    commit({ ...history.value, scenes: next });
    announce(`Scene moved to position ${j + 1}`);
  };

  const reloadLatest = async () => {
    try {
      const latest = await client.draft(pid, initial.id);
      version.current = latest.version;
      history.reset({ title: latest.title, titlePage: latest.titlePage, scenes: latest.scenes });
      prevSnap.current = { title: latest.title, titlePage: latest.titlePage, scenes: latest.scenes };
      setState("saved");
      setError(null);
      announce("Reloaded latest draft");
    } catch (e) {
      setError(e);
    }
  };

  const eighths = pageEighths(scenes);
  const scene = scenes.find((s) => s.sceneId === active) ?? null;

  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title={title}
        description={<>{scenes.length} scenes · ~{pages(eighths)} pages · {shared ? "draft shared with the project" : "draft private to you"} · <SaveBadge state={state} /></>}
        actions={
          <>
            <Button size="sm" disabled={!history.canUndo} onClick={() => history.undo()} title="Undo (⌘Z)">Undo</Button>
            <Button size="sm" disabled={!history.canRedo} onClick={() => history.redo()} title="Redo (⌘⇧Z)">Redo</Button>
            <Button size="sm" onClick={() => setFocusMode((m) => !m)}>{focusMode ? "Show outline" : "Focus mode"}</Button>
            <Button size="sm" onClick={() => setMetaDrawer("titlePage")}>Title page</Button>
            <Button size="sm" onClick={() => setMetaDrawer("import")}>Import .fountain</Button>
            <Button size="sm" onClick={() => setMetaDrawer("reset")}>Reset</Button>
            <Button size="sm" disabled={state !== "saved"} onClick={async () => {
              try {
                const r = await client.saveDraft(pid, initial.id, { visibility: shared ? "Private" : "Project", expectedVersion: version.current });
                version.current = r.version;
                setShared(r.visibility === "Project");
                announce(r.visibility === "Project" ? "Draft shared read-only with the project" : "Draft is private again");
              } catch (e) { setError(e); }
            }}>{shared ? "Make private" : "Share read-only"}</Button>
            <Button size="sm" onClick={async () => {
              try {
                const t = await client.draftFountain(pid, initial.id, true);
                downloadText(`${title || "screenplay"}.fountain`, t);
                announce("Downloaded .fountain with Film OS identity markers");
              } catch (e) { setError(e); }
            }}>Download .fountain</Button>
            <Button size="sm" variant="primary" onClick={() => go("revisions")} disabled={state !== "saved"}>Publish…</Button>
          </>
        }
      />
      {error ? (
        <div className="no-print px-6 pt-3">
          <ErrorBanner error={error} onDismiss={() => setError(null)} />
          {state === "conflict" && (
            <div className="mt-2 flex flex-wrap items-center gap-3 border border-warn/40 bg-warn-soft px-3 py-2 text-[12px] text-ink">
              <span>Another session saved a newer version of this draft.</span>
              <Button size="sm" onClick={reloadLatest}>Reload latest</Button>
              <Button size="sm" variant="danger" onClick={() => void save(history.value, true)}>Force overwrite</Button>
            </div>
          )}
        </div>
      ) : null}
      <div className="flex min-h-0 flex-1">
        {!focusMode && (
          <nav aria-label="Scenes" className="no-print flex w-72 shrink-0 flex-col border-r border-line bg-surface">
            <div className="border-b border-line p-3">
              <TextInput aria-label="Title" value={title} onChange={(e) => commit({ ...history.value, title: e.target.value })} />
            </div>
            <ol className="flex-1 overflow-y-auto">
              {scenes.map((s, i) => (
                <li key={s.sceneId} className={cx("group flex items-start gap-2 border-l-2 px-3 py-2 text-[12px] transition-colors", active === s.sceneId ? "border-accent bg-accent-soft" : "border-transparent hover:bg-sunken/50")}>
                  <span className="w-6 shrink-0 text-right tabular-nums text-ink-faint">{i + 1}</span>
                  <button type="button" className="min-w-0 flex-1 text-left" onClick={() => setActive(s.sceneId)}>
                    <span className={cx("block truncate uppercase", active === s.sceneId ? "text-ink" : "text-ink-muted")}>{s.heading}</span>
                    <span className="text-[11px] text-ink-faint">{pages(scenePageEighths(s.blocks))} pg</span>
                  </button>
                  <span className="hidden gap-1 text-[11px] group-hover:flex group-focus-within:flex">
                    <button type="button" aria-label="Move scene up" onClick={() => moveScene(s.sceneId, -1)}>↑</button>
                    <button type="button" aria-label="Move scene down" onClick={() => moveScene(s.sceneId, 1)}>↓</button>
                  </span>
                </li>
              ))}
            </ol>
            <div className="border-t border-line p-3"><Button size="sm" className="w-full" onClick={addScene}>Add scene after current</Button></div>
          </nav>
        )}
        <div className="min-w-0 flex-1 overflow-y-auto px-4 py-6">
          {scene ? (
            <div className="surface-card mx-auto max-w-[46rem] px-10 py-10 text-[13px] leading-[1.55]" style={{ fontFamily: "var(--font-script)" }}>
              <div className="mb-2 flex items-center gap-3">
                <input
                  aria-label="Scene heading"
                  className="flex-1 border-b border-transparent bg-transparent font-semibold uppercase text-ink outline-none focus:border-line-strong"
                  value={scene.heading}
                  onChange={(e) => updateScene(scene.sceneId, { heading: e.target.value.toUpperCase() })}
                />
                <button type="button" className="no-print text-[11px] text-ink-faint underline underline-offset-4 hover:text-danger" onClick={() => removeScene(scene.sceneId)}>remove scene</button>
              </div>
              <input
                aria-label="Scene synopsis"
                placeholder="Optional scene synopsis…"
                className="no-print mb-5 w-full border-b border-transparent bg-transparent text-[12px] italic text-ink-muted outline-none placeholder:text-ink-faint focus:border-line"
                value={scene.synopsis ?? ""}
                onChange={(e) => updateScene(scene.sceneId, { synopsis: e.target.value || null })}
              />
              <p className="no-print mb-4 font-mono text-[11px] text-ink-faint">
                Enter: new block · Ctrl+] / Ctrl+[: cycle type · Tab: navigate controls · ↑/↓ at boundary: move across blocks · Esc: blur
              </p>
              <datalist id="filmos-characters">
                {characterSuggestions.map((n) => <option key={n} value={n} />)}
              </datalist>
              <Blocks
                key={scene.sceneId}
                scene={scene}
                focus={focus?.scene === scene.sceneId ? focus.block : null}
                characters={characterSuggestions}
                onChange={(blocks, f) => {
                  updateScene(scene.sceneId, { blocks });
                  if (f != null) setFocus({ scene: scene.sceneId, block: f });
                }}
              />
            </div>
          ) : (
            <p className="p-10 text-[13px] text-ink-muted">No scenes. Add one to begin.</p>
          )}
        </div>
      </div>
      {metaDrawer === "titlePage" && (
        <TitlePageDrawer
          titlePage={titlePage}
          onClose={() => setMetaDrawer(null)}
          onSave={(tp) => { commit({ ...history.value, titlePage: tp }); setMetaDrawer(null); announce("Title page updated"); }}
        />
      )}
      {metaDrawer === "import" && (
        <ImportFountainDrawer
          pid={pid}
          draftId={initial.id}
          draftVersion={() => version.current}
          onClose={() => setMetaDrawer(null)}
          onImported={() => { setMetaDrawer(null); changed(); onReload(); }}
        />
      )}
      {metaDrawer === "reset" && (
        <ResetDraftDrawer
          pid={pid}
          draftId={initial.id}
          draftVersion={version.current}
          onClose={() => setMetaDrawer(null)}
          onReset={(next) => {
            version.current = next.version;
            history.reset({ title: next.title, titlePage: next.titlePage, scenes: next.scenes });
            prevSnap.current = { title: next.title, titlePage: next.titlePage, scenes: next.scenes };
            setActive(next.scenes[0]?.sceneId ?? null);
            setState("saved");
            setMetaDrawer(null);
            announce("Draft reset to revision");
          }}
        />
      )}
    </div>
  );
}

function SaveBadge({ state }: { state: SaveState }) {
  const map = { saved: ["ok", "saved"], dirty: ["neutral", "editing"], saving: ["neutral", "saving…"], conflict: ["danger", "conflict"], error: ["danger", "not saved"] } as const;
  return <Badge tone={map[state][0]}>{map[state][1]}</Badge>;
}

function Blocks({ scene, focus, characters, onChange }: {
  scene: DraftScene; focus: number | null; characters: string[];
  onChange: (blocks: ScriptBlock[], focus?: number) => void;
}) {
  const refs = useRef<(HTMLTextAreaElement | null)[]>([]);
  const [focusedIdx, setFocusedIdx] = useState<number | null>(null);
  useLayoutEffect(() => { if (focus != null) refs.current[focus]?.focus(); }, [focus, scene.blocks.length]);
  useLayoutEffect(() => { refs.current.forEach((r) => { if (r) { r.style.height = "0px"; r.style.height = `${r.scrollHeight}px`; } }); });
  const blocks = scene.blocks;
  const set = (i: number, patch: Partial<ScriptBlock>, f?: number) => onChange(blocks.map((b, j) => (j === i ? { ...b, ...patch } : b)), f);

  const cycleType = (i: number, dir: 1 | -1) => {
    const b = blocks[i]!;
    const idx = BLOCK_TYPES.indexOf(b.type as never);
    const t = BLOCK_TYPES[(idx + dir + BLOCK_TYPES.length) % BLOCK_TYPES.length]!;
    set(i, { type: t }, i);
  };

  const onKey = (i: number) => (e: KeyboardEvent<HTMLTextAreaElement>) => {
    const b = blocks[i]!;
    const el = e.currentTarget;
    if (e.key === "Escape") {
      e.preventDefault();
      el.blur();
      return;
    }
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      const before = b.text.slice(0, el.selectionStart);
      const after = b.text.slice(el.selectionEnd);
      const next = [...blocks];
      next[i] = { ...b, text: before };
      next.splice(i + 1, 0, { type: NEXT[b.type] ?? "action", text: after, dual: false });
      onChange(next, i + 1);
    } else if ((e.ctrlKey || e.metaKey) && (e.key === "]" || e.key === "[")) {
      // Non-trapping block type cycling (WCAG 2.1.2: Tab remains free for focus movement).
      e.preventDefault();
      cycleType(i, e.key === "]" ? 1 : -1);
    } else if (e.key === "Backspace" && b.text === "" && blocks.length > 1) {
      e.preventDefault();
      onChange(blocks.filter((_, j) => j !== i), Math.max(0, i - 1));
    } else if (e.key === "ArrowUp" && el.selectionStart === 0 && el.selectionEnd === 0 && i > 0) {
      e.preventDefault();
      const prev = refs.current[i - 1];
      if (prev) { prev.focus(); prev.setSelectionRange(prev.value.length, prev.value.length); }
    } else if (e.key === "ArrowDown" && el.selectionStart === el.value.length && el.selectionEnd === el.value.length && i < blocks.length - 1) {
      e.preventDefault();
      const next = refs.current[i + 1];
      if (next) { next.focus(); next.setSelectionRange(0, 0); }
    }
  };

  return (
    <div>
      {blocks.map((b, i) => {
        const showSuggestions = focusedIdx === i && b.type === "character" && b.text.length > 0;
        const matchingChars = showSuggestions
          ? characters.filter((c) => c.startsWith(b.text.toUpperCase()) && c !== b.text.toUpperCase()).slice(0, 5)
          : [];
        return (
          <div key={i} className="group relative">
            <div className="no-print mb-0.5 flex items-center gap-2 font-mono text-[10px] text-ink-faint opacity-0 transition-opacity focus-within:opacity-100 group-hover:opacity-100">
              <select
                aria-label={`Block ${i + 1} type`}
                value={b.type}
                onChange={(e) => set(i, { type: e.target.value })}
                className="border border-line bg-canvas px-1 py-0.5 text-[10px] uppercase text-ink-muted"
              >
                {BLOCK_TYPES.map((t) => <option key={t} value={t}>{t.replace("_", " ")}</option>)}
              </select>
              {b.type === "character" && (
                <label className="flex items-center gap-1 text-ink-muted">
                  <input type="checkbox" checked={b.dual} onChange={(e) => set(i, { dual: e.target.checked })} />
                  dual dialogue
                </label>
              )}
              {blocks.length > 1 && (
                <button type="button" onClick={() => onChange(blocks.filter((_, j) => j !== i))} className="ml-auto hover:text-danger">delete</button>
              )}
            </div>
            {b.type === "page_break" ? (
              <div className={blockClass("page_break")}>page break</div>
            ) : (
              <textarea
                ref={(el) => { refs.current[i] = el; }}
                aria-label={`${b.type} block`}
                rows={1}
                spellCheck
                onFocus={() => setFocusedIdx(i)}
                onBlur={() => setTimeout(() => setFocusedIdx((cur) => (cur === i ? null : cur)), 150)}
                className={cx(blockClass(b.type), "resize-none overflow-hidden bg-transparent text-ink outline-none placeholder:text-ink-faint")}
                placeholder={b.type === "character" ? "NAME" : b.type === "action" ? "Action…" : b.type === "section" ? "# ACT I" : b.type === "synopsis" ? "= Synopsis…" : ""}
                value={b.text}
                onChange={(e) => set(i, { text: b.type === "character" || b.type === "transition" ? e.target.value.toUpperCase() : e.target.value })}
                onKeyDown={onKey(i)}
              />
            )}
            {matchingChars.length > 0 && (
              <div className="no-print ml-[37%] mt-1 flex flex-wrap gap-1 font-mono text-[11px]">
                {matchingChars.map((c) => (
                  <button
                    key={c}
                    type="button"
                    onMouseDown={(e) => { e.preventDefault(); set(i, { text: c }, i); }}
                    className="border border-line bg-surface px-1.5 py-0.5 text-ink-muted hover:border-ink hover:text-ink"
                  >
                    {c}
                  </button>
                ))}
              </div>
            )}
          </div>
        );
      })}
      <div className="no-print mt-4">
        <Button size="sm" onClick={() => onChange([...blocks, { type: "action", text: "", dual: false }], blocks.length)}>+ Add block</Button>
      </div>
    </div>
  );
}

function TitlePageDrawer({ titlePage, onClose, onSave }: { titlePage: Record<string, string>; onClose: () => void; onSave: (tp: Record<string, string>) => void }) {
  const [f, setF] = useState({
    Credit: titlePage.Credit ?? "Written by",
    Author: titlePage.Author ?? "",
    Source: titlePage.Source ?? "",
    "Draft date": titlePage["Draft date"] ?? "",
    Contact: titlePage.Contact ?? "",
    Notes: titlePage.Notes ?? "",
  });
  return (
    <Drawer title="Title page" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" onClick={() => {
      const cleaned = Object.fromEntries(Object.entries(f).filter(([, v]) => v.trim().length > 0));
      onSave(cleaned);
    }}>Apply</Button></>}>
      <Field label="Credit"><TextInput value={f.Credit} onChange={(e) => setF({ ...f, Credit: e.target.value })} /></Field>
      <Field label="Author"><TextInput value={f.Author} onChange={(e) => setF({ ...f, Author: e.target.value })} /></Field>
      <Field label="Source"><TextInput value={f.Source} onChange={(e) => setF({ ...f, Source: e.target.value })} /></Field>
      <Field label="Draft date"><TextInput value={f["Draft date"]} onChange={(e) => setF({ ...f, "Draft date": e.target.value })} /></Field>
      <Field label="Contact"><TextInput value={f.Contact} onChange={(e) => setF({ ...f, Contact: e.target.value })} /></Field>
      <Field label="Notes"><TextInput value={f.Notes} onChange={(e) => setF({ ...f, Notes: e.target.value })} /></Field>
    </Drawer>
  );
}

function ImportFountainDrawer({ pid, draftId, draftVersion, onClose, onImported }: {
  pid: string; draftId: string; draftVersion: () => number; onClose: () => void; onImported: () => void;
}) {
  const [file, setFile] = useState<File | null>(null);
  const [manifest, setManifest] = useState<File | null>(null);
  const [loadIntoDraft, setLoadIntoDraft] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const announce = useAnnounce();

  const submit = async () => {
    if (!file) return;
    setBusy(true);
    setError(null);
    try {
      const res = await client.importFountain(pid, file, file.name, manifest);
      if (loadIntoDraft && res.run.screenplayRevisionId) {
        await client.resetDraft(pid, draftId, { revisionId: res.run.screenplayRevisionId, expectedVersion: draftVersion() });
      }
      announce(`Imported ${res.scenes.length} scene(s) from ${file.name}`);
      onImported();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Drawer title="Import Fountain script" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" disabled={!file || busy} onClick={submit}>{busy ? "Importing…" : "Import"}</Button></>}>
      <ErrorBanner error={error} onDismiss={() => setError(null)} />
      <Field label="Fountain file (.fountain)"><input type="file" accept=".fountain,.txt" onChange={(e) => setFile(e.target.files?.[0] ?? null)} /></Field>
      <Field label="Companion manifest (.filmos.json, optional)"><input type="file" accept=".json" onChange={(e) => setManifest(e.target.files?.[0] ?? null)} /></Field>
      <label className="flex items-center gap-2 text-[12px] text-ink-muted">
        <input type="checkbox" checked={loadIntoDraft} onChange={(e) => setLoadIntoDraft(e.target.checked)} />
        Load imported revision into my working draft
      </label>
    </Drawer>
  );
}

function ResetDraftDrawer({ pid, draftId, draftVersion, onClose, onReset }: {
  pid: string; draftId: string; draftVersion: number; onClose: () => void; onReset: (d: ScriptDraft) => void;
}) {
  const revs = useAsync(() => client.screenplayRevisions(pid), [pid]);
  const [revId, setRevId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  return (
    <Drawer title="Reset draft from revision" onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="danger" disabled={busy} onClick={async () => {
      setBusy(true); setError(null);
      try {
        const d = await client.resetDraft(pid, draftId, { revisionId: revId || undefined, expectedVersion: draftVersion });
        onReset(d);
      } catch (e) { setError(e); } finally { setBusy(false); }
    }}>Reset draft</Button></>}>
      <p className="text-[12px] text-ink-muted">Replaces your unpublished working draft with the scenes from a published revision.</p>
      <ErrorBanner error={error ?? revs.error} onDismiss={() => setError(null)} />
      <Field label="Revision">
        <Select value={revId} onChange={(e) => setRevId(e.target.value)}>
          <option value="">Latest published revision</option>
          {(revs.data ?? []).map((r) => <option key={r.id} value={r.id}>{r.label} ({r.sceneCount} scenes)</option>)}
        </Select>
      </Field>
    </Drawer>
  );
}
