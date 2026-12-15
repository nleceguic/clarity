"use client";

import { useState } from "react";
import { api, ApiError, type AccountSummaryResponse } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";

interface LinkedAccountBarProps {
  account: AccountSummaryResponse;
  /** A sync for this account is still running: the button stays disabled until it ends. */
  syncInProgress: boolean;
  onSyncStarted: (analysisRunId: string) => void;
}

export function LinkedAccountBar({ account, syncInProgress, onSyncStarted }: LinkedAccountBarProps) {
  const { t } = useLocale();
  const [requesting, setRequesting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const syncing = requesting || syncInProgress;

  async function handleSync() {
    setError(null);
    setRequesting(true);
    try {
      const run = await api.ingestAccount(account.accountId);
      onSyncStarted(run.runId);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t("account.syncError"));
    } finally {
      setRequesting(false);
    }
  }

  return (
    <div className="flex items-center justify-between rounded-lg border border-primary-blue/10 bg-surface p-3 text-sm">
      <span className="text-primary-blue/70">
        {t("account.linkedAs")} <span className="font-medium text-navy">{account.riotGameName}#{account.riotTagLine}</span>
        {account.currentRank && ` — ${account.currentRank.tier} ${account.currentRank.division}`}
      </span>
      <div className="flex items-center gap-2">
        {error && <span className="text-severity-high">{error}</span>}
        <button
          type="button"
          onClick={handleSync}
          disabled={syncing}
          className="rounded bg-primary-blue px-3 py-1.5 text-white disabled:opacity-50"
        >
          {syncing ? t("account.syncing") : t("account.syncNow")}
        </button>
      </div>
    </div>
  );
}
