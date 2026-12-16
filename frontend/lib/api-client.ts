import { AuthError, clearTokens, getAccessToken, loginUrl, refreshAccessToken } from "@/lib/auth";

// ---- GET /api/v1/player/profile — Clarity.Contracts/Player/PlayerProfileResponse.cs ----
export interface PlayerProfileResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  winRate: number | null;
  averageKda: number | null;
  averageCsPerMinute: number | null;
  averageGoldPerMinute: number | null;
  averageXpPerMinute: number | null;
  aggression: number | null;
  riskTolerance: number | null;
  lastUpdatedAtUtc: string | null;
}

// ---- GET /api/v1/player/patterns — Clarity.Contracts/Player/PatternsResponse.cs ----
export type PatternTrend = "Increasing" | "Stable" | "Decreasing";
export type MetricClassification = "Deterministic" | "Estimated" | "Inferred" | "AiInterpreted" | "Unavailable";

export interface RootCauseResponse {
  causeDescription: string;
  classification: MetricClassification;
  confidence: number;
}

export interface PreventionRuleResponse {
  id: string;
  description: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface PatternResponse {
  id: string;
  taxonomyCode: string; // ErrorTaxonomyCode member, e.g. "GankError"
  occurrences: number;
  gamesAffected: number;
  gamesSampled: number;
  trend: PatternTrend;
  impact: number; // average severity weight, 0-1
  confidence: number | null; // average confidence of the occurrences; null until the pattern is recomputed
  rootCause: RootCauseResponse | null;
  preventionRule: PreventionRuleResponse | null;
}

export interface PatternsResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  gamesSampled: number | null;
  minimumRequired: number | null;
  patterns: PatternResponse[] | null;
}

// ---- GET /api/v1/player/strengths — Clarity.Contracts/Player/StrengthsResponse.cs ----
export interface StrengthPatternResponse {
  category: string;
  occurrences: number;
  gamesAffected: number;
  gamesSampled: number;
  trend: PatternTrend;
  impact: number;
  confidence: number;
}

export interface StrengthsResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  gamesSampled: number | null;
  minimumRequired: number | null;
  strengths: StrengthPatternResponse[] | null;
}

// ---- GET /api/v1/training/current, POST /api/v1/training/goals — Clarity.Contracts/Training/TrainingResponses.cs ----
export interface PatternSnapshotResponse {
  taxonomyCode: string;
  trend: PatternTrend;
  impact: number;
  confidence: number | null;
  occurrences: number;
}

export interface TrainingGoalResponse {
  id: string;
  description: string;
  targetMetricDescription: string;
  isAchieved: boolean;
  createdAtUtc: string;
  achievedAtUtc: string | null;
  currentPatternSnapshot: PatternSnapshotResponse | null;
}

export interface CreateTrainingGoalRequest {
  preventionRuleId: string;
}

// ---- GET /api/v1/matches, GET /api/v1/matches/{id} — Clarity.Contracts/Matches/MatchResponses.cs ----
export interface QualityLevelCountResponse {
  qualityLevel: DecisionQualityLevel;
  count: number;
}

export interface MatchSummaryResponse {
  matchId: string;
  riotMatchId: string;
  gameStartUtc: string;
  durationSeconds: number;
  queueId: number;
  championId: number;
  championName: string;
  role: string;
  win: boolean;
  decisionCount: number | null; // null until the match is analyzed; 0 when analysis found no decisions
  qualityDistribution: QualityLevelCountResponse[]; // only levels that occur, from Critical to Excellent
  qualityConfidence: number | null; // mean over the counted decisions; null when there are none
}

export interface MatchDetailResponse {
  matchId: string;
  riotMatchId: string;
  gameVersion: string;
  gameStartUtc: string;
  durationSeconds: number;
  queueId: number;
  participantId: string;
  championId: number;
  championName: string;
  teamId: number;
  role: string;
  win: boolean;
}

