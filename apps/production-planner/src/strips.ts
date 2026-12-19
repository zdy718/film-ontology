// Stripboard colour convention: INT/DAY white, EXT/DAY yellow, INT/NIGHT blue, EXT/NIGHT green.
// Colour is never the only cue: the strip always prints setting and time of day.
export function stripColor(setting: string | null, timeOfDay: string | null): string {
  const night = /NIGHT|EVENING|DUSK/i.test(timeOfDay ?? "");
  const ext = /EXT/i.test(setting ?? "") && !/^INT\.?$/i.test(setting ?? "");
  if (ext && night) return "#3f9c6a";
  if (ext) return "#d6b740";
  if (night) return "#4b7bd1";
  return "#d9d9d9";
}

export const minutes = (m: number) => (m >= 60 ? `${Math.floor(m / 60)}h${m % 60 ? ` ${m % 60}m` : ""}` : `${m}m`);
