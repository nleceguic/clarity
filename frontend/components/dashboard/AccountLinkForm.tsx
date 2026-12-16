"use client";

import { useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";

// MVP supports exactly one region server-side (AccountLinkingService.SupportedRegion) — no point
// offering a picker for regions that would just 400.
const SUPPORTED_REGION = "euw1";

interface AccountLinkFormProps {
  /** Called with the sync run linking started, or null if none could be started. */
  onLinked: (analysisRunId: string | null) => void;
}

export function AccountLinkForm({ onLinked }: AccountLinkFormProps) {
  const { t } = useLocale();
  const [gameName, setGameName] = useState("");
  const [tagLine, setTagLine] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const linked = await api.linkAccount({ gameName, tagLine, region: SUPPORTED_REGION });
      // Linking already queued a sync; only start one if it could not.
      let runId = linked.analysisRunId;
      if (runId === null) {
        runId = await api.ingestAccount(linked.accountId).then(
          (run) => run.runId,
          () => null, // the account is linked either way; "Sync now" can retry
        );
      }
      onLinked(runId);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t("account.linkGenericError"));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="rounded-lg border border-line bg-raised p-4">
      <h2 className="text-sm font-medium text-fg-secondary">{t("account.linkTitle")}</h2>
      <p className="mt-1 text-sm text-fg-muted">{t("account.linkSubtitle")}</p>
      <form onSubmit={handleSubmit} className="mt-3 flex flex-wrap items-end gap-3">
        <label className="text-sm">
          {t("account.riotId")}
          <div className="mt-1 flex items-center gap-1">
            <input
              className="w-40 rounded border border-line-strong bg-canvas text-fg placeholder:text-fg-muted px-3 py-2"
              placeholder={t("account.gameName")}
              value={gameName}
              onChange={(event) => setGameName(event.target.value)}
              required
            />
            <span className="text-fg-muted">#</span>
            <input
              className="w-24 rounded border border-line-strong bg-canvas text-fg placeholder:text-fg-muted px-3 py-2"
              placeholder={t("account.tag")}
              value={tagLine}
              onChange={(event) => setTagLine(event.target.value)}
              required
            />
          </div>
        </label>
        <button
          type="submit"
          disabled={submitting}
          className="rounded bg-accent px-4 py-2 text-sm font-medium text-on-accent hover:bg-accent-hover disabled:opacity-50"
        >
          {submitting ? t("account.linking") : t("account.linkButton")}
        </button>
      </form>
      {error && <p className="mt-2 text-sm text-danger">{error}</p>}
    </div>
  );
}
