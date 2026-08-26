interface StatCardProps {
  label: string;
  value: string | null;
  unavailableReason?: string;
}

export function StatCard({ label, value, unavailableReason }: StatCardProps) {
  return (
    <div className="rounded-lg border border-primary-blue/10 bg-surface p-4 shadow-sm">
      <div className="text-sm text-primary-blue/70">{label}</div>
      {value !== null ? (
        <div className="mt-1 text-2xl font-semibold text-navy tabular-nums">{value}</div>
      ) : (
        <div className="mt-1 text-sm text-primary-blue/50">{unavailableReason ?? "Not available"}</div>
      )}
    </div>
  );
}
