import {
  createContext, useCallback, useContext, useEffect, useMemo, useRef, useState,
  type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes,
} from "react";
import { ApiError, client, useDevSession, type User } from "@filmos/ontology-sdk";
import { CommandPalette, type CommandItem } from "./primitives";

export const cx = (...c: (string | false | null | undefined)[]) => c.filter(Boolean).join(" ");

// ---------- Buttons & inputs ----------
type Variant = "primary" | "secondary" | "ghost" | "danger";
const variants: Record<Variant, string> = {
  primary: "bg-accent text-on-accent hover:bg-accent-strong border border-accent disabled:bg-transparent disabled:text-ink-faint disabled:border-line disabled:opacity-100",
  secondary: "bg-transparent text-ink border border-line-strong hover:border-ink",
  ghost: "bg-transparent text-ink-muted hover:text-ink border border-transparent underline decoration-line-strong underline-offset-4 hover:decoration-ink !px-1",
  danger: "bg-transparent text-danger border border-danger/40 hover:bg-danger-soft hover:border-danger",
};

export function Button({ variant = "secondary", size = "md", className, ...rest }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; size?: "sm" | "md" }) {
  return (
    <button
      type="button"
      {...rest}
      className={cx(
        "inline-flex items-center gap-1.5 whitespace-nowrap transition-colors disabled:opacity-40 disabled:cursor-not-allowed",
        size === "sm" ? "px-2 py-0.5 text-xs" : "px-3 py-1.5 text-[13px]",
        variants[variant], className,
      )}
    />
  );
}

export function IconButton({ label, children, className, ...rest }: ButtonHTMLAttributes<HTMLButtonElement> & { label: string }) {
  return (
    <button type="button" aria-label={label} title={label} {...rest}
      className={cx("inline-flex h-7 w-7 items-center justify-center text-ink-muted hover:bg-sunken hover:text-ink disabled:opacity-30", className)}>
      {children}
    </button>
  );
}

export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return (
    <label className="block space-y-1">
      <span className="section-label block">{label}</span>
      {children}
      {hint && <span className="block text-xs text-ink-faint">{hint}</span>}
    </label>
  );
}

const inputBase = "border border-line bg-canvas text-ink placeholder:text-ink-faint hover:border-line-strong focus:border-ink focus:outline-none";

/**
 * Size defaults a caller may override. `cx` only concatenates, so if both `h-8` and `h-7` were present the stylesheet's
 * order would decide (and text could end up clipped). A default is dropped when the caller's className has a class
 * from the same group.
 */
