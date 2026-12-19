import { useEffect, useState } from "react";
import { client, useDevSession } from "@filmos/ontology-sdk";
import { AccessibilitySettings, AppShell, Badge, Button, DevLogin, ErrorBanner, ProjectPicker, useAsync, type NavItem } from "@filmos/design-system";
import { StudioContext, type StudioState } from "./context";
import { OverviewView } from "./views/Overview";
import { ObjectsView } from "./views/Objects";
import { RelationshipsView } from "./views/Relationships";
import { IntegrationView } from "./views/Integration";
import { ImpactView } from "./views/Impact";
import { AuditView } from "./views/Audit";

type View = "overview" | "objects" | "relationships" | "integration" | "impact" | "audit";

/**
 * Minimal Master Ontology Studio (spec §38 MVP scope): read-only object inspector, provenance, relationship paths,
 * import runs, reconciliation queue, revision comparison and impact preview. Tables first; the graph is optional.
 */
export function App() {
  const { userId } = useDevSession();
  const [pid, setPid] = useState<string | null>(() => new URLSearchParams(location.search).get("project"));
  useEffect(() => {
    const url = new URL(location.href);
    if (pid) url.searchParams.set("project", pid); else url.searchParams.delete("project");
    history.replaceState(null, "", url);
  }, [pid]);
  if (!userId) return <DevLogin product="Ontology Studio" tagline="Cross-domain visibility for productions, whichever tools they use for authoring." />;
  if (!pid) return <ProjectPicker onOpen={setPid} />;
  return <Studio key={pid} pid={pid} onClose={() => setPid(null)} />;
}

function Studio({ pid, onClose }: { pid: string; onClose: () => void }) {
  const project = useAsync(() => client.getProject(pid), [pid]);
  const [view, setView] = useState<View>("overview");
  const [focus, setFocus] = useState<string | null>(null);
  const [revision, setRevision] = useState(0);
  const overview = useAsync(() => client.overview(pid), [pid, revision]);
  if (project.error) return <div className="p-6"><ErrorBanner error={project.error} /><Button className="mt-3" onClick={onClose}>Back</Button></div>;
  if (!project.data) return <p className="p-6 text-sm text-ink-muted">Loading…</p>;

  const ctx: StudioState = {
    pid, project: project.data, focus, revision,
    inspect: (id) => { setFocus(id); setView("objects"); },
    explore: (id) => { setFocus(id); setView("relationships"); },
    changed: () => setRevision((r) => r + 1),
  };
  const open = overview.data?.openReconciliationCases ?? 0;
  const nav: NavItem[] = [
    { id: "overview", label: "Overview" },
    { id: "objects", label: "Objects" },
    { id: "relationships", label: "Relationships" },
    { id: "impact", label: "Impact" },
    { id: "integration", label: "Integrations", badge: open ? <Badge tone="warn">{open}</Badge> : undefined },
    { id: "audit", label: "Audit" },
  ];
  return (
    <StudioContext.Provider value={ctx}>
      <AppShell
        product="Ontology Studio"
        project={<button className="hover:underline" onClick={onClose}>{project.data.title}</button>}
        nav={nav}
        active={view}
        onNavigate={(v) => setView(v as View)}
        headerRight={<><AccessibilitySettings /><Badge>{project.data.myRole}</Badge><Badge tone="accent">read-mostly</Badge></>}
        status={<>{overview.data?.freshness.map((f) => <span key={f}>{f}</span>)}<span className="ml-auto">Studio is optional: every object here is also reachable through the API and the authoring apps.</span></>}
      >
        {view === "overview" && <OverviewView />}
        {view === "objects" && <ObjectsView />}
        {view === "relationships" && <RelationshipsView />}
        {view === "impact" && <ImpactView />}
        {view === "integration" && <IntegrationView />}
        {view === "audit" && <AuditView />}
      </AppShell>
    </StudioContext.Provider>
  );
}
