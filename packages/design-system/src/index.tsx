import {
  createContext, useCallback, useContext, useEffect, useMemo, useRef, useState,
  type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes,
} from "react";
import { ApiError, client, useDevSession, type User } from "@filmos/ontology-sdk";
import { CommandPalette, type CommandItem } from "./primitives";

export const cx = (...c: (string | false | null | undefined)[]) => c.filter(Boolean).join(" ");

/** Unified module registry for the 9 Film OS apps (dev ports 3000–3008). */
export const FILM_OS_MODULES = [
  { name: "Narrative Composer", short: "Story & Canvas", port: 3000 },
  { name: "Ontology Studio", short: "Graph & Impact Lab", port: 3001 },
  { name: "Screenwriter", short: "Drafts & Revisions", port: 3002 },
  { name: "PreCut", short: "Timeline & OTIO", port: 3003 },
  { name: "Director's Studio", short: "Shots & Boards", port: 3004 },
  { name: "Production Planner", short: "Stripboard & Calls", port: 3005 },
  { name: "Budget Manager", short: "Baselines & Scenarios", port: 3006 },
  { name: "Set Operations", short: "Takes & Daily Reports", port: 3007 },
  { name: "Post Studio", short: "Media, Review & Delivery", port: 3008 },
] as const;

function moduleHref(port: number): string {
  if (typeof window === "undefined") return `http://localhost:${port}`;
  const pid = new URLSearchParams(window.location.search).get("project");
  const proto = window.location.protocol === "https:" ? "https:" : "http:";
  const host = window.location.hostname || "localhost";
  return `${proto}//${host}:${port}/${pid ? `?project=${encodeURIComponent(pid)}` : ""}`;
}

// ---------- Buttons & inputs ----------
type Variant = "primary" | "secondary" | "ghost" | "danger";
const variants: Record<Variant, string> = {
  primary: "bg-accent text-on-accent font-medium hover:bg-accent-strong border border-accent disabled:bg-sunken disabled:text-ink-faint disabled:border-line disabled:opacity-100",
  secondary: "bg-surface text-ink font-medium border border-line-strong hover:border-ink hover:bg-sunken/50",
  ghost: "bg-transparent text-ink-muted hover:text-ink border border-transparent underline decoration-line-strong underline-offset-4 hover:decoration-ink !px-1",
  danger: "bg-surface text-danger font-medium border border-danger/45 hover:bg-danger-soft hover:border-danger",
};

export function Button({ variant = "secondary", size = "md", className, ...rest }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; size?: "sm" | "md" }) {
  return (
    <button
      type="button"
      {...rest}
      className={cx(
        "inline-flex cursor-pointer items-center justify-center gap-1.5 whitespace-nowrap rounded-sm transition-colors disabled:cursor-not-allowed disabled:opacity-45",
        size === "sm" ? "px-2.5 py-1 text-[12px]" : "px-3.5 py-1.5 text-[13px]",
        variants[variant], className,
      )}
    />
  );
}

export function IconButton({ label, children, className, ...rest }: ButtonHTMLAttributes<HTMLButtonElement> & { label: string }) {
  return (
    <button type="button" aria-label={label} title={label} {...rest}
      className={cx("inline-flex h-7 w-7 cursor-pointer items-center justify-center rounded-sm text-ink-muted transition-colors hover:bg-sunken hover:text-ink disabled:opacity-30", className)}>
      {children}
    </button>
  );
}

export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return (
    <label className="block space-y-1.5">
      <span className="section-label block">{label}</span>
      {children}
      {hint && <span className="block text-[12px] text-ink-faint">{hint}</span>}
    </label>
  );
}

const inputBase = "rounded-sm border border-line-strong bg-surface text-ink placeholder:text-ink-faint hover:border-ink-muted focus:border-accent focus:outline-none transition-colors";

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
export const Select = (p: SelectHTMLAttributes<HTMLSelectElement>) => (
  <select {...p} className={sized({ w: "w-full", h: "h-[34px]", px: "pl-2.5 pr-7", py: "py-0", text: "text-[13px]", leading: "leading-normal" }, p.className)} />
);

