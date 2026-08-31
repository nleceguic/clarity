import { getAccessToken, refreshAccessToken, clearTokens } from "@/lib/auth";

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
  impact: number;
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
export interface MatchSummaryResponse {
  matchId: string;
  riotMatchId: string;
  gameStartUtc: string;
  durationSeconds: number;
  queueId: number;
  championId: number;
  role: string;
  win: boolean;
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

async function doFetch(path: string, init: RequestInit | undefined, accessToken: string | null): Promise<Response> {
  return fetch(path, {
    ...init,
    headers: {
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      ...init?.headers,
    },
  });
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  let accessToken = getAccessToken();
  let response = await doFetch(path, init, accessToken);

  if (response.status === 401) {
    accessToken = await refreshAccessToken();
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
        // eslint-disable-next-line @next/next/no-location-assign-relative-destination
        window.location.assign("/login");
      }
    }
    throw new ApiError(response.status, `${init?.method ?? "GET"} ${path} failed with ${response.status}`);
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
};