// ---- GET /api/v1/matches/{id}/timeline — Clarity.Contracts/Matches/TimelineResponse.cs ----
export interface ParticipantFrameResponse {
  timestamp: number;
  currentGold: number;
  totalGold: number;
  level: number;
  xp: number;
  minionsKilled: number;
  jungleMinionsKilled: number;
}

export interface ParticipantFrameSeriesResponse {
  participantId: number;
  championId: number;
  championName: string;
  teamId: number;
  teamPosition: string;
  frames: ParticipantFrameResponse[];
}

/** Details' keys/shape vary per `type` (Clarity.Analysis.GameState.Models.Events subtypes) — see
 * MatchTimeline.tsx's TIMELINE_EVENT_LABELS for the handful of `type` values this UI renders. */
export interface TimelineEventResponse {
  timestamp: number;
  type: string;
  details: Record<string, unknown>;
}

export interface TimelineResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  engineVersion: string | null;
  participantFrameSeries: ParticipantFrameSeriesResponse[] | null;
  events: TimelineEventResponse[] | null;
}

// ---- GET /api/v1/matches/{id}/decisions — Clarity.Contracts/Matches/DecisionPointResponse.cs ----
export type DecisionQualityLevel = "Critical" | "Bad" | "Questionable" | "Neutral" | "Good" | "Excellent";
export type ErrorSeverity = "High" | "Medium" | "Low";

export interface ActionResponse {
  description: string;
  timestampMs: number;
}

export interface AlternativeResponse {
  description: string;
  counterfactualValue: number;
  confidence: number;
}

export interface DecisionErrorResponse {
  taxonomyCode: string; // ErrorTaxonomyCode member, e.g. "GankError"
  severity: ErrorSeverity;
  probableCause: string | null;
  confidence: number;
}

export interface DecisionStrengthResponse {
  category: string;
  confidence: number;
}

// Clarity.Contracts/Matches/KnowledgeSnapshotResponse.cs — what the player could know at the decision's timestamp.
export type KnowledgeState = "Observed" | "LastKnown" | "Inferred" | "Unknown";
export type InformationSource = "Vision" | "Event" | "Teammate" | "Self" | "Inference";
// RIVER only in rows from knowledge engine 1.0.0, where it meant the mid diagonal.
export type MapRegion = "BASE" | "MID_LANE" | "TOP_LANE" | "BOTTOM_LANE" | "RIVER";

export interface EnemyJunglerKnowledgeResponse {
  observationId: string | null; // null only when no enemy jungler was identified (state is then "Unknown")
  state: KnowledgeState;
  source: InformationSource | null;
  confidence: number | null;
  lastSeenTimestampMs: number | null;
  lastSeenRegion: MapRegion | null;
  secondsSinceLastSeen: number | null;
}

export interface SummonerSpellKnowledgeResponse {
  observationId: string;
  spell: string; // e.g. "Flash"
  state: KnowledgeState;
  source: InformationSource;
  confidence: number;
  secondsUntilReady: number | null; // null whenever state is "Unknown"
}

export interface KnowledgeObservationResponse {
  id: string;
  subject: string; // e.g. "ENEMY_JUNGLER_POSITION", "ENEMY_WARD_NEARBY", "ENEMY_JUNGLER_FLASH"
  state: KnowledgeState;
  source: InformationSource;
  confidence: number;
}

export type KnowledgeUnavailableReason = "NoKnowledgeStatesPersisted";

// isAvailable=false means nothing was computed for that instant — distinct from a subject being "Unknown".
export interface KnowledgeSnapshotResponse {
  timestampMs: number;
  isAvailable: boolean;
  unavailableReason: KnowledgeUnavailableReason | null;
  enemyJungler: EnemyJunglerKnowledgeResponse | null;
  enemySummonerSpells: SummonerSpellKnowledgeResponse[];
  observations: KnowledgeObservationResponse[];
}

export interface DecisionPointResponse {
  id: string;
  timestampMs: number;
  type: string; // DecisionPointType member, e.g. "Gank"
  observableScore: number;
  observableScoreConfidence: number;
  trueStateScore: number;
  trueStateScoreConfidence: number;
  qualityLevel: DecisionQualityLevel;
  qualityConfidence: number;
  action: ActionResponse | null;
  alternatives: AlternativeResponse[];
  errors: DecisionErrorResponse[];
  strengths: DecisionStrengthResponse[];
  knowledgeSnapshot: KnowledgeSnapshotResponse;
}

