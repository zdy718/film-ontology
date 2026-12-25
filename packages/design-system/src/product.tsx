import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from "react";
import { client, useDevSession, type Project } from "@filmos/ontology-sdk";
import { AccessibilitySettings, AppShell, Badge, Button, DevLogin, ErrorBanner, ProjectPicker, cx, useAnnounce, useAsync, type NavItem } from "./index";

// ---------- Product frame shared by the production apps (spec §34: separate products, one ontology) ----------
export interface ProductState {
  pid: string;
  project: Project;
  canEdit: boolean;
  /** Bumped by changed(); include it in useAsync deps to refetch after a write. */
  revision: number;
  changed: () => void;
  view: string;
  go: (view: string, param?: string | null) => void;
  /** Optional deep-link parameter for the current view (e.g. a day or a scene id), kept in the URL. */
  param: string | null;
}

const ProductCtx = createContext<ProductState | null>(null);

export function useProduct(): ProductState {
  const ctx = useContext(ProductCtx);
  if (!ctx) throw new Error("ProductApp context missing");
  return ctx;
}

export interface ProductView { id: string; label: string; render: () => ReactNode; badge?: (s: ProductState) => ReactNode }

export function ProductApp({ product, tagline, views, status, headerRight }: {
  product: string;
  tagline: string;
  views: ProductView[];
  status?: (s: ProductState) => ReactNode;
  headerRight?: (s: ProductState) => ReactNode;
}) {
  const { userId } = useDevSession();
  const [pid, setPid] = useState<string | null>(() => new URLSearchParams(location.search).get("project"));
  useEffect(() => {
    const url = new URL(location.href);
    if (pid) url.searchParams.set("project", pid); else { url.searchParams.delete("project"); url.searchParams.delete("view"); url.searchParams.delete("id"); }
    history.replaceState(null, "", url);
  }, [pid]);
  if (!userId) return <DevLogin product={product} tagline={tagline} />;
  if (!pid) return <ProjectPicker onOpen={setPid} />;
  return <Frame key={pid} pid={pid} product={product} views={views} status={status} headerRight={headerRight} onClose={() => setPid(null)} />;
}

function Frame({ pid, product, views, status, headerRight, onClose }: {
  pid: string; product: string; views: ProductView[]; onClose: () => void;
  status?: (s: ProductState) => ReactNode; headerRight?: (s: ProductState) => ReactNode;
}) {
  const project = useAsync(() => client.getProject(pid), [pid]);
  const initial = new URLSearchParams(location.search);
  const [view, setView] = useState(() => views.some((v) => v.id === initial.get("view")) ? initial.get("view")! : views[0]!.id);
  const [param, setParam] = useState<string | null>(() => initial.get("id"));
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    const url = new URL(location.href);
    url.searchParams.set("view", view);
    if (param) url.searchParams.set("id", param); else url.searchParams.delete("id");
    history.replaceState(null, "", url);
  }, [view, param]);
  const go = useCallback((v: string, p: string | null = null) => { setView(v); setParam(p); }, []);
  const changed = useCallback(() => setRevision((r) => r + 1), []);

  if (project.error) return <div className="p-6"><ErrorBanner error={project.error} /><Button className="mt-3" onClick={onClose}>Back</Button></div>;
  if (!project.data) return <p className="p-6 text-sm text-ink-muted">Loading…</p>;
  const state: ProductState = { pid, project: project.data, canEdit: project.data.myRole !== "Viewer", revision, changed, view, go, param };
  const nav: NavItem[] = views.map((v, i) => ({ id: v.id, label: v.label, shortcut: i < 9 ? `Alt+${i + 1}` : undefined, badge: v.badge?.(state) }));
  const current = views.find((v) => v.id === view) ?? views[0]!;
  return (
    <ProductCtx.Provider value={state}>
      <AppShell
        product={product}
        project={<button className="hover:underline" onClick={onClose}>{project.data.title}</button>}
        nav={nav}
        active={current.id}
        onNavigate={(v) => go(v)}
        headerRight={<>{headerRight?.(state)}<AccessibilitySettings /><Badge>{project.data.myRole}</Badge></>}
        status={status?.(state)}
      >
        {current.render()}
      </AppShell>
    </ProductCtx.Provider>
  );
}

