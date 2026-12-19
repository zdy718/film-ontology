import { useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { ErrorBanner, PageHeader, Select, useAsync, useProduct } from "@filmos/design-system";
import { ScriptPage, pageEighths, pages } from "../format";

/** Read-only formatted script: your draft, or any teammate's draft they have shared with the project. */
export function ReadView() {
  const { pid, revision } = useProduct();
  const drafts = useAsync(() => client.drafts(pid), [pid, revision]);
  const [id, setId] = useState<string>("");
  const draft = drafts.data?.find((d) => d.id === id) ?? drafts.data?.find((d) => d.isMine) ?? drafts.data?.[0];
  return (
    <div>
      <PageHeader title={draft?.title ?? "Read"} description={draft ? `${draft.isMine ? "Your draft" : `${draft.authorName}'s shared draft`} · ${draft.scenes.length} scenes · ~${pages(pageEighths(draft.scenes))} pages` : undefined}
        actions={drafts.data && drafts.data.length > 1 && <Select aria-label="Draft" className="w-64" value={draft?.id} onChange={(e) => setId(e.target.value)}>{drafts.data.map((d) => <option key={d.id} value={d.id}>{d.isMine ? "My draft" : d.authorName}</option>)}</Select>} />
      <ErrorBanner error={drafts.error} />
      {draft && (
        <article className="mx-auto max-w-[46rem] px-10 py-12 font-mono text-[13px] leading-[1.55]">
          <header className="mb-16 text-center">
            <h2 className="text-[18px] uppercase tracking-[0.06em] text-ink">{draft.title}</h2>
            {Object.entries(draft.titlePage).filter(([k]) => k !== "Title").map(([k, v]) => <p key={k} className="mt-2 text-ink-muted">{k === "Credit" || k === "Author" ? v : `${k}: ${v}`}</p>)}
          </header>
          {draft.scenes.map((s, i) => <ScriptPage key={s.sceneId} heading={s.heading} blocks={s.blocks} number={String(i + 1)} />)}
        </article>
      )}
    </div>
  );
}
