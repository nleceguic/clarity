import { DEV_PLAYER_ID } from "@/lib/dev-player";

/**
 * Phase 18 replaces X-Player-Id with real JWT auth. Until then this banner keeps the
 * placeholder mechanism visible rather than letting it silently pass as "real" auth.
 */
export function DevPlayerBanner() {
  return (
    <div className="bg-accent-blue/10 px-6 py-2 text-xs text-primary-blue">
      Dev mode — acting as placeholder player <code>{DEV_PLAYER_ID}</code> (X-Player-Id header,
      no real authentication yet).
    </div>
  );
}