// ---- GET /api/v1/matches/{id}/insights — Clarity.Contracts/Matches/InsightResponse.cs ----
export interface InsightResponse {
  id: string;
  summary: string;
  classification: MetricClassification;
  confidence: number;
  createdAtUtc: string;
}

// ---- GET /api/v1/champions/recommendations — Clarity.Contracts/Champions/ChampionRecommendationResponse.cs ----
export type ChampionFitBucket = "BestFit" | "Potential" | "Challenge" | "Avoid";

export interface ChampionRecommendationResponse {
  championId: number;
  championName: string;
  bucket: ChampionFitBucket;
  fitScore: number;
  fitScoreConfidence: number;
  metaStrengthScore: number;
  metaStrengthScoreConfidence: number;
  reason: string;
  generatedAtUtc: string;
}

// ---- GET/POST /api/v1/accounts — Clarity.Contracts/Accounts/*.cs ----
export interface CurrentRankResponse {
  tier: string;
  division: string;
  leaguePoints: number;
}

export interface AccountSummaryResponse {
  accountId: string;
  riotGameName: string;
  riotTagLine: string;
  region: string;
  summonerLevel: number;
  currentRank: CurrentRankResponse | null;
}

export interface LinkAccountRequest {
  gameName: string;
  tagLine: string;
  region: string;
}

export interface LinkAccountResponse {
  accountId: string;
  puuid: string;
  summonerLevel: number;
  currentRank: CurrentRankResponse | null;
  /** The sync linking started (or the account's already active one). Null only if it could not be queued. */
  analysisRunId: string | null;
}

// ---- POST /api/v1/accounts/{id}/ingest (202), POST /api/v1/analysis/run (202), GET /api/v1/analysis/{id} — Clarity.Contracts/Analysis/AnalysisRunResponse.cs ----
export type AnalysisRunKind = "Sync" | "Recompute";
export type AnalysisRunStatus = "Queued" | "Fetching" | "Analyzing" | "Completed" | "PartiallyCompleted" | "Failed";
export type AnalysisRunStep =
  | "FetchingMatchList"
  | "FetchingMatches"
  | "AnalyzingMatches"
  | "ComputingProfile"
  | "ComputingPatterns"
  | "ComputingChampionRecommendations";
export type AnalysisRunFailureStage = "FetchMatch" | "AnalyzeMatch" | "Profile" | "Patterns" | "ChampionRecommendations";
export type AnalysisRunErrorCode =
  | "RiotApiUnavailable"
  | "RiotApiKeyRejected"
  | "RiotDataUnreadable"
  | "AccountNotFound"
  | "AllMatchesFailed"
  | "Interrupted"
  | "EnqueueFailed"
  | "Internal";

export interface AnalysisRunFailureResponse {
  stage: AnalysisRunFailureStage;
  riotMatchId: string | null; // null for the player-level stages
}

/** Queued, Fetching and Analyzing are active; poll until the status is one of the other three. */
export interface AnalysisRunResponse {
  runId: string;
  accountId: string | null; // null for Recompute runs
  kind: AnalysisRunKind;
  status: AnalysisRunStatus;
  currentStep: AnalysisRunStep | null;
  matchesTotal: number | null; // match ids Riot returned; null until known and for Recompute runs
  matchesFetched: number;
  matchesSkipped: number;
  matchesToAnalyze: number | null; // null until analysis starts
  matchesAnalyzed: number;
  matchesFailed: number;
  failures: AnalysisRunFailureResponse[];
  errorCode: AnalysisRunErrorCode | null; // set only when status is "Failed"
  errorSummary: string | null; // localized by the API (X-Locale) when Failed or PartiallyCompleted
  createdAtUtc: string;
  startedAtUtc: string | null;
  updatedAtUtc: string;
  completedAtUtc: string | null;
}

