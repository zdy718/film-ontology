import { useState } from "react";
import { client, type ScheduleSummary, type Stripboard } from "@filmos/ontology-sdk";
import { useAsync, useProduct } from "@filmos/design-system";

/** Active schedule for Set Operations with user-selectable schedule switcher. */
export function useActiveSchedule(): {
  schedules: ScheduleSummary[];
  scheduleId: string | null;
  setScheduleId: (id: string) => void;
  board: Stripboard | null;
  loading: boolean;
  error: unknown;
} {
  const { pid, revision } = useProduct();
  const key = `filmos.set.schedule.${pid}`;
  const [chosen, setChosen] = useState<string>(() => sessionStorage.getItem(key) ?? "");
  const list = useAsync(() => client.schedules(pid), [pid, revision]);
  const schedules = list.data ?? [];
  const sid =
    (chosen && schedules.some((s) => s.id === chosen) ? chosen : null) ??
    schedules.find((s) => s.state === "Locked")?.id ??
    schedules[0]?.id ??
    null;
  const board = useAsync(() => (sid ? client.schedule(pid, sid) : Promise.resolve(null)), [pid, sid, revision]);
  const setScheduleId = (id: string) => {
    sessionStorage.setItem(key, id);
    setChosen(id);
  };
  return { schedules, scheduleId: sid, setScheduleId, board: board.data ?? null, loading: list.loading || board.loading, error: list.error ?? board.error };
}

export const TAKE_TONE = { Circled: "ok", Good: "accent", NoGood: "danger", Incomplete: "warn", Wild: "neutral" } as const;
export const takeLabel = (s: string) => (s === "NoGood" ? "no good" : s.toLowerCase());
