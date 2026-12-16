-- frontend/e2e/fixtures/seed.sql
-- Direct-SQL E2E fixture (disclosed trade-off — see plan's research notes: no seeding mechanism
-- exists yet, and building one belongs to a backend phase, not this frontend-only one). Column
-- names read directly from src/Clarity.Persistence/Migrations/ClarityDbContextModelSnapshot.cs
-- and *Configuration.cs — re-verify against that file if this ever stops applying cleanly.

-- Idempotent: safe to re-run against a fresh or already-seeded database.
DELETE FROM champion."champion_recommendations" WHERE "player_profile_id" = '22222222-2222-2222-2222-222222222222';
DELETE FROM champion."champion_profiles" WHERE "champion_id" = 64;
DELETE FROM profile."training_goals" WHERE "player_id" = '11111111-1111-1111-1111-111111111111';
DELETE FROM profile."prevention_rules" WHERE "pattern_id" = '33333333-3333-3333-3333-333333333333';
DELETE FROM profile."root_causes" WHERE "pattern_id" = '33333333-3333-3333-3333-333333333333';
DELETE FROM profile."patterns" WHERE "id" = '33333333-3333-3333-3333-333333333333';
DELETE FROM profile."player_profiles" WHERE "id" = '22222222-2222-2222-2222-222222222222';
DELETE FROM analysis."insights" WHERE "match_id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM analysis."strengths" WHERE "decision_point_id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."errors" WHERE "decision_point_id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."decisions" WHERE "decision_point_id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."decision_points" WHERE "id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."reconstructed_timelines" WHERE "match_id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM ingestion."participants" WHERE "match_id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM ingestion."matches" WHERE "id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM ingestion."accounts" WHERE "player_id" = '11111111-1111-1111-1111-111111111111';
DELETE FROM ingestion."players" WHERE "id" = '11111111-1111-1111-1111-111111111111';

-- password_hash is BCrypt.Net-Next's hash of "correct-horse-battery-staple" (Phase 18) — the E2E
-- test logs in through the real UI as this player, matching the same algorithm AuthService uses.
INSERT INTO ingestion."players" ("id", "display_name", "email", "password_hash", "created_at_utc")
VALUES ('11111111-1111-1111-1111-111111111111', 'E2E Dev Player', 'e2e-dev-player@test.clarity.dev', '$2a$11$p2bEwY3.2vOnOmqzbLDVu.WLEfqqfWwDI6MEW6NDUG/XAfmTE3Tsu', now());

INSERT INTO ingestion."accounts" ("id", "player_id", "puuid", "region", "riot_game_name", "riot_tag_line", "summoner_level", "is_verified", "linked_at_utc")
VALUES ('66666666-6666-6666-6666-666666666666', '11111111-1111-1111-1111-111111111111', 'e2e-puuid-001', 'euw1', 'E2EDev', 'EUW', 250, true, now());

INSERT INTO ingestion."matches" ("id", "riot_match_id", "game_version", "game_start_utc", "duration_seconds", "queue_id")
VALUES ('44444444-4444-4444-4444-444444444444', 'EUW1_E2E00000001', '14.16.1', now() - interval '2 hours', 1800, 420);

INSERT INTO ingestion."participants" ("id", "account_id", "champion_id", "champion_name", "match_id", "puuid", "role", "team_id", "win")
VALUES ('77777777-7777-7777-7777-777777777777', '66666666-6666-6666-6666-666666666666', 64, 'Lee Sin', '44444444-4444-4444-4444-444444444444', 'e2e-puuid-001', 'Jungle', 100, false);

-- camelCase JSON, matching Clarity.Analysis.GameState.Json.GameStateJsonOptions (System.Text.Json,
-- JsonNamingPolicy.CamelCase) — see NormalizedGameEvent subtypes for the exact per-type fields.
INSERT INTO analysis."reconstructed_timelines" ("match_id", "computed_at_utc", "engine_version", "normalized_events_json", "participant_frames_json")
VALUES (
  '44444444-4444-4444-4444-444444444444',
  now(),
  '1.0.0',
  '[
    {"timestamp":300000,"type":"CHAMPION_KILL","killerId":5,"victimId":1,"assistingParticipantIds":[],"position":{"x":4500,"y":9200},"bounty":300,"killStreakLength":1},
    {"timestamp":870000,"type":"WARD_PLACED","wardType":"CONTROL_WARD","creatorId":1},
    {"timestamp":1080000,"type":"ELITE_MONSTER_KILL","killerId":1,"killerTeamId":100,"monsterType":"DRAGON","monsterSubType":"FIRE_DRAGON","position":{"x":9800,"y":4400}}
  ]'::jsonb,
  '[
    {"participantId":1,"puuid":"e2e-puuid-001","championId":64,"championName":"Lee Sin","teamId":100,"teamPosition":"JUNGLE","summoner1Id":11,"summoner2Id":4,"frames":[
      {"timestamp":0,"currentGold":500,"totalGold":500,"level":1,"xp":0,"minionsKilled":0,"jungleMinionsKilled":0},
      {"timestamp":600000,"currentGold":1450,"totalGold":1950,"level":6,"xp":2400,"minionsKilled":4,"jungleMinionsKilled":38}
    ]}
  ]'::jsonb
);

