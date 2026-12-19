import { useState } from "react";
import { client, type BreakdownScene, type Requirement, type ResourceCategory } from "@filmos/ontology-sdk";
import { Badge, Button, ErrorBanner, PageHeader, SceneNo, Select, TextInput, Tabs, cx, table, useAction, useAsync, useProduct } from "@filmos/design-system";

export const CATEGORIES: ResourceCategory[] = ["Cast", "Extra", "Location", "Prop", "Wardrobe", "Vehicle", "Equipment", "Animal", "Vfx", "Stunt", "Crew", "Other"];

export function BreakdownView() {
  const { pid, revision, canEdit } = useProduct();
  const data = useAsync(() => client.breakdown(pid), [pid, revision]);
  const resources = useAsync(() => client.resources(pid), [pid, revision]);
  const act = useAction();
  const [filter, setFilter] = useState<"all" | "proposed" | "empty">("all");
  const scenes = (data.data ?? []).filter((s) => !s.retired)
    .filter((s) => filter === "all" || (filter === "proposed" ? s.requirements.some((r) => r.reviewState === "Proposed") : s.requirements.length === 0));
  const proposed = (data.data ?? []).flatMap((s) => s.requirements).filter((r) => r.reviewState === "Proposed").length;
  return (
    <div>
      <PageHeader title="Breakdown" description="What each scene needs. System suggestions arrive as proposals and never count until a person confirms them."
        actions={canEdit && <Button onClick={async () => { const r = await act.run(() => client.suggestRequirements(pid)); if (r) act.clear(); }} disabled={act.busy}>Suggest cast and locations</Button>} />
      <div className="space-y-4 p-6">
        <ErrorBanner error={act.error ?? data.error} onDismiss={act.clear} />
        <Tabs label="Filter scenes" value={filter} onChange={setFilter} options={[
          { id: "all", label: `all scenes` }, { id: "proposed", label: `needs review (${proposed})` }, { id: "empty", label: "no requirements" }]} />
        <div className="space-y-3">
          {scenes.map((s) => <SceneBreakdown key={s.sceneId} scene={s} resources={resources.data ?? []} />)}
        </div>
      </div>
    </div>
  );
}

function SceneBreakdown({ scene, resources }: { scene: BreakdownScene; resources: { id: string; name: string; category: ResourceCategory }[] }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  const [cat, setCat] = useState<ResourceCategory>("Prop");
  const [name, setName] = useState("");
  const [qty, setQty] = useState(1);
  const groups = CATEGORIES.map((c) => [c, scene.requirements.filter((r) => r.category === c && r.reviewState !== "Rejected")] as const).filter(([, r]) => r.length > 0);
  return (
    <section className="border border-line">
      <header className="flex flex-wrap items-center gap-3 border-b border-line px-4 py-2.5">
        <SceneNo n={scene.sceneNumber} />
        <h3 className="text-[13px] text-ink">{scene.heading ?? scene.title}</h3>
        <span className="text-[11px] text-ink-faint">{scene.pages} pg</span>
        {scene.characters.length > 0 && <span className="text-[11px] text-ink-muted">{scene.characters.join(", ")}</span>}
      </header>
      {scene.summary && <p className="border-b border-line px-4 py-2 text-[12px] text-ink-muted">{scene.summary}</p>}
      <div className="grid gap-x-6 gap-y-3 px-4 py-3 sm:grid-cols-2 xl:grid-cols-3">
        {groups.map(([c, reqs]) => (
          <div key={c}>
            <p className="section-label mb-1">{c}</p>
            <ul className="space-y-1 text-[12px]">
              {reqs.map((r) => <RequirementRow key={r.id} r={r} resources={resources.filter((x) => x.category === r.category)} />)}
            </ul>
          </div>
        ))}
        {groups.length === 0 && <p className="text-[12px] text-ink-faint">No requirements recorded.</p>}
      </div>
      {canEdit && (
        <form className="flex flex-wrap items-center gap-2 border-t border-line px-4 py-2"
          onSubmit={async (e) => { e.preventDefault(); if (!name.trim()) return; const r = await act.run(() => client.createRequirement(pid, { sceneId: scene.sceneId, category: cat, name, quantity: qty, reviewState: "Confirmed" }), "Requirement added"); if (r) setName(""); }}>
          <Select aria-label="Category" className="h-8 w-32 text-xs" value={cat} onChange={(e) => setCat(e.target.value as ResourceCategory)}>
            {CATEGORIES.map((c) => <option key={c}>{c}</option>)}
          </Select>
          <TextInput aria-label="Requirement" placeholder="e.g. vintage film projector" className="h-8 min-w-48 flex-1 text-xs" value={name} onChange={(e) => setName(e.target.value)} />
          <TextInput aria-label="Quantity" type="number" min={1} className="h-8 w-16 text-xs" value={qty} onChange={(e) => setQty(Number(e.target.value))} />
          <Button size="sm" type="submit" disabled={act.busy}>Add</Button>
          {act.error ? <div className="w-full"><ErrorBanner error={act.error} onDismiss={act.clear} /></div> : null}
        </form>
      )}
    </section>
  );
}

function RequirementRow({ r, resources }: { r: Requirement; resources: { id: string; name: string }[] }) {
  const { pid, canEdit } = useProduct();
  const act = useAction();
  return (
    <li className={cx("flex flex-wrap items-center gap-x-2", r.reviewState === "Proposed" && "text-ink-muted")}>
      <span>{r.name}{r.quantity > 1 ? ` ×${r.quantity}` : ""}</span>
      {r.allocations.map((a) => <span key={a.id} className="text-ink-faint">→ {a.resourceName}</span>)}
      {r.reviewState === "Proposed" && (
        <>
          <Badge tone="accent">proposed</Badge>
          {canEdit && <button className="text-[11px] text-ok underline underline-offset-4" onClick={() => act.run(() => client.updateRequirement(pid, r.id, { reviewState: "Confirmed", expectedVersion: r.version }), "Confirmed")}>confirm</button>}
          {canEdit && <button className="text-[11px] text-ink-faint underline underline-offset-4" onClick={() => act.run(() => client.updateRequirement(pid, r.id, { reviewState: "Rejected", expectedVersion: r.version }), "Rejected")}>reject</button>}
        </>
      )}
      {canEdit && r.allocations.length === 0 && resources.length > 0 && (
        <select aria-label={`Allocate ${r.name}`} className="bg-transparent text-[11px] text-ink-faint underline" value=""
          onChange={(e) => e.target.value && act.run(() => client.allocate(pid, r.id, { resourceId: e.target.value }), "Allocated")}>
          <option value="">allocate…</option>
          {resources.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
        </select>
      )}
      {act.error ? <span className="w-full text-[11px] text-danger">{String((act.error as Error).message)}</span> : null}
    </li>
  );
}

export { table };
