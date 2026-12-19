import type { ScriptBlock } from "@filmos/ontology-sdk";
import { cx } from "@filmos/design-system";

export const BLOCK_TYPES = [
  "action",
  "character",
  "dialogue",
  "parenthetical",
  "transition",
  "centered",
  "lyric",
  "section",
  "synopsis",
  "note",
  "page_break",
] as const;
export type BlockType = (typeof BLOCK_TYPES)[number];

/** What follows when you press Enter at the end of a block (screenwriting convention). */
export const NEXT: Record<string, BlockType> = {
  action: "action",
  character: "dialogue",
  parenthetical: "dialogue",
  dialogue: "character",
  transition: "action",
  centered: "action",
  lyric: "lyric",
  section: "action",
  synopsis: "action",
  note: "action",
  page_break: "action",
};

/** Page-like layout in Courier Prime: character at ~37%, dialogue ~25–75%, parentheticals ~31%, transitions right. */
export const blockClass = (t: string) => cx(
  "block w-full whitespace-pre-wrap",
  t === "action" && "mt-3",
  t === "character" && "mt-3 pl-[37%] uppercase",
  t === "dialogue" && "pl-[25%] pr-[20%]",
  t === "parenthetical" && "pl-[31%] pr-[28%] text-ink-muted",
  t === "transition" && "mt-3 text-right uppercase",
  t === "centered" && "mt-3 text-center",
  t === "lyric" && "mt-2 pl-[25%] pr-[20%] italic",
  t === "note" && "mt-3 border-l-2 border-warn/60 pl-3 text-warn/90 no-print",
  t === "section" && "mt-4 text-xs uppercase tracking-[0.12em] text-ink-faint no-print",
  t === "synopsis" && "mt-2 italic text-ink-faint no-print",
  t === "page_break" && "my-4 border-t border-dashed border-line-strong pt-1 text-center text-[10px] uppercase tracking-[0.1em] text-ink-faint print-page-break",
);

export function ScriptPage({ heading, blocks, number }: { heading: string; blocks: ScriptBlock[]; number?: string | null }) {
  // Group adjacent dual-dialogue blocks with their preceding character/dialogue cluster for side-by-side display.
  const rows: ({ kind: "single"; block: ScriptBlock } | { kind: "dual"; left: ScriptBlock[]; right: ScriptBlock[] })[] = [];
  let i = 0;
  while (i < blocks.length) {
    const b = blocks[i]!;
    if (b.type === "character") {
      const left: ScriptBlock[] = [b];
      let j = i + 1;
      while (j < blocks.length && (blocks[j]!.type === "parenthetical" || blocks[j]!.type === "dialogue") && !blocks[j]!.dual) {
        left.push(blocks[j]!);
        j++;
      }
      if (j < blocks.length && blocks[j]!.type === "character" && blocks[j]!.dual) {
        const right: ScriptBlock[] = [blocks[j]!];
        j++;
        while (j < blocks.length && (blocks[j]!.type === "parenthetical" || blocks[j]!.type === "dialogue")) {
          right.push(blocks[j]!);
          j++;
        }
        rows.push({ kind: "dual", left, right });
        i = j;
        continue;
      }
    }
    rows.push({ kind: "single", block: b });
    i++;
  }

  return (
    <section className="mb-10" style={{ fontFamily: "var(--font-script)" }}>
      <h3 className="print-avoid-break mb-1 flex gap-4 font-semibold uppercase text-ink">
        <span className="w-8 shrink-0 text-ink-faint">{number}</span>
        {heading}
      </h3>
      <div className="pl-12">
        {rows.map((row, idx) =>
          row.kind === "dual" ? (
            <div key={idx} className="print-avoid-break mt-3 grid grid-cols-2 gap-6">
              {[row.left, row.right].map((col, ci) => (
                <div key={ci}>
                  {col.map((b, bi) => (
                    <p key={bi} className={cx(
                      b.type === "character" && "text-center uppercase",
                      b.type === "parenthetical" && "text-center text-ink-muted",
                      b.type === "dialogue" && "px-2",
                    )}>
                      {b.type === "parenthetical" && !b.text.startsWith("(") ? `(${b.text})` : b.text}
                    </p>
                  ))}
                </div>
              ))}
            </div>
          ) : row.block.type === "page_break" ? (
            <div key={idx} className={blockClass("page_break")}><span className="no-print">page break</span></div>
          ) : (
            <p key={idx} className={blockClass(row.block.type)}>
              {row.block.type === "parenthetical" && !row.block.text.startsWith("(") ? `(${row.block.text})` : row.block.text}
            </p>
          ),
        )}
      </div>
    </section>
  );
}

/** Matches backend ScriptMetrics.cs identically: 55 lines/page, 57 chars/action line, 35 chars/dialogue line, 25/parenthetical. */
export function sceneLines(blocks: ScriptBlock[]): number {
  let lines = 2; // heading plus blank line
  for (const b of blocks) {
    const len = Math.max(1, b.text.length);
    switch (b.type) {
      case "action": lines += Math.ceil(len / 57) + 1; break;
      case "character": lines += 1; break;
      case "dialogue": lines += Math.ceil(len / 35) + 1; break;
      case "parenthetical": lines += Math.ceil(len / 25); break;
      case "transition": lines += 2; break;
      case "centered": lines += 2; break;
      case "section":
      case "synopsis":
      case "note":
      case "boneyard":
      case "page_break": break;
      default: lines += Math.ceil(len / 57) + 1; break;
    }
  }
  return lines;
}

export function scenePageEighths(blocks: ScriptBlock[]): number {
  return Math.max(1, Math.round((sceneLines(blocks) / 55) * 8));
}

export function pageEighths(scenes: { heading: string; blocks: ScriptBlock[] }[]): number {
  return scenes.reduce((sum, s) => sum + scenePageEighths(s.blocks), 0);
}

export const pages = (eighths: number) => {
  const whole = Math.floor(eighths / 8);
  const rest = eighths % 8;
  if (whole === 0) return `${rest}/8`;
  if (rest === 0) return `${whole}`;
  return `${whole} ${rest}/8`;
};