/** Thrown by `apiFetch` for any non-2xx response so callers/SWR can distinguish "no data" from "request failed". */
export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

/** Plain module, not a component — reads the same localStorage key LocaleContext writes to, rather than requiring every apiFetch call site to thread a locale through. */
function currentLocale(): string {
  try {
    const stored = window.localStorage.getItem("clarity.locale");
    return stored === "es" ? "es" : "en";
  } catch {
    return "en";
  }
}

async function doFetch(path: string, init: RequestInit | undefined, accessToken: string | null): Promise<Response> {
  return fetch(path, {
    ...init,
    headers: {
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      "X-Locale": currentLocale(),
      ...init?.headers,
    },
  });
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  let accessToken = getAccessToken();
  let response = await doFetch(path, init, accessToken);

  if (response.status === 401) {
    try {
      accessToken = await refreshAccessToken();
    } catch (error) {
      if (error instanceof AuthError) throw new ApiError(503, `${init?.method ?? "GET"} ${path}: session refresh unavailable`);
      throw error;
    }
    if (accessToken) {
      response = await doFetch(path, init, accessToken);
    }
  }

  if (!response.ok) {
    if (response.status === 401) {
      clearTokens();
      if (typeof window !== "undefined") {
        // Plain lib module, not a component — no useRouter() available here, and a hard
        // navigation is actually desired to clear all in-memory app state after auth failure.
        window.location.assign(loginUrl(window.location.pathname + window.location.search));
      }
    }
    const body = await response.clone().json().catch(() => null);
    const backendMessage = body && typeof body === "object" && "message" in body ? String((body as { message: unknown }).message) : null;
    throw new ApiError(response.status, backendMessage ?? `${init?.method ?? "GET"} ${path} failed with ${response.status}`);
  }

  if (response.status === 204) {
    return undefined as T;
  }
  return (await response.json()) as T;
}

export const api = {
  getPlayerProfile: () => apiFetch<PlayerProfileResponse>("/api/v1/player/profile"),
  setPreferredLocale: (locale: "en" | "es") =>
    apiFetch<void>("/api/v1/player/locale", { method: "PUT", body: JSON.stringify({ locale }) }),
  getPatterns: () => apiFetch<PatternsResponse>("/api/v1/player/patterns"),
  getStrengths: () => apiFetch<StrengthsResponse>("/api/v1/player/strengths"),
  getTrainingCurrent: () => apiFetch<TrainingGoalResponse[]>("/api/v1/training/current"),
  createTrainingGoal: (request: CreateTrainingGoalRequest) =>
    apiFetch<TrainingGoalResponse>("/api/v1/training/goals", { method: "POST", body: JSON.stringify(request) }),
  getMatches: () => apiFetch<MatchSummaryResponse[]>("/api/v1/matches"),
  getMatch: (id: string) => apiFetch<MatchDetailResponse>(`/api/v1/matches/${id}`),
  getTimeline: (id: string) => apiFetch<TimelineResponse>(`/api/v1/matches/${id}/timeline`),
  getDecisions: (id: string) => apiFetch<DecisionPointResponse[]>(`/api/v1/matches/${id}/decisions`),
  getInsights: (id: string) => apiFetch<InsightResponse[]>(`/api/v1/matches/${id}/insights`),
  getChampionRecommendations: () => apiFetch<ChampionRecommendationResponse[]>("/api/v1/champions/recommendations"),
  getAccounts: () => apiFetch<AccountSummaryResponse[]>("/api/v1/accounts"),
  linkAccount: (request: LinkAccountRequest) =>
    apiFetch<LinkAccountResponse>("/api/v1/accounts/link", { method: "POST", body: JSON.stringify(request) }),
  /** Returns 202 at once with the account's new or already active sync run; poll it with getAnalysisRun. */
  ingestAccount: (accountId: string) =>
    apiFetch<AnalysisRunResponse>(`/api/v1/accounts/${accountId}/ingest`, { method: "POST" }),
  getAnalysisRun: (runId: string) => apiFetch<AnalysisRunResponse>(`/api/v1/analysis/${runId}`),
};
