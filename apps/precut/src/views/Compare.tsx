import { useState } from "react";
import { client } from "@filmos/ontology-sdk";
import { ErrorBanner, PageHeader, Select, Stat, cx, table, useAsync, useProduct } from "@filmos/design-system";
import { timecode } from "./Timeline";

export function CompareView() {
  const { pid, revision } = useProduct();
  const list = useAsync(() => client.editorialSequences(pid), [pid, revision]);
  const [a, setA] = useState("");
  const [b, setB] = useState("");
  const ida = a || list.data?.[0]?.id || "";
  const idb = b || list.data?.[1]?.id || list.data?.[0]?.id || "";
  const cmp = useAsync(() => (ida && idb && ida !== idb ? client.compareEditorial(pid, ida, idb) : Promise.resolve(null)), [pid, ida, idb, revision]);
  const c = cmp.data;
  const fps = c?.a.frameRate.fps ?? 24;
  return (
    <div>
      <PageHeader title="Compare cuts" description="Scene order and running time between two cuts. Neither cut is changed."
        actions={<>
          <Select aria-label="Cut A" className="w-56" value={ida} onChange={(e) => setA(e.target.value)}>{list.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}</Select>
          <span className="text-ink-faint">vs</span>
          <Select aria-label="Cut B" className="w-56" value={idb} onChange={(e) => setB(e.target.value)}>{list.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}</Select>
        </>} />
      <div className="space-y-6 p-6">
        <ErrorBanner error={cmp.error} />
        {ida === idb && <p className="text-[12px] text-ink-faint">Pick two different cuts.</p>}
        {c && (
          <>
            <div className="grid gap-3 sm:grid-cols-3">
              <Stat label={c.a.name} value={timecode(c.a.pictureFrames, fps)} />
              <Stat label={c.b.name} value={timecode(c.b.pictureFrames, c.b.frameRate.fps)} />
              <Stat label="Difference" value={`${c.deltaSeconds > 0 ? "+" : ""}${Math.round(c.deltaSeconds)}s`} tone={c.deltaSeconds > 0 ? "warn" : "ok"} />
            </div>
            <table className={table.wrap}>
              <thead className={table.head}><tr><th className={table.th}>Picture</th><th className={`${table.th} text-right`}>Pos A</th><th className={`${table.th} text-right`}>Pos B</th><th className={`${table.th} text-right`}>Length A</th><th className={`${table.th} text-right`}>Length B</th></tr></thead>
              <tbody>
                {c.picture.map((p, i) => {
                  const moved = p.orderA != null && p.orderB != null && p.orderA !== p.orderB;
                  return (
                    <tr key={i} className={table.row}>
                      <td className={table.td}>{p.label}{p.orderA == null && <span className="ml-2 text-[11px] text-ok">added</span>}{p.orderB == null && <span className="ml-2 text-[11px] text-danger">removed</span>}{moved && <span className="ml-2 text-[11px] text-warn">moved</span>}</td>
                      <td className={table.num}>{p.orderA != null ? p.orderA + 1 : "—"}</td>
                      <td className={cx(table.num, moved && "text-warn")}>{p.orderB != null ? p.orderB + 1 : "—"}</td>
                      <td className={table.num}>{p.framesA != null ? `${Math.round(p.framesA / fps)}s` : "—"}</td>
                      <td className={cx(table.num, p.framesA != null && p.framesB != null && p.framesA !== p.framesB && "text-warn")}>{p.framesB != null ? `${Math.round(p.framesB / fps)}s` : "—"}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </>
        )}
      </div>
    </div>
  );
}
