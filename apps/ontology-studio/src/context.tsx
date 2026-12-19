import { createContext, useContext } from "react";
import type { Project } from "@filmos/ontology-sdk";

export interface StudioState {
  pid: string;
  project: Project;
  focus: string | null;
  revision: number;
  inspect: (id: string) => void;
  explore: (id: string) => void;
  changed: () => void;
}

export const StudioContext = createContext<StudioState | null>(null);

export function useStudio(): StudioState {
  const ctx = useContext(StudioContext);
  if (!ctx) throw new Error("StudioContext missing");
  return ctx;
}
