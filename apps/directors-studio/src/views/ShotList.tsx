import { useState } from "react";
import { client, type Shot, type ShotInput, type ShotStatus, type StoryboardFrame } from "@filmos/ontology-sdk";
import { Badge, Button, Drawer, EmptyState, ErrorBanner, Field, PageHeader, Select, TextArea, TextInput, cx, table, useAction, useAsync, useProduct } from "@filmos/design-system";
import { ANGLES, MOVES, SIZES, SceneRail, canonicalSize, useCoverage } from "../scenes";

const STATUSES: ShotStatus[] = ["Planned", "Approved", "Scheduled", "Shot", "Omitted"];
const tone = (s: ShotStatus) => (s === "Approved" ? "accent" : s === "Shot" ? "ok" : s === "Omitted" ? "neutral" : "warn") as "accent" | "ok" | "neutral" | "warn";

function splitIntentNotes(raw: string | null | undefined) {
  let lighting = "";
  let blocking = "";
  const rest: string[] = [];
  for (const line of (raw ?? "").split("\n")) {
    if (line.startsWith("Lighting: ")) lighting = line.slice("Lighting: ".length);
    else if (line.startsWith("Blocking: ")) blocking = line.slice("Blocking: ".length);
    else rest.push(line);
  }
  return { lighting, blocking, notes: rest.join("\n").trim() };
}

function joinIntentNotes(lighting: string, blocking: string, notes: string) {
  const parts: string[] = [];
  if (lighting.trim()) parts.push(`Lighting: ${lighting.trim()}`);
  if (blocking.trim()) parts.push(`Blocking: ${blocking.trim()}`);
  if (notes.trim()) parts.push(notes.trim());
  return parts.join("\n");
}