const SIZE_GROUPS: [RegExp, string][] = [
  [/(^|\s)(!?)w-/, "w"], [/(^|\s)(!?)h-/, "h"], [/(^|\s)(!?)p[xlr]?-/, "px"], [/(^|\s)(!?)p[yt]?-/, "py"],
  [/(^|\s)(!?)text-(\[\d|xs|sm|base|lg|xl)/, "text"], [/(^|\s)(!?)leading-/, "leading"],
];
function sized(defaults: Record<string, string>, className?: string) {
  const own = className ?? "";
  const keep = Object.entries(defaults).filter(([group]) => !SIZE_GROUPS.some(([re, g]) => g === group && re.test(own))).map(([, c]) => c);
  return cx(inputBase, ...keep, own);
}
const fieldSize = { w: "w-full", px: "px-2.5", py: "py-1.5", text: "text-[13px]" };

export const TextInput = (p: InputHTMLAttributes<HTMLInputElement>) => <input {...p} className={sized(fieldSize, p.className)} />;
export const TextArea = (p: TextareaHTMLAttributes<HTMLTextAreaElement>) => <textarea {...p} className={sized({ ...fieldSize, h: "min-h-20" }, p.className)} />;
/** Selects are centred by height, not vertical padding, so a compact `h-7` never pushes the text out of the box. */
export const Select = (p: SelectHTMLAttributes<HTMLSelectElement>) => (
  <select {...p} className={sized({ w: "w-full", h: "h-[34px]", px: "pl-2.5 pr-7", py: "py-0", text: "text-[13px]", leading: "leading-normal" }, p.className)} />
);

// ---------- Status ----------
type Tone = "neutral" | "accent" | "ok" | "warn" | "danger";
const tones: Record<Tone, string> = {
  neutral: "bg-transparent text-ink-muted border-line-strong",
  accent: "bg-accent-soft text-ink border-line-strong",
  ok: "bg-ok-soft text-ok border-ok/40",
  warn: "bg-warn-soft text-warn border-warn/40",
  danger: "bg-danger-soft text-danger border-danger/40",
};

/** Status badge. Always carries text so that colour is never the only cue (WCAG 1.4.1). */
export function Badge({ tone = "neutral", children, title }: { tone?: Tone; children: ReactNode; title?: string }) {
  return <span title={title} className={cx("inline-flex items-center gap-1 whitespace-nowrap border px-1.5 py-[3px] text-[11px] lowercase leading-none", tones[tone])}>{children}</span>;
}

const kindGlyph: Record<string, string> = { idea: "◇", event: "◆", scene: "▭", character: "●", provisional: "○", sequence: "▤" };
export function KindTag({ kind }: { kind: string }) {
  const k = kind.toLowerCase().replace("storyevent", "event");
  return (
    <span className="inline-flex items-center gap-1.5 text-[11px] lowercase tracking-wide"
      style={{ color: `var(--color-kind-${k}, var(--color-ink-muted))` }}>
      <span aria-hidden>{kindGlyph[k] ?? "•"}</span>{k}
    </span>
  );
}

export function EmptyState({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="border border-dashed border-line px-6 py-10 text-center">
      <p className="text-ink">{title}</p>
      {children && <div className="mt-1 text-sm text-ink-muted">{children}</div>}
    </div>
  );
}

export function ErrorBanner({ error, onDismiss }: { error: unknown; onDismiss?: () => void }) {
  if (!error) return null;
  const msg = error instanceof ApiError ? error.message : error instanceof Error ? error.message : String(error);
  const code = error instanceof ApiError ? error.code : undefined;
  return (
    <div role="alert" className="flex items-start gap-3 border border-danger/40 bg-danger-soft px-3 py-2 text-[13px] text-danger">
      <span aria-hidden>⚠</span>
      <div className="flex-1">
        <p>{msg}</p>
        {code && <p className="text-xs opacity-80">code: {code}</p>}
      </div>
      {onDismiss && <button className="text-xs underline underline-offset-4" onClick={onDismiss}>dismiss</button>}
    </div>
  );
}

// ---------- Screen-reader announcements (spec §9: announce reorder operations) ----------
const AnnounceCtx = createContext<(msg: string) => void>(() => {});
export const useAnnounce = () => useContext(AnnounceCtx);

export function AnnouncerProvider({ children }: { children: ReactNode }) {
  const [msg, setMsg] = useState("");
  const [toast, setToast] = useState<string | null>(null);
  const timer = useRef<number | undefined>(undefined);
  const announce = useCallback((m: string) => {
    setMsg("");
    requestAnimationFrame(() => setMsg(m));
    setToast(m);
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => setToast(null), 3500);
  }, []);
  return (
    <AnnounceCtx.Provider value={announce}>
      {children}
      <div aria-live="polite" aria-atomic="true" className="sr-only">{msg}</div>
      {toast && (
        <div aria-hidden className="pointer-events-none fixed bottom-10 left-1/2 z-50 -translate-x-1/2 border border-line-strong bg-canvas px-4 py-2 text-[13px] text-ink">{toast}</div>
      )}
    </AnnounceCtx.Provider>
  );
}

// ---------- Async helper ----------
export function useAsync<T>(fn: (signal: AbortSignal) => Promise<T>, deps: unknown[]) {
  const [state, setState] = useState<{ data?: T; error?: unknown; loading: boolean }>({ loading: true });
  const [tick, setTick] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    let alive = true;
    setState((s) => ({ ...s, loading: true }));
    fn(controller.signal).then(
      (data) => alive && !controller.signal.aborted && setState({ data, loading: false }),
      (error) => {
        if (!alive || controller.signal.aborted) return;
        if (error instanceof DOMException && error.name === "AbortError") return;
        setState({ error, loading: false });
      },
    );
    return () => {
      alive = false;
      controller.abort();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick]);
  const reload = useCallback(() => setTick((t) => t + 1), []);
  return { ...state, reload };
}

// ---------- Shell ----------
export interface NavItem { id: string; label: string; shortcut?: string; badge?: ReactNode }

