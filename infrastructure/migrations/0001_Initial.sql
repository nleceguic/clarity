CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_history PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'ingestion') THEN
            CREATE SCHEMA ingestion;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'analysis') THEN
            CREATE SCHEMA analysis;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'champion') THEN
            CREATE SCHEMA champion;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'profile') THEN
            CREATE SCHEMA profile;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE champion.champion_profiles (
        id uuid NOT NULL,
        champion_id integer NOT NULL,
        champion_name text NOT NULL,
        patch_version text NOT NULL,
        mechanical_difficulty numeric(5,4) NOT NULL,
        macro_complexity numeric(5,4) NOT NULL,
        skillshot_dependency numeric(5,4) NOT NULL,
        team_dependency numeric(5,4) NOT NULL,
        scaling_curve numeric(5,4) NOT NULL,
        snowball_potential numeric(5,4) NOT NULL,
        last_reviewed_at_utc timestamp with time zone NOT NULL,
        CONSTRAINT pk_champion_profiles PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE profile.duo_profiles (
        id uuid NOT NULL,
        player_a_id uuid NOT NULL,
        player_b_id uuid NOT NULL,
        shared_decision_point_ids jsonb NOT NULL,
        created_at_utc timestamp with time zone NOT NULL,
        CONSTRAINT pk_duo_profiles PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.matches (
        id uuid NOT NULL,
        riot_match_id text NOT NULL,
        game_version text NOT NULL,
        queue_id integer NOT NULL,
        game_start_utc timestamp with time zone NOT NULL,
        duration_seconds integer NOT NULL,
        raw_match_json jsonb,
        raw_timeline_json jsonb,
        CONSTRAINT pk_matches PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.players (
        id uuid NOT NULL,
        display_name text NOT NULL,
        created_at_utc timestamp with time zone NOT NULL,
        CONSTRAINT pk_players PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE profile.root_causes (
        id uuid NOT NULL,
        pattern_id uuid NOT NULL,
        cause_description text NOT NULL,
        classification text NOT NULL,
        confidence numeric(3,2) NOT NULL,
        engine_version text NOT NULL,
        CONSTRAINT pk_root_causes PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.timelines (
        id uuid NOT NULL,
        match_id uuid NOT NULL,
        frame_interval_ms integer NOT NULL,
        CONSTRAINT pk_timelines PRIMARY KEY (id),
        CONSTRAINT fk_timelines_matches_match_id FOREIGN KEY (match_id) REFERENCES ingestion.matches (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.accounts (
        id uuid NOT NULL,
        player_id uuid NOT NULL,
        puuid text NOT NULL,
        riot_game_name text NOT NULL,
        riot_tag_line text NOT NULL,
        region text NOT NULL,
        is_verified boolean NOT NULL,
        linked_at_utc timestamp with time zone NOT NULL,
        last_synced_at_utc timestamp with time zone,
        CONSTRAINT pk_accounts PRIMARY KEY (id),
        CONSTRAINT fk_accounts_players_player_id FOREIGN KEY (player_id) REFERENCES ingestion.players (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE profile.player_profiles (
        id uuid NOT NULL,
        player_id uuid NOT NULL,
        win_rate numeric(5,4) NOT NULL,
        average_kda numeric(6,2) NOT NULL,
        average_cs_per_minute numeric(6,2) NOT NULL,
        average_gold_per_minute numeric(8,2) NOT NULL,
        average_xp_per_minute numeric(8,2) NOT NULL,
        aggression_score numeric(5,4) NOT NULL,
        risk_tolerance numeric(5,4) NOT NULL,
        last_updated_at_utc timestamp with time zone NOT NULL,
        CONSTRAINT pk_player_profiles PRIMARY KEY (id),
        CONSTRAINT fk_player_profiles_players_player_id FOREIGN KEY (player_id) REFERENCES ingestion.players (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.game_events (
        id uuid NOT NULL,
        timeline_id uuid NOT NULL,
        timestamp_ms integer NOT NULL,
        event_type text NOT NULL,
        participant_id uuid,
        position_x integer,
        position_y integer,
        CONSTRAINT pk_game_events PRIMARY KEY (id),
        CONSTRAINT fk_game_events_timelines_timeline_id FOREIGN KEY (timeline_id) REFERENCES ingestion.timelines (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.participants (
        id uuid NOT NULL,
        match_id uuid NOT NULL,
        account_id uuid NOT NULL,
        puuid text NOT NULL,
        champion_id integer NOT NULL,
        team_id integer NOT NULL,
        role text NOT NULL,
        win boolean NOT NULL,
        CONSTRAINT pk_participants PRIMARY KEY (id),
        CONSTRAINT fk_participants_accounts_account_id FOREIGN KEY (account_id) REFERENCES ingestion.accounts (id) ON DELETE RESTRICT,
        CONSTRAINT fk_participants_matches_match_id FOREIGN KEY (match_id) REFERENCES ingestion.matches (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE champion.champion_recommendations (
        id uuid NOT NULL,
        player_profile_id uuid NOT NULL,
        champion_profile_id uuid NOT NULL,
        bucket text NOT NULL,
        fit_score numeric(5,4) NOT NULL,
        meta_strength_score numeric(5,4) NOT NULL,
        reason text NOT NULL,
        engine_version text NOT NULL,
        generated_at_utc timestamp with time zone NOT NULL,
        CONSTRAINT pk_champion_recommendations PRIMARY KEY (id),
        CONSTRAINT fk_champion_recommendations_champion_profiles_champion_profile FOREIGN KEY (champion_profile_id) REFERENCES champion.champion_profiles (id) ON DELETE CASCADE,
        CONSTRAINT fk_champion_recommendations_player_profiles_player_profile_id FOREIGN KEY (player_profile_id) REFERENCES profile.player_profiles (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.decision_points (
        id uuid NOT NULL,
        participant_id uuid NOT NULL,
        timestamp_ms integer NOT NULL,
        type text NOT NULL,
        observable_score numeric(4,3) NOT NULL,
        true_state_score numeric(4,3) NOT NULL,
        quality text NOT NULL,
        quality_confidence numeric(3,2) NOT NULL,
        confidence numeric(3,2) NOT NULL,
        engine_version text NOT NULL,
        CONSTRAINT pk_decision_points PRIMARY KEY (id),
        CONSTRAINT fk_decision_points_participants_participant_id FOREIGN KEY (participant_id) REFERENCES ingestion.participants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE ingestion.game_states (
        id uuid NOT NULL,
        timeline_id uuid NOT NULL,
        participant_id uuid NOT NULL,
        timestamp_ms integer NOT NULL,
        gold integer NOT NULL,
        xp integer NOT NULL,
        cs integer NOT NULL,
        level integer NOT NULL,
        position_x integer,
        position_y integer,
        CONSTRAINT pk_game_states PRIMARY KEY (id),
        CONSTRAINT fk_game_states_participants_participant_id FOREIGN KEY (participant_id) REFERENCES ingestion.participants (id) ON DELETE CASCADE,
        CONSTRAINT fk_game_states_timelines_timeline_id FOREIGN KEY (timeline_id) REFERENCES ingestion.timelines (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.player_knowledge_states (
        id uuid NOT NULL,
        participant_id uuid NOT NULL,
        timestamp_ms integer NOT NULL,
        subject text NOT NULL,
        state text NOT NULL,
        value_json jsonb,
        confidence numeric(3,2) NOT NULL,
        source text NOT NULL,
        engine_version text NOT NULL,
        CONSTRAINT pk_player_knowledge_states PRIMARY KEY (id),
        CONSTRAINT fk_player_knowledge_states_participants_participant_id FOREIGN KEY (participant_id) REFERENCES ingestion.participants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.alternatives (
        id uuid NOT NULL,
        decision_point_id uuid NOT NULL,
        description text NOT NULL,
        counterfactual_value numeric(6,3) NOT NULL,
        confidence numeric(3,2) NOT NULL,
        engine_version text NOT NULL,
        CONSTRAINT pk_alternatives PRIMARY KEY (id),
        CONSTRAINT fk_alternatives_decision_points_decision_point_id FOREIGN KEY (decision_point_id) REFERENCES analysis.decision_points (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.decisions (
        id uuid NOT NULL,
        decision_point_id uuid NOT NULL,
        action_description text NOT NULL,
        action_timestamp_ms integer NOT NULL,
        CONSTRAINT pk_decisions PRIMARY KEY (id),
        CONSTRAINT fk_decisions_decision_points_decision_point_id FOREIGN KEY (decision_point_id) REFERENCES analysis.decision_points (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.errors (
        id uuid NOT NULL,
        decision_point_id uuid NOT NULL,
        taxonomy_code text NOT NULL,
        severity text NOT NULL,
        evidence_json jsonb NOT NULL,
        probable_cause text,
        confidence numeric(3,2) NOT NULL,
        engine_version text NOT NULL,
        CONSTRAINT pk_errors PRIMARY KEY (id),
        CONSTRAINT fk_errors_decision_points_decision_point_id FOREIGN KEY (decision_point_id) REFERENCES analysis.decision_points (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.insights (
        id uuid NOT NULL,
        match_id uuid NOT NULL,
        participant_id uuid NOT NULL,
        decision_point_id uuid,
        summary text NOT NULL,
        classification text NOT NULL,
        confidence numeric(3,2) NOT NULL,
        engine_version text NOT NULL,
        created_at_utc timestamp with time zone NOT NULL,
        CONSTRAINT pk_insights PRIMARY KEY (id),
        CONSTRAINT fk_insights_decision_points_decision_point_id FOREIGN KEY (decision_point_id) REFERENCES analysis.decision_points (id) ON DELETE SET NULL,
        CONSTRAINT fk_insights_matches_match_id FOREIGN KEY (match_id) REFERENCES ingestion.matches (id) ON DELETE CASCADE,
        CONSTRAINT fk_insights_participants_participant_id FOREIGN KEY (participant_id) REFERENCES ingestion.participants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE analysis.strengths (
        id uuid NOT NULL,
        decision_point_id uuid NOT NULL,
        category text NOT NULL,
        evidence_json jsonb NOT NULL,
        confidence numeric(3,2) NOT NULL,
        engine_version text NOT NULL,
        CONSTRAINT pk_strengths PRIMARY KEY (id),
        CONSTRAINT fk_strengths_decision_points_decision_point_id FOREIGN KEY (decision_point_id) REFERENCES analysis.decision_points (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE profile.patterns (
        id uuid NOT NULL,
        player_profile_id uuid NOT NULL,
        taxonomy_code text NOT NULL,
        occurrences integer NOT NULL,
        games_affected integer NOT NULL,
        games_sampled integer NOT NULL,
        trend text NOT NULL,
        impact numeric(6,3) NOT NULL,
        root_cause_id uuid,
        prevention_rule_id uuid,
        CONSTRAINT pk_patterns PRIMARY KEY (id),
        CONSTRAINT fk_patterns_player_profiles_player_profile_id FOREIGN KEY (player_profile_id) REFERENCES profile.player_profiles (id) ON DELETE CASCADE,
        CONSTRAINT fk_patterns_root_causes_root_cause_id FOREIGN KEY (root_cause_id) REFERENCES profile.root_causes (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE profile.prevention_rules (
        id uuid NOT NULL,
        pattern_id uuid NOT NULL,
        description text NOT NULL,
        is_active boolean NOT NULL,
        created_at_utc timestamp with time zone NOT NULL,
        retired_at_utc timestamp with time zone,
        active_training_goal_id uuid,
        CONSTRAINT pk_prevention_rules PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE TABLE profile.training_goals (
        id uuid NOT NULL,
        player_id uuid NOT NULL,
        prevention_rule_id uuid,
        description text NOT NULL,
        target_metric_description text NOT NULL,
        created_at_utc timestamp with time zone NOT NULL,
        is_achieved boolean NOT NULL,
        achieved_at_utc timestamp with time zone,
        CONSTRAINT pk_training_goals PRIMARY KEY (id),
        CONSTRAINT fk_training_goals_players_player_id FOREIGN KEY (player_id) REFERENCES ingestion.players (id) ON DELETE CASCADE,
        CONSTRAINT fk_training_goals_prevention_rules_prevention_rule_id FOREIGN KEY (prevention_rule_id) REFERENCES profile.prevention_rules (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_accounts_player_id ON ingestion.accounts (player_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_accounts_puuid ON ingestion.accounts (puuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_alternatives_decision_point_id ON analysis.alternatives (decision_point_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_champion_profiles_champion_id_patch_version ON champion.champion_profiles (champion_id, patch_version);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_champion_recommendations_champion_profile_id ON champion.champion_recommendations (champion_profile_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_champion_recommendations_player_profile_id ON champion.champion_recommendations (player_profile_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_decision_points_participant_id_timestamp_ms ON analysis.decision_points (participant_id, timestamp_ms);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_decisions_decision_point_id ON analysis.decisions (decision_point_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_duo_profiles_player_a_id_player_b_id ON profile.duo_profiles (player_a_id, player_b_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_errors_decision_point_id ON analysis.errors (decision_point_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_errors_taxonomy_code ON analysis.errors (taxonomy_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_game_events_timeline_id_timestamp_ms ON ingestion.game_events (timeline_id, timestamp_ms);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_game_states_participant_id_timestamp_ms ON ingestion.game_states (participant_id, timestamp_ms);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_game_states_timeline_id ON ingestion.game_states (timeline_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_insights_decision_point_id ON analysis.insights (decision_point_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_insights_match_id ON analysis.insights (match_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_insights_participant_id ON analysis.insights (participant_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_matches_riot_match_id ON ingestion.matches (riot_match_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_matches_start ON ingestion.matches (game_start_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_participants_account_id ON ingestion.participants (account_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_participants_match_id_puuid ON ingestion.participants (match_id, puuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_patterns_player_profile_id ON profile.patterns (player_profile_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_patterns_prevention_rule_id ON profile.patterns (prevention_rule_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_patterns_root_cause_id ON profile.patterns (root_cause_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_patterns_taxonomy_code ON profile.patterns (taxonomy_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_pks_participant_time ON analysis.player_knowledge_states (participant_id, timestamp_ms);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_player_profiles_player_id ON profile.player_profiles (player_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_prevention_rules_active_training_goal_id ON profile.prevention_rules (active_training_goal_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_prevention_rules_pattern_id ON profile.prevention_rules (pattern_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_root_causes_pattern_id ON profile.root_causes (pattern_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_strengths_decision_point_id ON analysis.strengths (decision_point_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE UNIQUE INDEX ix_timelines_match_id ON ingestion.timelines (match_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_training_goals_player_id ON profile.training_goals (player_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    CREATE INDEX ix_training_goals_prevention_rule_id ON profile.training_goals (prevention_rule_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    ALTER TABLE profile.patterns ADD CONSTRAINT fk_patterns_prevention_rules_prevention_rule_id FOREIGN KEY (prevention_rule_id) REFERENCES profile.prevention_rules (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    ALTER TABLE profile.prevention_rules ADD CONSTRAINT fk_prevention_rules_training_goals_active_training_goal_id FOREIGN KEY (active_training_goal_id) REFERENCES profile.training_goals (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20260823093119_Initial') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20260823093119_Initial', '9.0.19');
    END IF;
END $EF$;
COMMIT;