// ---------- Small shared pieces ----------
/** Runs a write, announces success, keeps the error for display, and bumps the product revision. */
export function useAction() {
  const announce = useAnnounce();
  const ctx = useContext(ProductCtx);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const run = useCallback(async <T,>(fn: () => Promise<T>, success?: string, opts?: { skipRefresh?: boolean }): Promise<T | undefined> => {
    setBusy(true);
    setError(null);
    try {
      const r = await fn();
      if (success) announce(success);
      if (!opts?.skipRefresh) ctx?.changed();
      return r;
    } catch (e) {
      setError(e);
      return undefined;
    } finally {
      setBusy(false);
    }
  }, [announce, ctx]);
  return { run, busy, error, clear: () => setError(null) };
}

export function Stat({ label, value, hint, tone }: { label: string; value: ReactNode; hint?: ReactNode; tone?: "ok" | "warn" | "danger" }) {
  return (
    <div className="surface-card px-4 py-3.5">
      <p className="section-label">{label}</p>
      <p className={cx("mt-1.5 font-mono text-[22px] font-semibold tracking-[-0.02em] tabular-nums", tone === "warn" ? "text-warn" : tone === "danger" ? "text-danger" : tone === "ok" ? "text-ok" : "text-ink")}>{value}</p>
      {hint && <p className="mt-1 text-[12px] text-ink-faint">{hint}</p>}
    </div>
  );
}

/** Underlined tab strip with roving tabIndex and ArrowLeft/ArrowRight/Home/End navigation (WCAG 2.2 AA). */
export function Tabs<T extends string>({ value, onChange, options, label }: { value: T; onChange: (v: T) => void; options: { id: T; label: ReactNode }[]; label: string }) {
  const refs = useRef<(HTMLButtonElement | null)[]>([]);
  return (
    <div role="tablist" aria-label={label} className="flex flex-wrap gap-5 border-b border-line text-[13px]">
      {options.map((o, idx) => {
        const selected = value === o.id;
        return (
          <button
            key={o.id}
            ref={(el) => { refs.current[idx] = el; }}
            type="button"
            role="tab"
            tabIndex={selected ? 0 : -1}
            aria-selected={selected}
            onClick={() => onChange(o.id)}
            onKeyDown={(e) => {
              let next = -1;
              if (e.key === "ArrowRight") next = (idx + 1) % options.length;
              else if (e.key === "ArrowLeft") next = (idx - 1 + options.length) % options.length;
              else if (e.key === "Home") next = 0;
              else if (e.key === "End") next = options.length - 1;
              if (next >= 0 && options[next]) {
                e.preventDefault();
                onChange(options[next]!.id);
                refs.current[next]?.focus();
              }
            }}
            className={cx(
              "-mb-px cursor-pointer border-b-2 pb-2 lowercase transition-colors",
              selected ? "border-accent font-medium text-ink" : "border-transparent text-ink-muted hover:border-line-strong hover:text-ink",
            )}
          >
            {o.label}
          </button>
        );
      })}
    </div>
  );
}

export const table = {
  wrap: "w-full overflow-hidden rounded-sm border border-line bg-surface text-[13px]",
  head: "border-b border-line bg-sunken/70 text-left font-mono text-[11px] uppercase tracking-[0.08em] text-ink-faint",
  th: "px-3.5 py-2.5 font-medium",
  row: "border-t border-line align-top transition-colors hover:bg-sunken/40",
  td: "px-3.5 py-2.5",
  num: "px-3.5 py-2.5 text-right font-mono tabular-nums",
};

export function money(n: number | null | undefined, currency = "USD", opts?: { compact?: boolean }) {
  if (n == null) return "unknown";
  return new Intl.NumberFormat(undefined, { style: "currency", currency, maximumFractionDigits: opts?.compact ? 0 : 2, notation: opts?.compact && Math.abs(n) >= 100000 ? "compact" : "standard" }).format(n);
}

/** "07:00:00" → "07:00". Leaves other values alone. */
export const hm = (t: string | null | undefined, fallback = "—") => (t ? (/^\d{2}:\d{2}:\d{2}/.test(t) ? t.slice(0, 5) : t) : fallback);