-- Decision 1: a Bad gank with a GankError, at 10:00 — matches the eval golden dataset's shape
-- (tests/Clarity.AiCoach.Evals/GoldenDataset.cs) for consistency across the codebase's fixtures.
INSERT INTO analysis."decision_points" ("id", "participant_id", "timestamp_ms", "type", "observable_score", "true_state_score", "confidence", "engine_version", "quality", "quality_confidence")
VALUES ('55555555-5555-5555-5555-555555555551', '77777777-7777-7777-7777-777777777777', 600000, 'Gank', 0.400, 0.300, 0.75, '1.0.0', 'Bad', 0.75);

INSERT INTO analysis."decisions" ("id", "decision_point_id", "action_description", "action_timestamp_ms")
VALUES ('88888888-8888-8888-8888-888888888881', '55555555-5555-5555-5555-555555555551', 'Ganked bot lane before checking wave state', 600000);

INSERT INTO analysis."errors" ("id", "decision_point_id", "taxonomy_code", "severity", "probable_cause", "confidence", "engine_version", "evidence_json")
VALUES ('99999999-9999-9999-9999-999999999991', '55555555-5555-5555-5555-555555555551', 'GankError', 'Medium', 'No wave state check before committing to the gank.', 0.75, '1.0.0', '[]'::jsonb);

-- Decision 2: a Good objective contest with a strength, at 18:00.
INSERT INTO analysis."decision_points" ("id", "participant_id", "timestamp_ms", "type", "observable_score", "true_state_score", "confidence", "engine_version", "quality", "quality_confidence")
VALUES ('55555555-5555-5555-5555-555555555552', '77777777-7777-7777-7777-777777777777', 1080000, 'ObjectiveContest', 0.850, 0.800, 0.80, '1.0.0', 'Good', 0.80);

INSERT INTO analysis."strengths" ("id", "decision_point_id", "category", "confidence", "engine_version", "evidence_json")
VALUES ('99999999-9999-9999-9999-999999999992', '55555555-5555-5555-5555-555555555552', 'ObjectiveSecuring', 0.80, '1.0.0', '[]'::jsonb);

INSERT INTO analysis."insights" ("id", "match_id", "participant_id", "decision_point_id", "summary", "classification", "confidence", "engine_version", "created_at_utc")
VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '44444444-4444-4444-4444-444444444444', '77777777-7777-7777-7777-777777777777', '55555555-5555-5555-5555-555555555551', 'Died to a gank at 14:32 after overextending post-recall.', 'Deterministic', 0.80, '1.0.0', now());

-- Player profile + one recurring pattern — deliberately under the Pattern Engine's minimum
-- sample (only 1 match), so the dashboard's real "insufficient data" state renders for real.
INSERT INTO profile."player_profiles" ("id", "player_id", "win_rate", "average_kda", "average_cs_per_minute", "average_gold_per_minute", "average_xp_per_minute", "aggression_score", "risk_tolerance", "last_updated_at_utc")
VALUES ('22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 0.4500, 2.80, 5.20, 380.50, 420.75, 0.6500, 0.7000, now());

INSERT INTO profile."patterns" ("id", "player_profile_id", "taxonomy_code", "occurrences", "games_affected", "games_sampled", "trend", "impact")
VALUES ('33333333-3333-3333-3333-333333333333', '22222222-2222-2222-2222-222222222222', 'GankError', 1, 1, 1, 'Increasing', 0.750);

INSERT INTO profile."root_causes" ("id", "pattern_id", "cause_description", "classification", "confidence", "engine_version")
VALUES ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', '33333333-3333-3333-3333-333333333333', 'Prioritizes immediate action over checking map state.', 'Deterministic', 0.75, '1.0.0');

INSERT INTO profile."prevention_rules" ("id", "pattern_id", "description", "is_active", "created_at_utc")
VALUES ('cccccccc-cccc-cccc-cccc-cccccccccccc', '33333333-3333-3333-3333-333333333333',
  E'Before ganking: 1. Check wave state 2. Check allied CC availability 3. Check enemy jungler information.\nGoal: reduce low-value ganks below 0.5/game.', false, now());

UPDATE profile."patterns" SET "root_cause_id" = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', "prevention_rule_id" = 'cccccccc-cccc-cccc-cccc-cccccccccccc'
WHERE "id" = '33333333-3333-3333-3333-333333333333';

-- One seeded ChampionRecommendation directly (real generation is a documented, out-of-scope
-- backend gap — see plan's research notes) so the BEST FIT bucket has at least one real card.
INSERT INTO champion."champion_profiles" ("id", "champion_id", "champion_name", "patch_version", "mechanical_difficulty", "macro_complexity", "skillshot_dependency", "team_dependency", "scaling_curve", "snowball_potential", "combo_complexity", "meta_strength", "last_reviewed_at_utc")
VALUES ('dddddddd-dddd-dddd-dddd-dddddddddddd', 64, 'Lee Sin', '14.16', 0.8000, 0.7000, 0.6000, 0.4000, 0.5000, 0.7000, 0.7500, 0.6000, now());

INSERT INTO champion."champion_recommendations" ("id", "player_profile_id", "champion_profile_id", "bucket", "fit_score", "meta_strength_score", "reason", "engine_version", "generated_at_utc")
VALUES ('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee', '22222222-2222-2222-2222-222222222222', 'dddddddd-dddd-dddd-dddd-dddddddddddd', 'BestFit', 0.8200, 0.6000, 'Aggressive early-game skirmishing matches your tracked style profile.', '1.0.0', now());