/** Three-pane workspace (spec §7, §26): responsive index nav, flexible main, inspector, bottom status strip, and ⌘K command palette. */
export function AppShell({ product, project, nav, active, onNavigate, inspector, status, children, headerRight, commands }: {
  product: string; project?: ReactNode; nav: NavItem[]; active: string; onNavigate: (id: string) => void;
  inspector?: ReactNode; status?: ReactNode; children: ReactNode; headerRight?: ReactNode; commands?: CommandItem[];
}) {
  const [narrow, setNarrow] = useState(() => typeof window !== "undefined" && window.innerWidth < 900);
  const [navOpen, setNavOpen] = useState(() => (typeof window !== "undefined" ? window.innerWidth >= 900 : true));
  const [inspectorOpen, setInspectorOpen] = useState(true);
  const [paletteOpen, setPaletteOpen] = useState(false);

  useEffect(() => {
    const onResize = () => {
      const isNarrow = window.innerWidth < 900;
      setNarrow(isNarrow);
      if (isNarrow) setNavOpen(false);
    };
    window.addEventListener("resize", onResize);
    return () => window.removeEventListener("resize", onResize);
  }, []);

  const allCommands = useMemo<CommandItem[]>(() => {
    const navCmds: CommandItem[] = nav.map((n, i) => ({
      id: `nav:${n.id}`,
      group: "View",
      label: n.label,
      shortcut: n.shortcut ?? (i < 9 ? `Alt+${i + 1}` : undefined),
      run: () => {
        onNavigate(n.id);
        if (narrow) setNavOpen(false);
      },
    }));
    const shellCmds: CommandItem[] = [
      { id: "shell:toggle-nav", group: "Workspace", label: navOpen ? "Collapse navigation" : "Expand navigation", run: () => setNavOpen((o) => !o) },
      { id: "shell:print", group: "Export", label: "Print / Save as PDF", shortcut: "⌘P", run: () => window.print() },
    ];
    return [...navCmds, ...(commands ?? []), ...shellCmds];
  }, [nav, onNavigate, narrow, navOpen, commands]);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        setPaletteOpen((o) => !o);
        return;
      }
      const tag = (e.target as HTMLElement | null)?.tagName;
      if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" || (e.target as HTMLElement | null)?.isContentEditable) return;
      // Match the physical key: on macOS, Alt+1 produces "¡" in e.key, so e.key never reads as a digit.
      const digit = /^Digit([1-9])$/.exec(e.code)?.[1];
      if (e.altKey && !e.metaKey && !e.ctrlKey && digit) {
        const idx = Number(digit) - 1;
        if (nav[idx]) {
          e.preventDefault();
          onNavigate(nav[idx]!.id);
          if (narrow) setNavOpen(false);
        }
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [nav, onNavigate, narrow]);

  const navContent = (
    <nav aria-label="Workspace" className={cx(
      "no-print shrink-0 overflow-y-auto border-r border-line bg-canvas px-5 py-7",
      narrow ? "fixed inset-y-12 left-0 z-30 w-[230px] shadow-2xl" : "w-[210px]",
    )}>
      <p className="section-label mb-3" aria-hidden>Index</p>
      <ul className="border-l border-line">
        {nav.map((n, i) => {
          const on = active === n.id;
          return (
            <li key={n.id}>
              <button type="button" onClick={() => { onNavigate(n.id); if (narrow) setNavOpen(false); }} aria-current={on ? "page" : undefined}
                aria-keyshortcuts={n.shortcut ?? (i < 9 ? `Alt+${i + 1}` : undefined)}
                className={cx("relative flex w-full items-center gap-2.5 py-[5px] pl-3 text-left text-[13px] lowercase transition-colors",
                  on ? "text-ink before:absolute before:-left-px before:inset-y-0 before:w-px before:bg-ink" : "text-ink-muted hover:text-ink")}>
                <span aria-hidden className="tabular-nums text-ink-faint">{String(i + 1).padStart(2, "0")}</span>
                <span className="flex-1 truncate">{n.label}</span>
                {n.badge}
              </button>
            </li>
          );
        })}
      </ul>
    </nav>
  );

  return (
    <div className="flex h-screen flex-col bg-canvas">
      <a href="#main" className="no-print sr-only focus:not-sr-only focus:absolute focus:left-2 focus:top-2 focus:z-50 focus:bg-canvas focus:p-2">Skip to content</a>
      <header className="no-print flex min-h-12 shrink-0 flex-wrap items-center gap-3 border-b border-line px-5 py-1.5">
        <IconButton label={navOpen ? "Collapse navigation" : "Expand navigation"} aria-expanded={navOpen} onClick={() => setNavOpen((o) => !o)} className="-ml-2 text-ink-faint">{navOpen ? "⟨" : "⟩"}</IconButton>
        <span className="text-[13px] uppercase tracking-[0.08em] text-ink">{product}</span>
        {project && <><span className="text-ink-faint" aria-hidden>/</span><span className="truncate text-[13px] text-ink-muted">{project}</span></>}
        <div className="ml-auto flex flex-wrap items-center gap-3 text-[12px] text-ink-muted">
          <button
            type="button"
            onClick={() => setPaletteOpen(true)}
            aria-label="Open command palette"
            className="border border-line px-2 py-0.5 text-[11px] text-ink-faint hover:border-line-strong hover:text-ink"
          >
            ⌘K
          </button>
          {inspector && narrow && (
            <button
              type="button"
              onClick={() => setInspectorOpen((o) => !o)}
              className="border border-line px-2 py-0.5 text-[11px] text-ink-muted hover:border-line-strong hover:text-ink"
            >
              {inspectorOpen ? "hide inspector" : "inspector"}
            </button>
          )}
          {headerRight}
        </div>
      </header>
      <div className="relative flex min-h-0 flex-1 flex-col md:flex-row">
        {navOpen && (
          <>
            {narrow && <div className="no-print fixed inset-0 top-12 z-20 bg-black/50" onClick={() => setNavOpen(false)} aria-hidden />}
            {navContent}
          </>
        )}
        <main id="main" className="min-w-0 flex-1 overflow-y-auto">{children}</main>
        {inspector && (!narrow || inspectorOpen) && (
          <aside aria-label="Inspector" className={cx(
            "no-print shrink-0 overflow-y-auto border-line bg-canvas",
            narrow ? "max-h-[45vh] w-full border-t" : "w-[340px] border-l",
          )}>
            {inspector}
          </aside>
        )}
      </div>
      <footer className="no-print flex h-8 shrink-0 items-center gap-4 overflow-x-auto border-t border-line px-5 text-[11px] text-ink-faint" role="status">{status}</footer>
      <CommandPalette open={paletteOpen} onClose={() => setPaletteOpen(false)} commands={allCommands} />
    </div>
  );
}

