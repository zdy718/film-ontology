import { useCallback, useEffect, useMemo, useRef, useState } from "react";

// ---------- Shared Undo / Redo manager (spec §9, §26) ----------
export interface UndoRedo<T> {
  value: T;
  set: (next: T | ((prev: T) => T)) => void;
  reset: (next: T) => void;
  undo: () => void;
  redo: () => void;
  canUndo: boolean;
  canRedo: boolean;
  historyLength: number;
}

export function useUndoRedo<T>(initial: T, maxDepth = 50): UndoRedo<T> {
  const [state, setState] = useState<{ past: T[]; present: T; future: T[] }>({ past: [], present: initial, future: [] });

  const set = useCallback(
    (next: T | ((prev: T) => T)) => {
      setState((s) => {
        const value = typeof next === "function" ? (next as (p: T) => T)(s.present) : next;
        if (Object.is(value, s.present)) return s;
        const past = s.past.length >= maxDepth ? [...s.past.slice(1), s.present] : [...s.past, s.present];
        return { past, present: value, future: [] };
      });
    },
    [maxDepth],
  );

  const reset = useCallback((next: T) => {
    setState({ past: [], present: next, future: [] });
  }, []);

  const undo = useCallback(() => {
    setState((s) => {
      if (s.past.length === 0) return s;
      const prev = s.past[s.past.length - 1]!;
      return { past: s.past.slice(0, -1), present: prev, future: [s.present, ...s.future] };
    });
  }, []);

  const redo = useCallback(() => {
    setState((s) => {
      if (s.future.length === 0) return s;
      const next = s.future[0]!;
      return { past: [...s.past, s.present], present: next, future: s.future.slice(1) };
    });
  }, []);

  return {
    value: state.present,
    set,
    reset,
    undo,
    redo,
    canUndo: state.past.length > 0,
    canRedo: state.future.length > 0,
    historyLength: state.past.length,
  };
}

// ---------- Shared Command Palette (spec §9, §26) ----------
export interface CommandItem {
  id: string;
  label: string;
  group?: string;
  shortcut?: string;
  keywords?: string;
  run: () => void;
}

export function CommandPalette({ open, onClose, commands }: { open: boolean; onClose: () => void; commands: CommandItem[] }) {
  const [query, setQuery] = useState("");
  const [selected, setSelected] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);
  const previousFocus = useRef<HTMLElement | null>(null);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return commands;
    return commands.filter(
      (c) =>
        c.label.toLowerCase().includes(q) ||
        (c.group?.toLowerCase().includes(q) ?? false) ||
        (c.keywords?.toLowerCase().includes(q) ?? false),
    );
  }, [commands, query]);

  useEffect(() => {
    if (open) {
      previousFocus.current = document.activeElement as HTMLElement | null;
      setQuery("");
      setSelected(0);
      requestAnimationFrame(() => inputRef.current?.focus());
    } else if (previousFocus.current) {
      previousFocus.current.focus();
      previousFocus.current = null;
    }
  }, [open]);

  useEffect(() => {
    setSelected((s) => (filtered.length === 0 ? 0 : Math.min(s, filtered.length - 1)));
  }, [filtered.length]);

  if (!open) return null;

  const exec = (cmd: CommandItem) => {
    onClose();
    cmd.run();
  };

  return (
    <div className="no-print fixed inset-0 z-50 flex items-start justify-center bg-black/35 px-4 pt-20 backdrop-blur-[1px]" onClick={onClose}>
      <div
        role="dialog"
        aria-modal="true"
        aria-label="Command palette"
        className="w-full max-w-lg overflow-hidden rounded-sm border border-line-strong bg-surface shadow-2xl"
        onClick={(e) => e.stopPropagation()}
        onKeyDown={(e) => {
          if (e.key === "Escape") {
            e.preventDefault();
            onClose();
          } else if (e.key === "ArrowDown") {
            e.preventDefault();
            setSelected((s) => (filtered.length === 0 ? 0 : (s + 1) % filtered.length));
          } else if (e.key === "ArrowUp") {
            e.preventDefault();
            setSelected((s) => (filtered.length === 0 ? 0 : (s - 1 + filtered.length) % filtered.length));
          } else if (e.key === "Enter" && filtered[selected]) {
            e.preventDefault();
            exec(filtered[selected]!);
          } else if (e.key === "Tab") {
            e.preventDefault();
            inputRef.current?.focus();
          }
        }}
      >
        <div className="flex items-center gap-2.5 border-b border-line px-4 py-3">
          <span className="font-mono text-xs font-semibold text-accent" aria-hidden>⌘K</span>
          <input
            ref={inputRef}
            type="text"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Type a view, module, or command…"
            aria-label="Search commands"
            className="w-full bg-transparent text-[13px] text-ink placeholder:text-ink-faint focus:outline-none"
          />
          <button type="button" onClick={onClose} className="cursor-pointer font-mono text-[11px] text-ink-faint hover:text-ink">esc</button>
        </div>
        <ul role="listbox" aria-label="Commands" className="max-h-80 overflow-y-auto p-1.5">
          {filtered.length === 0 ? (
            <li className="px-4 py-6 text-center text-xs text-ink-faint">No matching commands.</li>
          ) : (
            filtered.map((cmd, i) => (
              <li key={cmd.id} role="option" aria-selected={i === selected}>
                <button
                  type="button"
                  onMouseEnter={() => setSelected(i)}
                  onClick={() => exec(cmd)}
                  className={`flex w-full cursor-pointer items-center justify-between gap-3 rounded-xs px-3 py-2 text-left text-[13px] transition-colors ${
                    i === selected ? "bg-accent-soft text-ink" : "text-ink-muted hover:text-ink"
                  }`}
                >
                  <span>
                    {cmd.group && <span className="mr-2 font-mono text-[10px] uppercase tracking-wider text-ink-faint">{cmd.group}</span>}
                    <span className={i === selected ? "font-medium text-ink" : ""}>{cmd.label}</span>
                  </span>
                  {cmd.shortcut && <kbd className="rounded-xs border border-line bg-canvas px-1.5 py-0.5 font-mono text-[10px] text-ink-faint">{cmd.shortcut}</kbd>}
                </button>
              </li>
            ))
          )}
        </ul>
      </div>
    </div>
  );
}
