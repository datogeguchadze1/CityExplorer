/** Walking time as "2 h 30 min" / "90 min" (the unit words come from the translations). */
export function formatMinutes(minutes: number, hourLabel: string, minLabel: string) {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  if (h === 0) return `${m} ${minLabel}`;
  return m === 0 ? `${h} ${hourLabel}` : `${h} ${hourLabel} ${m} ${minLabel}`;
}
