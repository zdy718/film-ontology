import { useMemo, useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { Button, ErrorBanner, PageHeader, Select, useAsync, useProduct } from "@filmos/design-system";
import { ScriptPage, pageEighths, pages } from "../format";

/** Read-only formatted script with Courier Prime typography, character filtering, and print/PDF output. */
export function ReadView() {
  const { pid, revision } = useProduct();
  const drafts = useAsync(() => client.drafts(pid), [pid, revision]);
  const [id, setId] = useState<string>("");
  const [charFilter, setCharFilter] = useState<string>("");
  const draft = drafts.data?.find((d) => d.id === id) ?? drafts.data?.find((d) => d.isMine) ?? drafts.data?.[0];

  const characters = useMemo(() => {
    if (!draft) return [];
    const set = new Set<string>();
    for (const s of draft.scenes) {
      for (const b of s.blocks) {
        if (b.type === "character" && b.text.trim()) set.add(b.text.trim().replace(/\s*\([^)]*\)\s*$/, "").toUpperCase());
      }
    }
    return Array.from(set).sort();
  }, [draft]);

  const visibleScenes = useMemo(() => {
    if (!draft) return [];
    if (!charFilter) return draft.scenes;
    return draft.scenes.filter((s) =>
      s.blocks.some((b) => b.type === "character" && b.text.trim().toUpperCase().startsWith(charFilter)),
    );
  }, [draft, charFilter]);

  return (
    <div>
      <PageHeader
        title={draft?.title ?? "Read"}
        description={draft ? `${draft.isMine ? "Your draft" : `${draft.authorName}'s shared draft`} · ${visibleScenes.length}/${draft.scenes.length} scenes · ~${pages(pageEighths(visibleScenes))} pages` : undefined}
        actions={
          <div className="no-print flex flex-wrap items-center gap-2">
            {characters.length > 0 && (
              <Select aria-label="Filter by character" className="w-44" value={charFilter} onChange={(e) => setCharFilter(e.target.value)}>
                <option value="">All characters</option>
                {characters.map((c) => <option key={c} value={c}>{c}</option>)}
              </Select>
            )}
            {drafts.data && drafts.data.length > 1 && (
              <Select aria-label="Draft" className="w-56" value={draft?.id} onChange={(e) => setId(e.target.value)}>
                {drafts.data.map((d) => <option key={d.id} value={d.id}>{d.isMine ? "My draft" : d.authorName}</option>)}
              </Select>
            )}
            {draft && <Button size="sm" variant="primary" onClick={() => window.print()}>Print / Save PDF</Button>}
          </div>
        }
      />
      <ErrorBanner error={drafts.error} />
      {draft && (
        <div className="px-4 py-6">
          <article className="surface-card mx-auto max-w-[46rem] px-10 py-12 text-[13px] leading-[1.55]" style={{ fontFamily: "var(--font-script)" }}>
          <div className="mb-16 text-center">
            <h2 className="text-[18px] font-semibold uppercase tracking-[0.06em] text-ink">{draft.title}</h2>
            {Object.entries(draft.titlePage).filter(([k]) => k !== "Title").map(([k, v]) => (
              <p key={k} className="mt-2 text-ink-muted">{k === "Credit" || k === "Author" ? v : `${k}: ${v}`}</p>
            ))}
          </div>
          {visibleScenes.map((s) => {
            const sceneNum = draft.scenes.findIndex((x) => x.sceneId === s.sceneId) + 1;
            return <ScriptPage key={s.sceneId} heading={s.heading} blocks={s.blocks} number={String(sceneNum)} />;
          })}
          </article>
        </div>
      )}
    </div>
  );
}