// ---------- Status ----------
type Tone = "neutral" | "accent" | "ok" | "warn" | "danger";
const tones: Record<Tone, string> = {
  neutral: "bg-sunken/70 text-ink-muted border-line-strong",
  accent: "bg-accent-soft text-accent border-accent/35",
  ok: "bg-ok-soft text-ok border-ok/35",
  warn: "bg-warn-soft text-warn border-warn/35",
  danger: "bg-danger-soft text-danger border-danger/35",
};

/** Status badge. Always carries text so that colour is never the only cue (WCAG 1.4.1). */
export function Badge({ tone = "neutral", children, title }: { tone?: Tone; children: ReactNode; title?: string }) {
  return <span title={title} className={cx("inline-flex items-center gap-1 whitespace-nowrap rounded-xs border px-1.5 py-[3px] font-mono text-[11px] font-medium lowercase leading-none", tones[tone])}>{children}</span>;
}

const kindGlyph: Record<string, string> = { idea: "◇", event: "◆", scene: "▭", character: "●", provisional: "○", sequence: "▤" };
export function KindTag({ kind }: { kind: string }) {
  const k = kind.toLowerCase().replace("storyevent", "event");
  return (
    <span className="inline-flex items-center gap-1.5 font-mono text-[11px] font-medium lowercase tracking-wide"
      style={{ color: `var(--color-kind-${k}, var(--color-ink-muted))` }}>
      <span aria-hidden>{kindGlyph[k] ?? "•"}</span>{k}
    </span>
  );
}

export function EmptyState({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="rounded-sm border border-dashed border-line-strong bg-surface px-6 py-10 text-center">
      <p className="font-medium text-ink">{title}</p>
      {children && <div className="mt-1.5 text-[13px] text-ink-muted">{children}</div>}
    </div>
  );
}

