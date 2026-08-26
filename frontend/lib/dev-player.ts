/**
 * Placeholder for Phase 18's real JWT auth. `ClarityControllerBase` (src/Clarity.Api/Controllers)
 * accepts any GUID in X-Player-Id as the caller's identity — this is that GUID, fixed so dev/E2E
 * runs are reproducible. NOT production-safe; every call site importing this must be revisited
 * in Phase 18.
 */
export const DEV_PLAYER_ID = "11111111-1111-1111-1111-111111111111";