export function ShotListView() {
  const { pid, revision, param, go, canEdit } = useProduct();
  const coverage = useCoverage();
  const sceneId = param ?? coverage.data?.find((c) => !c.retired)?.sceneId ?? null;
  const shots = useAsync(() => (sceneId ? client.shots(pid, sceneId) : Promise.resolve([])), [pid, sceneId, revision]);
  const scene = useAsync(() => (sceneId ? client.scene(pid, sceneId) : Promise.resolve(null)), [pid, sceneId]);
  const [editing, setEditing] = useState<Shot | "new" | null>(null);
  const act = useAction();
  const c = coverage.data?.find((x) => x.sceneId === sceneId);
  const totalSetup = (shots.data ?? []).filter((s) => s.status !== "Omitted").reduce((a, s) => a + (s.estimatedSetupMinutes ?? 0), 0);
  return (
    <div className="flex h-full flex-col">
      <PageHeader title="Shot list" description={c ? <>{c.heading ?? c.title} · {(c.pageEighths / 8).toFixed(2).replace(/\.00$/, "")} pg · {shots.data?.length ?? 0} shots · ~{Math.round(totalSetup / 6) / 10}h of setups</> : "Pick or create a scene."}
        actions={<>
          <Button size="sm" onClick={() => act.run(() => client.download(client.shotListCsvUrl(pid), "shot-list.csv"), "Exported shot-list.csv", { skipRefresh: true })}>Export CSV</Button>
          <Button size="sm" onClick={() => window.print()}>Print</Button>
          {canEdit && sceneId && <Button variant="primary" onClick={() => setEditing("new")}>Add shot</Button>}
        </>} />
      <div className="flex min-h-0 flex-1">
        {coverage.data && <SceneRail coverage={coverage.data} selected={sceneId} onSelect={(id) => go("shots", id)} />}
        <div className="min-w-0 flex-1 space-y-4 overflow-y-auto p-6">
          <ErrorBanner error={shots.error ?? act.error} onDismiss={act.clear} />
          {scene.data && (
            <details className="no-print border border-line">
              <summary className="cursor-pointer px-4 py-2 text-[12px] text-ink-muted">Scene text ({scene.data.blocks.length} blocks)</summary>
              <div className="max-h-72 space-y-1.5 overflow-y-auto border-t border-line px-6 py-3 text-[12px] leading-relaxed" style={{ fontFamily: "var(--font-script)" }}>
                {scene.data.blocks.map((b, i) => (
                  <p key={i} className={cx(b.type === "character" && "mt-2 pl-[35%] uppercase", b.type === "dialogue" && "pl-[20%] pr-[15%]", b.type === "parenthetical" && "pl-[28%] text-ink-muted", b.type === "transition" && "text-right uppercase")}>{b.text}</p>
                ))}
              </div>
            </details>
          )}
          {!sceneId ? <EmptyState title="No scenes yet">Create a scene from the left rail to start planning coverage.</EmptyState> :
            shots.data?.length === 0 ? <EmptyState title="No shots planned">Break the scene into setups: size, movement, lens, lighting, blocking, and story purpose.</EmptyState> : (
            <table className={table.wrap}>
              <thead className={table.head}><tr><th className={table.th}>#</th><th className={table.th}>Shot</th><th className={table.th}>Size / angle / move</th><th className={table.th}>Lens</th><th className={`${table.th} text-right`}>Setup</th><th className={table.th}>Frames</th><th className={table.th}>Status</th><th className={`${table.th} no-print`} /></tr></thead>
              <tbody>
                {shots.data?.map((s, i) => {
                  const intent = splitIntentNotes(s.notes);
                  return (
                    <tr key={s.id} className={cx(table.row, s.status === "Omitted" && "opacity-50")}>
                      <td className={cx(table.td, "tabular-nums text-ink")}>{s.number}</td>
                      <td className={table.td}>
                        {canEdit ? <button type="button" className="text-left hover:underline" onClick={() => setEditing(s)}>{s.description}</button> : s.description}
                        {s.purpose && <span className="block text-[11px] text-ink-faint">{s.purpose}</span>}
                        {intent.lighting && <span className="block text-[11px] text-ink-muted">Lighting: {intent.lighting}</span>}
                        {intent.blocking && <span className="block text-[11px] text-ink-muted">Blocking: {intent.blocking}</span>}
                        {s.subjects.length > 0 && <span className="block text-[11px] text-ink-faint">on {s.subjects.join(", ")}</span>}
                      </td>
                      <td className={table.td}>{[s.size, s.angle, s.movement].filter(Boolean).join(" · ") || "—"}</td>
                      <td className={table.td}>{s.lens ?? "—"}</td>
                      <td className={table.num}>{s.estimatedSetupMinutes != null ? `${s.estimatedSetupMinutes}m` : "—"}</td>
                      <td className={table.td}>{s.frames.length || <span className="text-ink-faint">0</span>}</td>
                      <td className={table.td}><Badge tone={tone(s.status)}>{s.status}</Badge>{s.takeCount > 0 && <span className="ml-1 text-[11px] text-ink-faint">{s.takeCount}t</span>}</td>
                      <td className={cx(table.td, "no-print whitespace-nowrap text-[11px]")}>
                        {canEdit && i > 0 && <button type="button" aria-label={`Move ${s.number} up`} className="underline underline-offset-4" onClick={() => act.run(() => client.moveShot(pid, s.id, i > 1 ? shots.data![i - 2]!.id : null, s.version))}>up</button>}{" "}
                        {canEdit && i < shots.data!.length - 1 && <button type="button" aria-label={`Move ${s.number} down`} className="underline underline-offset-4" onClick={() => act.run(() => client.moveShot(pid, s.id, shots.data![i + 1]!.id, s.version))}>down</button>}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          )}
        </div>
      </div>
      {editing && sceneId && <ShotDrawer sceneId={sceneId} shot={editing === "new" ? null : editing} characters={scene.data?.characters ?? []} onClose={() => setEditing(null)} />}
    </div>
  );
}

export function ShotDrawer({ sceneId, shot, characters, onClose }: { sceneId: string; shot: Shot | null; characters: string[]; onClose: () => void }) {
  const { pid } = useProduct();
  const act = useAction();
  const initialIntent = splitIntentNotes(shot?.notes);
  const [lighting, setLighting] = useState(initialIntent.lighting);
  const [blocking, setBlocking] = useState(initialIntent.blocking);
  const [f, setF] = useState<ShotInput>(() => shot
    ? {
        number: shot.number, description: shot.description, size: canonicalSize(shot.size), angle: shot.angle ?? "", movement: shot.movement ?? "",
        lens: shot.lens ?? "", purpose: shot.purpose ?? "", subjects: shot.subjects, estimatedSetupMinutes: shot.estimatedSetupMinutes ?? undefined,
        estimatedDurationSeconds: shot.estimatedDurationSeconds ?? undefined, status: shot.status, notes: initialIntent.notes, frames: shot.frames,
      }
    : { description: "", size: "WS", angle: "Eye level", movement: "Static", subjects: [], frames: [], status: "Planned", notes: "" });

  const set = (k: keyof ShotInput) => (e: { target: { value: string } }) =>
    setF({ ...f, [k]: ["estimatedSetupMinutes", "estimatedDurationSeconds"].includes(k) ? (e.target.value === "" ? undefined : Number(e.target.value)) : e.target.value });
  const frames = f.frames ?? [];
  const setFrame = (i: number, patch: Partial<StoryboardFrame>) => setF({ ...f, frames: frames.map((x, j) => (j === i ? { ...x, ...patch } : x)) });
  const moveFrame = (i: number, dir: -1 | 1) => {
    const j = i + dir;
    if (j < 0 || j >= frames.length) return;
    const next = [...frames];
    [next[i], next[j]] = [next[j]!, next[i]!];
    setF({ ...f, frames: next });
  };
  const save = async () => {
    const body = { ...f, sceneId, notes: joinIntentNotes(lighting, blocking, f.notes ?? ""), frames: frames.filter((x) => x.caption.trim()) };
    const r = await act.run(() => shot ? client.updateShot(pid, shot.id, { ...body, expectedVersion: shot.version }) : client.createShot(pid, body), "Shot saved");
    if (r) onClose();
  };
  const sizeOptions = f.size && !SIZES.includes(f.size) ? [f.size, ...SIZES] : SIZES;
  return (
    <Drawer title={shot ? `Shot ${shot.number}` : "New shot"} onClose={onClose} footer={<><Button onClick={onClose}>Cancel</Button><Button variant="primary" onClick={save} disabled={act.busy || !f.description?.trim()}>Save</Button></>}>
      <ErrorBanner error={act.error} onDismiss={act.clear} />
      <div className="grid grid-cols-[5rem_1fr] gap-3">
        <Field label="Number" hint={shot ? undefined : "auto"}><TextInput value={f.number ?? ""} placeholder="auto" onChange={set("number")} /></Field>
        <Field label="Description"><TextInput value={f.description ?? ""} onChange={set("description")} /></Field>
      </div>
      <div className="grid grid-cols-3 gap-3">
        <Field label="Size"><Select value={f.size ?? "WS"} onChange={set("size")}>{sizeOptions.map((s) => <option key={s} value={s}>{s}</option>)}</Select></Field>
        <Field label="Angle"><Select value={f.angle ?? "Eye level"} onChange={set("angle")}>{ANGLES.map((s) => <option key={s} value={s}>{s}</option>)}</Select></Field>
        <Field label="Movement"><Select value={f.movement ?? "Static"} onChange={set("movement")}>{MOVES.map((s) => <option key={s} value={s}>{s}</option>)}</Select></Field>
      </div>
      <div className="grid grid-cols-3 gap-3">
        <Field label="Lens"><TextInput value={f.lens ?? ""} placeholder="35mm" onChange={set("lens")} /></Field>
        <Field label="Setup (min)"><TextInput type="number" min={0} value={f.estimatedSetupMinutes ?? ""} onChange={set("estimatedSetupMinutes")} /></Field>
        <Field label="Screen (s)"><TextInput type="number" min={0} value={f.estimatedDurationSeconds ?? ""} onChange={set("estimatedDurationSeconds")} /></Field>
      </div>
      <Field label={`Purpose (${(f.purpose ?? "").length}/32)`} hint="What this shot does for the story (max 32 chars)">
        <TextInput maxLength={32} value={f.purpose ?? ""} onChange={set("purpose")} />
      </Field>
      <Field label="Lighting intent" hint="Key direction, mood, practicals, color temperature">
        <TextInput value={lighting} placeholder="Soft rain-diffused top light, warm practical lamp" onChange={(e) => setLighting(e.target.value)} />
      </Field>
      <Field label="Blocking & floor notes" hint="Actor marks, camera track path, eyelines">
        <TextInput value={blocking} placeholder="Track left-to-right past doorway; subject crosses on line 3" onChange={(e) => setBlocking(e.target.value)} />
      </Field>
      {characters.length > 0 && (
        <fieldset>
          <legend className="section-label mb-1">Subjects</legend>
          <div className="flex flex-wrap gap-3 text-[12px]">
            {characters.map((c) => (
              <label key={c} className="flex items-center gap-1"><input type="checkbox" checked={f.subjects?.includes(c)} onChange={(e) => setF({ ...f, subjects: e.target.checked ? [...(f.subjects ?? []), c] : (f.subjects ?? []).filter((x) => x !== c) })} />{c}</label>
            ))}
          </div>
        </fieldset>
      )}
      <Field label="Status"><Select value={f.status} onChange={set("status")}>{STATUSES.map((s) => <option key={s}>{s}</option>)}</Select></Field>
      <Field label="Notes"><TextArea value={f.notes ?? ""} onChange={set("notes")} /></Field>
      <section>
        <h3 className="section-label mb-2">Storyboard frames</h3>
        <ol className="space-y-2">
          {frames.map((fr, i) => (
            <li key={fr.id} className="space-y-1 border border-line p-2">
              <div className="grid grid-cols-[1fr_4rem_auto] gap-2">
                <TextInput aria-label={`Frame ${i + 1} caption`} value={fr.caption} placeholder="Frame caption" onChange={(e) => setFrame(i, { caption: e.target.value })} />
                <TextInput aria-label={`Frame ${i + 1} seconds`} type="number" min={0} placeholder="s" value={fr.durationSeconds ?? ""} onChange={(e) => setFrame(i, { durationSeconds: e.target.value === "" ? null : Number(e.target.value) })} />
                <div className="flex items-center gap-1 text-[11px]">
                  <button type="button" aria-label="Move frame up" disabled={i === 0} onClick={() => moveFrame(i, -1)} className="px-1 disabled:opacity-30">↑</button>
                  <button type="button" aria-label="Move frame down" disabled={i === frames.length - 1} onClick={() => moveFrame(i, 1)} className="px-1 disabled:opacity-30">↓</button>
                  <button type="button" className="underline underline-offset-4 hover:text-danger" onClick={() => setF({ ...f, frames: frames.filter((_, j) => j !== i) })}>remove</button>
                </div>
              </div>
              <TextInput aria-label={`Frame ${i + 1} image URL`} className="text-[11px]" placeholder="image URL (optional, https)" value={fr.imageUrl ?? ""} onChange={(e) => setFrame(i, { imageUrl: e.target.value || null })} />
            </li>
          ))}
        </ol>
        <Button size="sm" className="mt-2" onClick={() => setF({ ...f, frames: [...frames, { id: crypto.randomUUID(), caption: "" }] })}>Add frame</Button>
      </section>
    </Drawer>
  );
}
