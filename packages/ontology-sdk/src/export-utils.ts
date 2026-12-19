/** Shared RFC-4180 CSV parser/serializer and client-side download helpers (spec §34 standalone outputs). */

export function downloadText(fileName: string, content: string, mime = "text/plain; charset=utf-8") {
  const blob = new Blob([content], { type: mime });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = fileName;
  a.click();
  URL.revokeObjectURL(url);
}

export function downloadJson(fileName: string, data: unknown) {
  downloadText(fileName, JSON.stringify(data, null, 2), "application/json; charset=utf-8");
}

const NUMERIC_RE = /^-?\d+(\.\d+)?$/;

export function toCsv(rows: (string | number | boolean | null | undefined)[][]): string {
  return rows
    .map((row) =>
      row
        .map((cell) => {
          let s = cell == null ? "" : String(cell);
          // Neutralize spreadsheet formulas while preserving valid negative numbers.
          if (s.length > 0 && "=+-@".includes(s[0]!) && !(s[0] === "-" && NUMERIC_RE.test(s))) {
            s = "'" + s;
          }
          return /[",\r\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
        })
        .join(","),
    )
    .join("\r\n") + "\r\n";
}

export function downloadCsv(fileName: string, rows: (string | number | boolean | null | undefined)[][]) {
  downloadText(fileName, toCsv(rows), "text/csv; charset=utf-8");
}

/** RFC-4180 CSV parser supporting quoted fields, embedded commas, escaped quotes (""), and CRLF/LF newlines. */
export function parseCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let field = "";
  let inQuotes = false;

  for (let i = 0; i < text.length; i++) {
    const ch = text[i]!;
    if (inQuotes) {
      if (ch === '"') {
        if (text[i + 1] === '"') {
          field += '"';
          i++;
        } else {
          inQuotes = false;
        }
      } else {
        field += ch;
      }
    } else if (ch === '"') {
      inQuotes = true;
    } else if (ch === ",") {
      row.push(field);
      field = "";
    } else if (ch === "\r" || ch === "\n") {
      if (ch === "\r" && text[i + 1] === "\n") i++;
      row.push(field);
      field = "";
      if (row.some((c) => c.trim().length > 0)) rows.push(row);
      row = [];
    } else {
      field += ch;
    }
  }
  row.push(field);
  if (row.some((c) => c.trim().length > 0)) rows.push(row);
  return rows;
}