export const formatDate = (d: string | null | undefined, style: "short" | "long" = "short") =>
  !d ? "—" : new Date(d.length === 10 ? `${d}T12:00:00` : d).toLocaleDateString(undefined, style === "short" ? { month: "short", day: "numeric" } : { weekday: "short", month: "short", day: "numeric", year: "numeric" });

const FOCUSABLE = 'a[href], button:not([disabled]), textarea:not([disabled]), input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

/** Right-hand drawer for create/edit forms. Focus-trapped with focus restoration on close (WCAG 2.2 AA). */
export function Drawer({ title, onClose, children, footer }: { title: string; onClose: () => void; children: ReactNode; footer?: ReactNode }) {
  const panelRef = useRef<HTMLElement>(null);
  const closeRef = useRef(onClose);
  closeRef.current = onClose;

  useEffect(() => {
    const prev = document.activeElement as HTMLElement | null;
    const panel = panelRef.current;
    requestAnimationFrame(() => {
      const first = panel?.querySelector<HTMLElement>(FOCUSABLE);
      (first ?? panel)?.focus();
    });
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.preventDefault();
        closeRef.current();
        return;
      }
      if (e.key === "Tab" && panel) {
        const items = Array.from(panel.querySelectorAll<HTMLElement>(FOCUSABLE)).filter((el) => el.offsetParent !== null);
        if (items.length === 0) {
          e.preventDefault();
          return;
        }
        const first = items[0]!;
        const last = items[items.length - 1]!;
        if (e.shiftKey && document.activeElement === first) {
          e.preventDefault();
          last.focus();
        } else if (!e.shiftKey && document.activeElement === last) {
          e.preventDefault();
          first.focus();
        }
      }
    };
    window.addEventListener("keydown", onKey);
    return () => {
      window.removeEventListener("keydown", onKey);
      prev?.focus?.();
    };
  }, []);

  return (
    <div className="no-print fixed inset-0 z-40 flex justify-end bg-black/35 backdrop-blur-[1px]" onClick={onClose}>
      <aside ref={panelRef} tabIndex={-1} role="dialog" aria-modal="true" aria-label={title} className="flex h-full w-full max-w-md flex-col border-l border-line-strong bg-surface shadow-2xl focus:outline-none" onClick={(e) => e.stopPropagation()}>
        <div className="flex items-center justify-between border-b border-line px-5 py-4">
          <h2 className="section-label">{title}</h2>
          <button type="button" className="cursor-pointer font-mono text-xs text-ink-muted underline underline-offset-4 hover:text-ink" onClick={onClose}>close</button>
        </div>
        <div className="flex-1 space-y-4 overflow-y-auto px-5 py-5">{children}</div>
        {footer && <div className="flex justify-end gap-2 border-t border-line bg-canvas/70 px-5 py-3">{footer}</div>}
      </aside>
    </div>
  );
}

/** Horizontal meter with a text value so the bar is never the only cue. */
export function Meter({ value, max, label, tone }: { value: number; max: number; label: string; tone?: "ok" | "warn" | "danger" }) {
  const pct = max <= 0 ? 0 : Math.min(100, Math.round((value / max) * 100));
  return (
    <div className="flex items-center gap-2" title={label}>
      <div className="h-1.5 flex-1 overflow-hidden rounded-xs bg-sunken" role="meter" aria-valuemin={0} aria-valuemax={max} aria-valuenow={value} aria-label={label}>
        <div className={cx("h-full", tone === "danger" ? "bg-danger" : tone === "warn" ? "bg-warn" : tone === "ok" ? "bg-ok" : "bg-accent")} style={{ width: `${pct}%` }} />
      </div>
      <span className="w-10 text-right font-mono text-[11px] tabular-nums text-ink-muted">{pct}%</span>
    </div>
  );
}

export function SceneNo({ n }: { n: string | null | undefined }) {
  return <span className="inline-block min-w-8 rounded-xs border border-line-strong bg-sunken/80 px-1.5 py-0.5 text-center font-mono text-[11px] font-medium tabular-nums text-ink">{n ?? "—"}</span>;
}
