import { useCallback, useEffect, useMemo, useState } from "react";
import { client, useDevSession } from "@filmos/ontology-sdk";
import { AccessibilitySettings, AppShell, Badge, Button, DevLogin, ErrorBanner, ProjectPicker, useAsync, type NavItem } from "@filmos/design-system";
import { ComposerContext, isTyping, type Selection } from "./context";
import { InboxView } from "./views/Inbox";
import { StructureView } from "./views/Structure";
import { ChronologyView } from "./views/Chronology";
import { CanvasView } from "./views/Canvas";
import { CompareView } from "./views/Compare";
import { ScriptView } from "./views/Script";
import { CharactersView } from "./views/Characters";
import { Inspector } from "./Inspector";

const VIEWS = ["inbox", "canvas", "chronology", "structure", "compare", "script", "characters"] as const;
type View = (typeof VIEWS)[number];

export function App() {
  const { userId } = useDevSession();
  const [pid, setPid] = useState<string | null>(() => new URLSearchParams(location.search).get("project"));

  useEffect(() => {
    const url = new URL(location.href);
    if (pid) url.searchParams.set("project", pid); else url.searchParams.delete("project");
    history.replaceState(null, "", url);
  }, [pid]);

  if (!userId) return <DevLogin product="Narrative Composer" tagline="Capture, connect and sequence ideas, before and after the screenplay exists." />;
  if (!pid) return <ProjectPicker onOpen={setPid} />;
  return <Workspace key={pid} pid={pid} onClose={() => setPid(null)} />;
}

function Workspace({ pid, onClose }: { pid: string; onClose: () => void }) {
  const project = useAsync(() => client.getProject(pid), [pid]);
  const [view, setView] = useState<View>(() => (sessionStorage.getItem("composer.view") as View) ?? "inbox");
  const [versionId, setVersionId] = useState<string | null>(null);
  const [selection, select] = useState<Selection | null>(null);
  const [revision, setRevision] = useState(0);
  const changed = useCallback(() => setRevision((r) => r + 1), []);
  const counts = useAsync(() => client.overview(pid), [pid, revision]);

  useEffect(() => { sessionStorage.setItem("composer.view", view); }, [view]);
  useEffect(() => {
    if (!versionId && project.data?.defaultNarrativeVersionId) setVersionId(project.data.defaultNarrativeVersionId);
  }, [project.data, versionId]);

  // Keyboard: digits switch views; "i" jumps to capture (spec §7 persistent inbox via shortcut).
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (isTyping(e) || e.metaKey || e.ctrlKey || e.altKey) return;
      const idx = Number(e.key) - 1;
      if (idx >= 0 && idx < VIEWS.length) { setView(VIEWS[idx]!); e.preventDefault(); }
      if (e.key === "i") {
        setView("inbox");
        e.preventDefault();
        setTimeout(() => document.getElementById("quick-capture")?.focus(), 0);
      }
      if (e.key === "Escape") select(null);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  const ctx = useMemo(() => project.data && ({
    pid, project: project.data, canEdit: project.data.myRole !== "Viewer",
    versionId, setVersionId, selection, select, revision, changed,
  }), [pid, project.data, versionId, selection, revision, changed]);

  if (project.error) return <div className="p-6"><ErrorBanner error={project.error} /><Button className="mt-3" onClick={onClose}>Back to projects</Button></div>;
  if (!ctx) return <p className="p-6 text-sm text-ink-muted">Loading project…</p>;

  const open = counts.data?.openReconciliationCases ?? 0;
  const nav: NavItem[] = [
    { id: "inbox", label: "Inbox", shortcut: "1", badge: counts.data?.unplacedIdeas ? <Badge>{counts.data.unplacedIdeas}</Badge> : undefined },
    { id: "canvas", label: "Canvas", shortcut: "2" },
    { id: "chronology", label: "Chronology", shortcut: "3" },
    { id: "structure", label: "Structure", shortcut: "4" },
    { id: "compare", label: "Compare", shortcut: "5" },
    { id: "script", label: "Script", shortcut: "6", badge: open ? <Badge tone="warn" title={`${open} identity decisions to review`}>{open}</Badge> : undefined },
    { id: "characters", label: "Characters", shortcut: "7" },
  ];

  return (
    <ComposerContext.Provider value={ctx}>
      <AppShell
        product="Narrative Composer"
        project={<button className="hover:underline" onClick={onClose} title="Back to projects">{ctx.project.title}</button>}
        nav={nav}
        active={view}
        onNavigate={(id) => setView(id as View)}
        inspector={<Inspector />}
        headerRight={<><AccessibilitySettings /><Badge>{ctx.project.myRole}</Badge></>}
        status={
          <>
            <span>{counts.data ? `${counts.data.objectCounts.Scene ?? 0} scenes · ${counts.data.objectCounts.StoryEvent ?? 0} events · ${counts.data.objectCounts.Idea ?? 0} ideas · ${counts.data.relationCount} links` : "…"}</span>
            {counts.data?.freshness.map((f) => <span key={f}>{f}</span>)}
            <span className="ml-auto">Press <kbd className="font-mono">i</kbd> to capture · <kbd className="font-mono">1–7</kbd> switch views · <kbd className="font-mono">Esc</kbd> clear selection</span>
          </>
        }
      >
        {view === "inbox" && <InboxView />}
        {view === "canvas" && <CanvasView />}
        {view === "chronology" && <ChronologyView />}
        {view === "structure" && <StructureView />}
        {view === "compare" && <CompareView />}
        {view === "script" && <ScriptView />}
        {view === "characters" && <CharactersView />}
      </AppShell>
    </ComposerContext.Provider>
  );
}