export function ErrorBanner({ error, onDismiss }: { error: unknown; onDismiss?: () => void }) {
  if (!error) return null;
  const msg = error instanceof ApiError ? error.message : error instanceof Error ? error.message : String(error);
  const code = error instanceof ApiError ? error.code : undefined;
  return (
    <div role="alert" className="flex items-start gap-3 rounded-sm border border-danger/45 bg-danger-soft px-3.5 py-2.5 text-[13px] text-danger">
      <span aria-hidden className="font-mono">▲</span>
      <div className="flex-1">
        <p className="font-medium">{msg}</p>
        {code && <p className="mt-0.5 font-mono text-[11px] opacity-85">code: {code}</p>}
      </div>
      {onDismiss && <button type="button" className="cursor-pointer font-mono text-xs underline underline-offset-4" onClick={onDismiss}>dismiss</button>}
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
        <div aria-hidden className="pointer-events-none fixed bottom-10 left-1/2 z-50 flex -translate-x-1/2 items-center gap-2 rounded-sm border border-line-strong bg-surface px-4 py-2 font-mono text-[12px] text-ink shadow-lg">
          <span className="h-1.5 w-1.5 rounded-full bg-accent" />
          {toast}
        </div>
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

/** Three-pane Braun / Swiss Lab workspace: unified 9-app switcher, crisp nav rail, alabaster drafting grid, clinical inspector & ⌘K palette. */
export function AppShell({ product, project, nav, active, onNavigate, inspector, status, children, headerRight, commands }: {
  product: string; project?: ReactNode; nav: NavItem[]; active: string; onNavigate: (id: string) => void;
  inspector?: ReactNode; status?: ReactNode; children: ReactNode; headerRight?: ReactNode; commands?: CommandItem[];
}) {
  const [narrow, setNarrow] = useState(() => typeof window !== "undefined" && window.innerWidth < 900);
  const [navOpen, setNavOpen] = useState(() => (typeof window !== "undefined" ? window.innerWidth >= 900 : true));
  const [inspectorOpen, setInspectorOpen] = useState(true);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [switcherOpen, setSwitcherOpen] = useState(false);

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
    const moduleCmds: CommandItem[] = FILM_OS_MODULES
      .filter((m) => m.name.toLowerCase() !== product.toLowerCase())
      .map((m) => ({
        id: `app:${m.port}`,
        group: "Switch App",
        label: `${m.name} — ${m.short}`,
        shortcut: `:${m.port}`,
        keywords: `${m.name} ${m.short}`,
        run: () => { window.location.assign(moduleHref(m.port)); },
      }));
    const shellCmds: CommandItem[] = [
      { id: "shell:toggle-nav", group: "Workspace", label: navOpen ? "Collapse navigation" : "Expand navigation", run: () => setNavOpen((o) => !o) },
      { id: "shell:print", group: "Export", label: "Print / Save as PDF", shortcut: "⌘P", run: () => window.print() },
    ];
    return [...navCmds, ...(commands ?? []), ...moduleCmds, ...shellCmds];
  }, [nav, onNavigate, narrow, navOpen, commands, product]);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        setSwitcherOpen(false);
        setPaletteOpen((o) => !o);
        return;
      }
      if (e.key === "Escape" && switcherOpen) {
        setSwitcherOpen(false);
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
  }, [nav, onNavigate, narrow, switcherOpen]);

  const navContent = (
    <nav aria-label="Workspace" className={cx(
      "no-print shrink-0 overflow-y-auto border-r border-line bg-surface px-3.5 py-5",
      narrow ? "fixed inset-y-12 left-0 z-30 w-[236px] shadow-2xl" : "w-[224px]",
    )}>
      <p className="section-label mb-3 px-2" aria-hidden>Index</p>
      <ul className="space-y-0.5">
        {nav.map((n, i) => {
          const on = active === n.id;
          return (
            <li key={n.id}>
              <button type="button" onClick={() => { onNavigate(n.id); if (narrow) setNavOpen(false); }} aria-current={on ? "page" : undefined}
                aria-keyshortcuts={n.shortcut ?? (i < 9 ? `Alt+${i + 1}` : undefined)}
                className={cx(
                  "relative flex w-full cursor-pointer items-center gap-2.5 rounded-sm px-2.5 py-1.5 text-left text-[13px] transition-colors",
                  on
                    ? "bg-accent-soft font-medium text-ink before:absolute before:inset-y-0.5 before:left-0 before:w-[2px] before:bg-accent"
                    : "text-ink-muted hover:bg-sunken/70 hover:text-ink",
                )}>
                <span aria-hidden className={cx("font-mono text-[11px] tabular-nums", on ? "text-accent" : "text-ink-faint")}>{String(i + 1).padStart(2, "0")}</span>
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
      <a href="#main" className="no-print sr-only focus:not-sr-only focus:absolute focus:left-2 focus:top-2 focus:z-50 focus:bg-surface focus:p-2">Skip to content</a>
      <header className="no-print relative z-30 flex min-h-12 shrink-0 flex-wrap items-center gap-2.5 border-b border-line bg-surface px-4 py-1.5">
        <IconButton label={navOpen ? "Collapse navigation" : "Expand navigation"} aria-expanded={navOpen} onClick={() => setNavOpen((o) => !o)} className="-ml-1 text-ink-faint">{navOpen ? "⟨" : "⟩"}</IconButton>

        {/* Unified 9-App Switcher */}
        <div className="relative">
          <button
            type="button"
            aria-expanded={switcherOpen}
            aria-haspopup="menu"
            onClick={() => setSwitcherOpen((o) => !o)}
            className="flex cursor-pointer items-center gap-2 rounded-sm border border-line-strong bg-canvas px-2.5 py-1 font-mono text-[11px] font-semibold uppercase tracking-[0.08em] text-ink transition-colors hover:border-ink"
          >
            <span className="h-2 w-2 rounded-[1px] bg-accent" aria-hidden />
            <span>{product}</span>
            <span className="text-ink-faint" aria-hidden>▾</span>
          </button>
          {switcherOpen && (
            <>
              <div className="fixed inset-0 z-30" onClick={() => setSwitcherOpen(false)} aria-hidden />
              <div role="menu" aria-label="Film OS modules" className="absolute left-0 top-full z-40 mt-1.5 w-[300px] rounded-sm border border-line-strong bg-surface p-2 shadow-xl">
                <div className="mb-1.5 flex items-center justify-between border-b border-line px-2 pb-1.5">
                  <span className="section-label">Film OS · 9 Modules</span>
                  <span className="font-mono text-[10px] text-ink-faint">keeps project</span>
                </div>
                <div className="space-y-0.5">
                  {FILM_OS_MODULES.map((m) => {
                    const current = m.name.toLowerCase() === product.toLowerCase();
                    return (
                      <a
                        key={m.port}
                        role="menuitem"
                        href={moduleHref(m.port)}
                        onClick={() => setSwitcherOpen(false)}
                        className={cx(
                          "flex items-center justify-between gap-2 rounded-sm px-2.5 py-1.5 text-[12px] transition-colors",
                          current ? "bg-accent-soft font-medium text-ink" : "text-ink-muted hover:bg-sunken/80 hover:text-ink",
                        )}
                      >
                        <span className="flex items-center gap-2 min-w-0">
                          <span className={cx("h-1.5 w-1.5 shrink-0 rounded-[1px]", current ? "bg-accent" : "bg-line-strong")} aria-hidden />
                          <span className="truncate">
                            <span className="font-medium text-ink">{m.name}</span>
                            <span className="ml-1.5 text-[11px] text-ink-faint">{m.short}</span>
                          </span>
                        </span>
                        <span className="font-mono text-[10px] text-ink-faint">:{m.port}</span>
                      </a>
                    );
                  })}
                </div>
              </div>
            </>
          )}
        </div>

        {project && <><span className="font-mono text-ink-faint" aria-hidden>/</span><span className="truncate text-[13px] font-medium text-ink">{project}</span></>}

        <div className="ml-auto flex flex-wrap items-center gap-2 text-[12px] text-ink-muted">
          <button
            type="button"
            onClick={() => setPaletteOpen(true)}
            aria-label="Open command palette"
            className="flex cursor-pointer items-center gap-2 rounded-sm border border-line bg-canvas px-2.5 py-1 font-mono text-[11px] text-ink-muted transition-colors hover:border-line-strong hover:text-ink"
          >
            <span className="hidden sm:inline">Search or jump…</span>
            <kbd className="rounded-xs border border-line-strong bg-surface px-1 py-0 text-[10px] text-ink-faint">⌘K</kbd>
          </button>
          {inspector && narrow && (
            <button
              type="button"
              onClick={() => setInspectorOpen((o) => !o)}
              className="cursor-pointer rounded-sm border border-line bg-canvas px-2 py-1 font-mono text-[11px] text-ink-muted hover:border-line-strong hover:text-ink"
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
            {narrow && <div className="no-print fixed inset-0 top-12 z-20 bg-black/35 backdrop-blur-[1px]" onClick={() => setNavOpen(false)} aria-hidden />}
            {navContent}
          </>
        )}
        <main id="main" className="min-w-0 flex-1 overflow-y-auto bg-canvas">{children}</main>
        {inspector && (!narrow || inspectorOpen) && (
          <aside aria-label="Inspector" className={cx(
            "no-print shrink-0 overflow-y-auto border-line bg-surface",
            narrow ? "max-h-[45vh] w-full border-t" : "w-[340px] border-l",
          )}>
            {inspector}
          </aside>
        )}
      </div>
      <footer className="no-print flex h-8 shrink-0 items-center gap-4 overflow-x-auto border-t border-line bg-sunken px-4 font-mono text-[11px] text-ink-faint" role="status">{status}</footer>
      <CommandPalette open={paletteOpen} onClose={() => setPaletteOpen(false)} commands={allCommands} />
    </div>
  );
}

export function PageHeader({ title, description, actions }: { title: string; description?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4 border-b border-line bg-surface px-6 pb-5 pt-6">
      <div>
        <h1 className="text-[22px] font-semibold tracking-[-0.025em] text-ink">{title}</h1>
        {description && <p className="mt-1.5 max-w-3xl text-[13px] leading-relaxed text-ink-muted">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}

// ---------- Dev session + project picker ----------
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
      <header className="flex h-12 items-center gap-2.5 border-b border-line bg-surface px-6 font-mono text-[12px] font-semibold uppercase tracking-[0.08em]">
        <span className="h-2.5 w-2.5 rounded-[1px] bg-accent" aria-hidden />
        <span>Film OS</span>
        <span className="text-ink-faint">/</span>
        <span className="font-normal normal-case tracking-normal text-ink-muted">{product}</span>
      </header>
      <div className="mx-auto max-w-xl px-6 pt-16">
        <div className="surface-card p-8">
          <p className="section-label">Production Operating System</p>
          <h1 className="mt-1 text-[26px] font-semibold tracking-[-0.025em] text-ink">{product}</h1>
          <p className="mt-2 leading-relaxed text-ink-muted">{tagline}</p>
          <section className="mt-8 border-t border-line pt-6">
            <p className="section-label mb-4">Sign in</p>
            <ErrorBanner error={error ?? users.error} />
            {(users.data ?? []).length > 0 && (
              <ul className="mb-5 divide-y divide-line border-y border-line" aria-label="Existing users">
                {users.data!.map((u: User) => (
                  <li key={u.id}>
                    <button type="button" onClick={() => setUserId(u.id)} className="group flex w-full cursor-pointer items-center justify-between py-3 text-left text-[14px] text-ink-muted transition-colors hover:text-ink">
                      <span>Continue as <strong className="font-medium text-ink">{u.displayName}</strong></span>
                      <span aria-hidden className="font-mono text-ink-faint transition-transform group-hover:translate-x-1 group-hover:text-accent">→</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
            <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (name.trim()) void create(); }}>
              <TextInput aria-label="Your name" placeholder="Create local dev user…" value={name} onChange={(e) => setName(e.target.value)} />
              <Button variant="primary" type="submit" disabled={!name.trim()}>Create</Button>
            </form>
            <p className="mt-5 font-mono text-[11px] text-ink-faint">Development sign-in (ADR-0005). Disabled outside Development.</p>
          </section>
        </div>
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
      <header className="flex h-12 items-center justify-between border-b border-line bg-surface px-6">
        <span className="flex items-center gap-2.5 font-mono text-[12px] font-semibold uppercase tracking-[0.08em]">
          <span className="h-2.5 w-2.5 rounded-[1px] bg-accent" aria-hidden />
          <span>Film OS</span>
          <span className="text-ink-faint">/</span>
          <span className="font-normal normal-case tracking-normal text-ink-muted">Projects</span>
        </span>
        <Button variant="ghost" size="sm" onClick={() => setUserId(null)}>switch user</Button>
      </header>
      <div className="mx-auto max-w-2xl px-6 pt-16">
        <div className="surface-card space-y-6 p-8">
          <div>
            <p className="section-label">Workspace Directory</p>
            <h1 className="mt-1 text-[26px] font-semibold tracking-[-0.025em]">Projects</h1>
          </div>
          <ErrorBanner error={error ?? projects.error} />
          {projects.loading ? <p className="text-ink-muted">Loading…</p> : (projects.data ?? []).length === 0 ? (
            <EmptyState title="No projects yet">Create one to start capturing ideas.</EmptyState>
          ) : (
            <ul className="divide-y divide-line border-y border-line">
              {projects.data!.map((p, i) => (
                <li key={p.id}>
                  <button type="button" className="group flex w-full cursor-pointer items-baseline gap-4 py-4 text-left" onClick={() => onOpen(p.id)}>
                    <span aria-hidden className="font-mono text-xs tabular-nums text-ink-faint">{String(i + 1).padStart(2, "0")}</span>
                    <span className="flex-1">
                      <span className="font-medium text-ink group-hover:text-accent">{p.title}</span>
                      <span className="mt-1 block font-mono text-[11px] text-ink-faint">{p.format} · {p.mode.toLowerCase()} · {p.myRole.toLowerCase()}</span>
                    </span>
                    <span aria-hidden className="font-mono text-ink-faint transition-transform group-hover:translate-x-1 group-hover:text-accent">→</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {allowCreate && (
            <section className="pt-2">
              <p className="section-label mb-3">New project</p>
              <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (title.trim()) void create(); }}>
                <TextInput aria-label="New project title" placeholder="e.g. Salt and Static" value={title} onChange={(e) => setTitle(e.target.value)} />
                <Button variant="primary" type="submit" disabled={!title.trim()}>Create project</Button>
              </form>
            </section>
          )}
        </div>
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

/** Compact Braun Display popover replacing the three raw header selects. Defaults to Braun / Swiss Lab ("light"). */
export function AccessibilitySettings() {
  const [theme, setTheme] = usePreference<"light" | "dark" | "high-contrast">("theme.v2", "light");
  const [motion, setMotion] = usePreference<"system" | "reduced">("motion", "system");
  const [density, setDensity] = usePreference<"comfortable" | "compact">("density", "comfortable");
  const [open, setOpen] = useState(false);

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    document.documentElement.dataset.motion = motion;
    document.documentElement.dataset.density = density;
  }, [theme, motion, density]);

  const seg = (active: boolean) => cx(
    "flex-1 cursor-pointer rounded-xs border px-2 py-1 text-center font-mono text-[11px] transition-colors",
    active ? "border-accent bg-accent-soft font-medium text-accent" : "border-line bg-canvas text-ink-muted hover:border-line-strong hover:text-ink",
  );

  return (
    <div className="relative">
      <button
        type="button"
        aria-expanded={open}
        aria-haspopup="dialog"
        aria-label="Display settings"
        onClick={() => setOpen((o) => !o)}
        className="flex cursor-pointer items-center gap-1.5 rounded-sm border border-line bg-canvas px-2 py-1 font-mono text-[11px] text-ink-muted transition-colors hover:border-line-strong hover:text-ink"
      >
        <span aria-hidden>◐</span>
        <span>Display</span>
      </button>
      {open && (
        <>
          <div className="fixed inset-0 z-30" onClick={() => setOpen(false)} aria-hidden />
          <div role="dialog" aria-label="Display preferences" className="absolute right-0 top-full z-40 mt-1.5 w-64 space-y-3 rounded-sm border border-line-strong bg-surface p-3.5 shadow-xl">
            <div className="flex items-center justify-between border-b border-line pb-2">
              <span className="section-label">Display</span>
              <button type="button" onClick={() => setOpen(false)} className="cursor-pointer font-mono text-[11px] text-ink-faint hover:text-ink">done</button>
            </div>
            <div className="space-y-1.5">
              <span className="section-label block">Theme</span>
              <div className="flex gap-1">
                <button type="button" onClick={() => setTheme("light")} className={seg(theme === "light")}>Braun</button>
                <button type="button" onClick={() => setTheme("dark")} className={seg(theme === "dark")}>Dark</button>
                <button type="button" onClick={() => setTheme("high-contrast")} className={seg(theme === "high-contrast")}>High</button>
              </div>
            </div>
            <div className="space-y-1.5">
              <span className="section-label block">Density</span>
              <div className="flex gap-1">
                <button type="button" onClick={() => setDensity("comfortable")} className={seg(density === "comfortable")}>Comfortable</button>
                <button type="button" onClick={() => setDensity("compact")} className={seg(density === "compact")}>Compact</button>
              </div>
            </div>
            <div className="space-y-1.5">
              <span className="section-label block">Motion</span>
              <div className="flex gap-1">
                <button type="button" onClick={() => setMotion("system")} className={seg(motion === "system")}>System</button>
                <button type="button" onClick={() => setMotion("reduced")} className={seg(motion === "reduced")}>Reduced</button>
              </div>
            </div>
          </div>
        </>
      )}
    </div>
  );
}

export const formatDuration = (s: number | null | undefined) =>
  s == null ? "—" : `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;

export const formatTime = (iso: string) => new Date(iso).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" });
export * from "./primitives";
export * from "./product";
