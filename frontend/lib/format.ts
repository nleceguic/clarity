export function formatPercent(value: number): string {
  return `${(value * 100).toFixed(0)}%`;
}

export function formatDate(iso: string, locale?: string): string {
  return new Date(iso).toLocaleDateString(locale === "es" ? "es-ES" : "en-US", { year: "numeric", month: "short", day: "numeric" });
}

export function formatMmSs(timestampMs: number): string {
  const totalSeconds = Math.floor(timestampMs / 1000);
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, "0")}`;
}
