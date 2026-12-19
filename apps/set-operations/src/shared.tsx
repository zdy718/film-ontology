import { client, type Stripboard } from "@filmos/ontology-sdk";
import { useAsync, useProduct } from "@filmos/design-system";

/** The schedule Set Operations follows: the locked baseline if one exists, otherwise the first schedule. */
export function useActiveSchedule(): { board: Stripboard | null; loading: boolean; error: unknown } {
  const { pid, revision } = useProduct();
  const list = useAsync(() => client.schedules(pid), [pid, revision]);
  const sid = list.data?.find((s) => s.state === "Locked")?.id ?? list.data?.[0]?.id;
  const board = useAsync(() => (sid ? client.schedule(pid, sid) : Promise.resolve(null)), [pid, sid, revision]);
  return { board: board.data ?? null, loading: list.loading || board.loading, error: list.error ?? board.error };
}

export const TAKE_TONE = { Circled: "ok", Good: "accent", NoGood: "danger", Incomplete: "warn", Wild: "neutral" } as const;
export const takeLabel = (s: string) => (s === "NoGood" ? "no good" : s.toLowerCase());
