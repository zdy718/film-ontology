import type { ScriptBlock } from "@filmos/ontology-sdk";
import { cx } from "@filmos/design-system";

export const BLOCK_TYPES = ["action", "character", "dialogue", "parenthetical", "transition", "centered", "note"] as const;
export type BlockType = (typeof BLOCK_TYPES)[number];

/** What follows when you press Enter at the end of a block (screenwriting convention). */
export const NEXT: Record<string, BlockType> = { action: "action", character: "dialogue", parenthetical: "dialogue", dialogue: "character", transition: "action", centered: "action", note: "action" };

/** Page-like layout in monospace: character at ~37%, dialogue ~25–75%, parentheticals ~31%, transitions right. */
export const blockClass = (t: string) => cx(
  "block w-full whitespace-pre-wrap",
  t === "action" && "mt-3",
  t === "character" && "mt-3 pl-[37%] uppercase",
  t === "dialogue" && "pl-[25%] pr-[20%]",
  t === "parenthetical" && "pl-[31%] pr-[28%] text-ink-muted",
  t === "transition" && "mt-3 text-right uppercase",
  t === "centered" && "mt-3 text-center",
  t === "note" && "mt-3 border-l-2 border-warn/60 pl-3 text-warn/90",
  (t === "section" || t === "synopsis") && "mt-3 text-ink-faint",
);

export function ScriptPage({ heading, blocks, number }: { heading: string; blocks: ScriptBlock[]; number?: string | null }) {
  return (
    <section className="mb-10">
      <h3 className="mb-1 flex gap-4 uppercase text-ink"><span className="w-8 shrink-0 text-ink-faint">{number}</span>{heading}</h3>
      <div className="pl-12">
        {blocks.map((b, i) => (
          <p key={i} className={blockClass(b.type)}>{b.type === "parenthetical" && !b.text.startsWith("(") ? `(${b.text})` : b.text}</p>
        ))}
      </div>
    </section>
  );
}

/** 55 lines a page, approximate characters per line per block type: the same heuristic as the server. */
export function pageEighths(scenes: { heading: string; blocks: ScriptBlock[] }[]) {
  const width: Record<string, number> = { action: 60, character: 38, dialogue: 35, parenthetical: 25, transition: 60, centered: 60 };
  let lines = 0;
  for (const s of scenes) {
    lines += 2;
    for (const b of s.blocks) {
      if (b.type === "note" || b.type === "synopsis" || b.type === "section") continue;
      const w = width[b.type] ?? 60;
      lines += Math.max(1, Math.ceil(b.text.length / w)) + (b.type === "action" || b.type === "character" || b.type === "transition" ? 1 : 0);
    }
  }
  return Math.max(1, Math.round((lines / 55) * 8));
}

export const pages = (eighths: number) => `${Math.floor(eighths / 8)}${eighths % 8 ? ` ${eighths % 8}/8` : ""}`;
