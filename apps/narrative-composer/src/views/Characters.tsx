import { useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { Button, EmptyState, ErrorBanner, KindTag, PageHeader, TextInput, cx, useAnnounce, useAsync } from "@filmos/design-system";
import { useComposer } from "../context";

export function CharactersView() {
  const { pid, canEdit, revision, changed, select, selection } = useComposer();
  const announce = useAnnounce();
  const chars = useAsync(() => client.characters(pid), [pid, revision]);
  const [name, setName] = useState("");
  const [error, setError] = useState<unknown>(null);
  return (
    <div>
      <PageHeader title="Characters" description="Characters found in imported scripts appear here automatically, linked to the scenes they appear in." />
      <div className="space-y-4 p-6">
        <ErrorBanner error={error ?? chars.error} onDismiss={() => setError(null)} />
        {canEdit && (
          <form className="flex gap-2" onSubmit={async (e) => {
            e.preventDefault();
            try { await client.createCharacter(pid, { name: name.trim() }); setName(""); announce("Character added"); changed(); } catch (err) { setError(err); }
          }}>
            <TextInput aria-label="Character name" placeholder="Add a character" value={name} onChange={(e) => setName(e.target.value)} />
            <Button type="submit" variant="primary" disabled={!name.trim()}>Add</Button>
          </form>
        )}
        {(chars.data ?? []).length === 0 ? <EmptyState title="No characters yet" /> : (
          <ul className="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
            {chars.data!.map((c) => (
              <li key={c.id}>
                <button onClick={() => select({ id: c.id, type: "Character" })}
                  className={cx("w-full rounded-lg border bg-surface p-3 text-left", selection?.id === c.id ? "border-accent ring-1 ring-accent" : "border-line")}>
                  <KindTag kind="character" />
                  <p className="font-medium">{c.name}</p>
                  {c.aliases.length > 0 && <p className="text-xs text-ink-faint">aka {c.aliases.join(", ")}</p>}
                  {c.description && <p className="mt-1 line-clamp-2 text-sm text-ink-muted">{c.description}</p>}
                  {c.motivation && <p className="mt-1 truncate text-xs text-ink-muted"><span className="text-ink-faint">drive:</span> {c.motivation}</p>}
                  {c.arc && <p className="truncate text-xs text-ink-muted"><span className="text-ink-faint">arc:</span> {c.arc}</p>}
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}