export function PageHeader({ title, description, actions }: { title: string; description?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4 border-b border-line px-6 pb-6 pt-8">
      <div>
        <h1 className="text-[22px] font-medium tracking-[-0.02em] text-ink">{title}</h1>
        {description && <p className="mt-2 max-w-3xl text-[13px] leading-relaxed text-ink-muted">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}

// ---------- Dev session + project picker (shared by every product; spec §34: each app has its own entry point) ----------
export function DevLogin({ product, tagline }: { product: string; tagline: string }) {
  const { setUserId } = useDevSession();
  const users = useAsync(() => client.listDevUsers(), []);
  const [name, setName] = useState("");
  const [error, setError] = useState<unknown>(null);
  const create = async () => {
    try {
      const u = await client.createDevUser(name.trim());
      setUserId(u.id);
    } catch (e) { setError(e); }
  };
  return (
    <div className="min-h-screen bg-canvas">
      <header className="flex h-12 items-center border-b border-line px-8 text-[13px] uppercase tracking-[0.08em]">Film OS <span className="mx-3 text-ink-faint">/</span><span className="normal-case tracking-normal text-ink-muted">{product.toLowerCase()}</span></header>
      <div className="mx-auto max-w-xl px-8 pt-24">
        <h1 className="text-[28px] font-medium tracking-[-0.02em]">{product}</h1>
        <p className="mt-3 leading-relaxed text-ink-muted">{tagline}</p>
        <section className="mt-14 border-t border-line pt-6">
          <p className="section-label mb-5">Sign in</p>
          <ErrorBanner error={error ?? users.error} />
          {(users.data ?? []).length > 0 && (
            <ul className="mb-6 border-t border-line" aria-label="Existing users">
              {users.data!.map((u: User) => (
                <li key={u.id} className="border-b border-line">
                  <button type="button" onClick={() => setUserId(u.id)} className="group flex w-full items-center justify-between py-3 text-left text-[14px] text-ink-muted hover:text-ink">
                    <span>Continue as {u.displayName}</span>
                    <span aria-hidden className="text-ink-faint transition-transform group-hover:translate-x-1 group-hover:text-ink">→</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (name.trim()) void create(); }}>
            <TextInput aria-label="Your name" placeholder="your name" value={name} onChange={(e) => setName(e.target.value)} />
            <Button variant="primary" type="submit" disabled={!name.trim()}>Create</Button>
          </form>
          <p className="mt-6 text-[11px] text-ink-faint">Development sign-in (ADR-0005). Replace with OIDC before any external pilot.</p>
        </section>
      </div>
    </div>
  );
}

export function ProjectPicker({ onOpen, allowCreate = true }: { onOpen: (id: string) => void; allowCreate?: boolean }) {
  const projects = useAsync(() => client.listProjects(), []);
  const [title, setTitle] = useState("");
  const [error, setError] = useState<unknown>(null);
  const { setUserId } = useDevSession();
  const create = async () => {
    try {
      const p = await client.createProject({ title: title.trim() });
      onOpen(p.id);
    } catch (e) { setError(e); }
  };
  return (
    <div className="min-h-screen bg-canvas">
      <header className="flex h-12 items-center justify-between border-b border-line px-8">
        <span className="text-[13px] uppercase tracking-[0.08em]">Film OS <span className="mx-3 text-ink-faint">/</span><span className="normal-case tracking-normal text-ink-muted">projects</span></span>
        <Button variant="ghost" size="sm" onClick={() => setUserId(null)}>switch user</Button>
      </header>
      <div className="mx-auto max-w-2xl space-y-8 px-8 pt-20">
        <h1 className="text-[28px] font-medium tracking-[-0.02em]">Projects</h1>
        <ErrorBanner error={error ?? projects.error} />
        {projects.loading ? <p className="text-ink-muted">Loading…</p> : (projects.data ?? []).length === 0 ? (
          <EmptyState title="No projects yet">Create one to start capturing ideas.</EmptyState>
        ) : (
          <ul className="border-t border-line">
            {projects.data!.map((p, i) => (
              <li key={p.id} className="border-b border-line">
                <button type="button" className="group flex w-full items-baseline gap-4 py-4 text-left" onClick={() => onOpen(p.id)}>
                  <span aria-hidden className="tabular-nums text-ink-faint">{String(i + 1).padStart(2, "0")}</span>
                  <span className="flex-1">
                    <span className="text-ink group-hover:underline group-hover:underline-offset-4">{p.title}</span>
                    <span className="mt-1 block text-[12px] text-ink-faint">{p.format} · {p.mode.toLowerCase()} · {p.myRole.toLowerCase()}</span>
                  </span>
                  <span aria-hidden className="text-ink-faint transition-transform group-hover:translate-x-1 group-hover:text-ink">→</span>
                </button>
              </li>
            ))}
          </ul>
        )}
        {allowCreate && (
          <section className="border-t border-line pt-6">
            <p className="section-label mb-4">New project</p>
            <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (title.trim()) void create(); }}>
              <TextInput aria-label="New project title" placeholder="e.g. The Last Frame" value={title} onChange={(e) => setTitle(e.target.value)} />
              <Button variant="primary" type="submit" disabled={!title.trim()}>Create project</Button>
            </form>
          </section>
        )}
      </div>
    </div>
  );
}

/** Persisted per-device view preferences, kept separate from shared project semantics (spec §26). */
export function usePreference<T extends string>(key: string, initial: T): [T, (v: T) => void] {
  const [v, setV] = useState<T>(() => (localStorage.getItem(`filmos.pref.${key}`) as T) ?? initial);
  useEffect(() => { localStorage.setItem(`filmos.pref.${key}`, v); }, [key, v]);
  return [v, setV];
}

const prefSelect = "!w-auto !h-6 !border-transparent !bg-transparent !pl-1 !pr-5 !py-0 !text-[12px] text-ink-muted hover:!border-line hover:text-ink";

export function AccessibilitySettings() {
  const [theme, setTheme] = usePreference<"dark" | "light" | "high-contrast">("theme", "dark");
  const [motion, setMotion] = usePreference<"system" | "reduced">("motion", "system");
  const [density, setDensity] = usePreference<"comfortable" | "compact">("density", "comfortable");
  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    document.documentElement.dataset.motion = motion;
    document.documentElement.dataset.density = density;
  }, [theme, motion, density]);
  return (
    <div className="flex items-center gap-2 text-xs">
      <Select aria-label="Theme" className={prefSelect} value={theme} onChange={(e) => setTheme(e.target.value as "dark" | "light" | "high-contrast")}>
        <option value="dark">theme: dark</option>
        <option value="light">theme: light</option>
        <option value="high-contrast">theme: contrast</option>
      </Select>
      <Select aria-label="Motion" className={prefSelect} value={motion} onChange={(e) => setMotion(e.target.value as "system" | "reduced")}>
        <option value="system">motion: system</option>
        <option value="reduced">motion: reduced</option>
      </Select>
      <Select aria-label="Density" className={prefSelect} value={density} onChange={(e) => setDensity(e.target.value as "comfortable" | "compact")}>
        <option value="comfortable">density: comfortable</option>
        <option value="compact">density: compact</option>
      </Select>
    </div>
  );
}

export const formatDuration = (s: number | null | undefined) =>
  s == null ? "—" : `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;

export const formatTime = (iso: string) => new Date(iso).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" });
export * from "./primitives";
export * from "./product";
