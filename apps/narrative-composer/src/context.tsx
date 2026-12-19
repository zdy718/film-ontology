import { createContext, useContext } from "react";
import type { Project } from "@filmos/ontology-sdk";

export interface Selection {
  id: string;
  type: string;
}

export interface ComposerState {
  pid: string;
  project: Project;
  canEdit: boolean;
  versionId: string | null;
  setVersionId: (id: string) => void;
  selection: Selection | null;
  select: (s: Selection | null) => void;
  /** Incremented after any mutation so that views refetch. */
  revision: number;
  changed: () => void;
}

export const ComposerContext = createContext<ComposerState | null>(null);

export function useComposer(): ComposerState {
  const ctx = useContext(ComposerContext);
  if (!ctx) throw new Error("ComposerContext missing");
  return ctx;
}

/** Returns true when a global single-key shortcut should be ignored because the user is typing. */
export function isTyping(e: KeyboardEvent): boolean {
  const t = e.target as HTMLElement | null;
  return !!t && (t.tagName === "INPUT" || t.tagName === "TEXTAREA" || t.tagName === "SELECT" || t.isContentEditable);
}
