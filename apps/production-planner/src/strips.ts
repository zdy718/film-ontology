// Stripboard colour convention: INT/DAY slate-white, EXT/DAY yellow, INT/NIGHT blue, EXT/NIGHT green.
// Uses CSS custom properties from @filmos/design-system so contrast adapts cleanly to Braun Lab, Dark, and High-Contrast themes.
export function stripColor(setting: string | null, timeOfDay: string | null): string {
  const night = /NIGHT|EVENING|DUSK/i.test(timeOfDay ?? "");
  const ext = /EXT/i.test(setting ?? "") && !/^INT\.?$/i.test(setting ?? "");
  if (ext && night) return "var(--color-strip-ext-night)";
  if (ext) return "var(--color-strip-ext-day)";
  if (night) return "var(--color-strip-int-night)";
  return "var(--color-strip-int-day)";
}

export const minutes = (m: number) => (m >= 60 ? `${Math.floor(m / 60)}h${m % 60 ? ` ${m % 60}m` : ""}` : `${m}m`);
