using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ingestion");

            migrationBuilder.EnsureSchema(
                name: "analysis");

            migrationBuilder.EnsureSchema(
                name: "champion");

            migrationBuilder.EnsureSchema(
                name: "profile");

            migrationBuilder.CreateTable(
                name: "champion_profiles",
                schema: "champion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    champion_id = table.Column<int>(type: "integer", nullable: false),
                    champion_name = table.Column<string>(type: "text", nullable: false),
                    patch_version = table.Column<string>(type: "text", nullable: false),
                    mechanical_difficulty = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    macro_complexity = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    skillshot_dependency = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    team_dependency = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    scaling_curve = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    snowball_potential = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    last_reviewed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_champion_profiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "duo_profiles",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_a_id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_b_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shared_decision_point_ids = table.Column<string>(type: "jsonb", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_duo_profiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "matches",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    riot_match_id = table.Column<string>(type: "text", nullable: false),
                    game_version = table.Column<string>(type: "text", nullable: false),
                    queue_id = table.Column<int>(type: "integer", nullable: false),
                    game_start_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_seconds = table.Column<int>(type: "integer", nullable: false),
                    raw_match_json = table.Column<string>(type: "jsonb", nullable: true),
                    raw_timeline_json = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_matches", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "players",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_players", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "root_causes",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pattern_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cause_description = table.Column<string>(type: "text", nullable: false),
                    classification = table.Column<string>(type: "text", nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_root_causes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "timelines",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_id = table.Column<Guid>(type: "uuid", nullable: false),
                    frame_interval_ms = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timelines", x => x.id);
                    table.ForeignKey(
                        name: "fk_timelines_matches_match_id",
                        column: x => x.match_id,
                        principalSchema: "ingestion",
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "accounts",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    puuid = table.Column<string>(type: "text", nullable: false),
                    riot_game_name = table.Column<string>(type: "text", nullable: false),
                    riot_tag_line = table.Column<string>(type: "text", nullable: false),
                    region = table.Column<string>(type: "text", nullable: false),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false),
                    linked_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_synced_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts", x => x.id);
                    table.ForeignKey(
                        name: "fk_accounts_players_player_id",
                        column: x => x.player_id,
                        principalSchema: "ingestion",
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "player_profiles",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    win_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    average_kda = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    average_cs_per_minute = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    average_gold_per_minute = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                    average_xp_per_minute = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                    aggression_score = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    risk_tolerance = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    last_updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_player_profiles", x => x.id);
                    table.ForeignKey(
                        name: "fk_player_profiles_players_player_id",
                        column: x => x.player_id,
                        principalSchema: "ingestion",
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "game_events",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    timeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timestamp_ms = table.Column<int>(type: "integer", nullable: false),
                    event_type = table.Column<string>(type: "text", nullable: false),
                    participant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    position_x = table.Column<int>(type: "integer", nullable: true),
                    position_y = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_events_timelines_timeline_id",
                        column: x => x.timeline_id,
                        principalSchema: "ingestion",
                        principalTable: "timelines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "participants",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    puuid = table.Column<string>(type: "text", nullable: false),
                    champion_id = table.Column<int>(type: "integer", nullable: false),
                    team_id = table.Column<int>(type: "integer", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    win = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participants", x => x.id);
                    table.ForeignKey(
                        name: "fk_participants_accounts_account_id",
                        column: x => x.account_id,
                        principalSchema: "ingestion",
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_participants_matches_match_id",
                        column: x => x.match_id,
                        principalSchema: "ingestion",
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "champion_recommendations",
                schema: "champion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    champion_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bucket = table.Column<string>(type: "text", nullable: false),
                    fit_score = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    meta_strength_score = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false),
                    generated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_champion_recommendations", x => x.id);
                    table.ForeignKey(
                        name: "fk_champion_recommendations_champion_profiles_champion_profile",
                        column: x => x.champion_profile_id,
                        principalSchema: "champion",
                        principalTable: "champion_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_champion_recommendations_player_profiles_player_profile_id",
                        column: x => x.player_profile_id,
                        principalSchema: "profile",
                        principalTable: "player_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "decision_points",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timestamp_ms = table.Column<int>(type: "integer", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    observable_score = table.Column<decimal>(type: "numeric(4,3)", nullable: false),
                    true_state_score = table.Column<decimal>(type: "numeric(4,3)", nullable: false),
                    quality = table.Column<string>(type: "text", nullable: false),
                    quality_confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decision_points", x => x.id);
                    table.ForeignKey(
                        name: "fk_decision_points_participants_participant_id",
                        column: x => x.participant_id,
                        principalSchema: "ingestion",
                        principalTable: "participants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "game_states",
                schema: "ingestion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    timeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timestamp_ms = table.Column<int>(type: "integer", nullable: false),
                    gold = table.Column<int>(type: "integer", nullable: false),
                    xp = table.Column<int>(type: "integer", nullable: false),
                    cs = table.Column<int>(type: "integer", nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    position_x = table.Column<int>(type: "integer", nullable: true),
                    position_y = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_states", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_states_participants_participant_id",
                        column: x => x.participant_id,
                        principalSchema: "ingestion",
                        principalTable: "participants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_game_states_timelines_timeline_id",
                        column: x => x.timeline_id,
                        principalSchema: "ingestion",
                        principalTable: "timelines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "player_knowledge_states",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timestamp_ms = table.Column<int>(type: "integer", nullable: false),
                    subject = table.Column<string>(type: "text", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    value_json = table.Column<string>(type: "jsonb", nullable: true),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_player_knowledge_states", x => x.id);
                    table.ForeignKey(
                        name: "fk_player_knowledge_states_participants_participant_id",
                        column: x => x.participant_id,
                        principalSchema: "ingestion",
                        principalTable: "participants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "alternatives",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_point_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    counterfactual_value = table.Column<decimal>(type: "numeric(6,3)", nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alternatives", x => x.id);
                    table.ForeignKey(
                        name: "fk_alternatives_decision_points_decision_point_id",
                        column: x => x.decision_point_id,
                        principalSchema: "analysis",
                        principalTable: "decision_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "decisions",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_point_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action_description = table.Column<string>(type: "text", nullable: false),
                    action_timestamp_ms = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_decisions_decision_points_decision_point_id",
                        column: x => x.decision_point_id,
                        principalSchema: "analysis",
                        principalTable: "decision_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "errors",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_point_id = table.Column<Guid>(type: "uuid", nullable: false),
                    taxonomy_code = table.Column<string>(type: "text", nullable: false),
                    severity = table.Column<string>(type: "text", nullable: false),
                    evidence_json = table.Column<string>(type: "jsonb", nullable: false),
                    probable_cause = table.Column<string>(type: "text", nullable: true),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_errors", x => x.id);
                    table.ForeignKey(
                        name: "fk_errors_decision_points_decision_point_id",
                        column: x => x.decision_point_id,
                        principalSchema: "analysis",
                        principalTable: "decision_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "insights",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_id = table.Column<Guid>(type: "uuid", nullable: false),
                    participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_point_id = table.Column<Guid>(type: "uuid", nullable: true),
                    summary = table.Column<string>(type: "text", nullable: false),
                    classification = table.Column<string>(type: "text", nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_insights", x => x.id);
                    table.ForeignKey(
                        name: "fk_insights_decision_points_decision_point_id",
                        column: x => x.decision_point_id,
                        principalSchema: "analysis",
                        principalTable: "decision_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_insights_matches_match_id",
                        column: x => x.match_id,
                        principalSchema: "ingestion",
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_insights_participants_participant_id",
                        column: x => x.participant_id,
                        principalSchema: "ingestion",
                        principalTable: "participants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "strengths",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_point_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    evidence_json = table.Column<string>(type: "jsonb", nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_strengths", x => x.id);
                    table.ForeignKey(
                        name: "fk_strengths_decision_points_decision_point_id",
                        column: x => x.decision_point_id,
                        principalSchema: "analysis",
                        principalTable: "decision_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "patterns",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    taxonomy_code = table.Column<string>(type: "text", nullable: false),
                    occurrences = table.Column<int>(type: "integer", nullable: false),
                    games_affected = table.Column<int>(type: "integer", nullable: false),
                    games_sampled = table.Column<int>(type: "integer", nullable: false),
                    trend = table.Column<string>(type: "text", nullable: false),
                    impact = table.Column<decimal>(type: "numeric(6,3)", nullable: false),
                    root_cause_id = table.Column<Guid>(type: "uuid", nullable: true),
                    prevention_rule_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_patterns", x => x.id);
                    table.ForeignKey(
                        name: "fk_patterns_player_profiles_player_profile_id",
                        column: x => x.player_profile_id,
                        principalSchema: "profile",
                        principalTable: "player_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_patterns_root_causes_root_cause_id",
                        column: x => x.root_cause_id,
                        principalSchema: "profile",
                        principalTable: "root_causes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "prevention_rules",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pattern_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    retired_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    active_training_goal_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prevention_rules", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "training_goals",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    prevention_rule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    description = table.Column<string>(type: "text", nullable: false),
                    target_metric_description = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_achieved = table.Column<bool>(type: "boolean", nullable: false),
                    achieved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_goals", x => x.id);
                    table.ForeignKey(
                        name: "fk_training_goals_players_player_id",
                        column: x => x.player_id,
                        principalSchema: "ingestion",
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_training_goals_prevention_rules_prevention_rule_id",
                        column: x => x.prevention_rule_id,
                        principalSchema: "profile",
                        principalTable: "prevention_rules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_accounts_player_id",
                schema: "ingestion",
                table: "accounts",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_accounts_puuid",
                schema: "ingestion",
                table: "accounts",
                column: "puuid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_alternatives_decision_point_id",
                schema: "analysis",
                table: "alternatives",
                column: "decision_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_champion_profiles_champion_id_patch_version",
                schema: "champion",
                table: "champion_profiles",
                columns: new[] { "champion_id", "patch_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_champion_recommendations_champion_profile_id",
                schema: "champion",
                table: "champion_recommendations",
                column: "champion_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_champion_recommendations_player_profile_id",
                schema: "champion",
                table: "champion_recommendations",
                column: "player_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_decision_points_participant_id_timestamp_ms",
                schema: "analysis",
                table: "decision_points",
                columns: new[] { "participant_id", "timestamp_ms" });

            migrationBuilder.CreateIndex(
                name: "ix_decisions_decision_point_id",
                schema: "analysis",
                table: "decisions",
                column: "decision_point_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_duo_profiles_player_a_id_player_b_id",
                schema: "profile",
                table: "duo_profiles",
                columns: new[] { "player_a_id", "player_b_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_errors_decision_point_id",
                schema: "analysis",
                table: "errors",
                column: "decision_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_errors_taxonomy_code",
                schema: "analysis",
                table: "errors",
                column: "taxonomy_code");

            migrationBuilder.CreateIndex(
                name: "ix_game_events_timeline_id_timestamp_ms",
                schema: "ingestion",
                table: "game_events",
                columns: new[] { "timeline_id", "timestamp_ms" });

            migrationBuilder.CreateIndex(
                name: "ix_game_states_participant_id_timestamp_ms",
                schema: "ingestion",
                table: "game_states",
                columns: new[] { "participant_id", "timestamp_ms" });

            migrationBuilder.CreateIndex(
                name: "ix_game_states_timeline_id",
                schema: "ingestion",
                table: "game_states",
                column: "timeline_id");

            migrationBuilder.CreateIndex(
                name: "ix_insights_decision_point_id",
                schema: "analysis",
                table: "insights",
                column: "decision_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_insights_match_id",
                schema: "analysis",
                table: "insights",
                column: "match_id");

            migrationBuilder.CreateIndex(
                name: "ix_insights_participant_id",
                schema: "analysis",
                table: "insights",
                column: "participant_id");

            migrationBuilder.CreateIndex(
                name: "ix_matches_riot_match_id",
                schema: "ingestion",
                table: "matches",
                column: "riot_match_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_matches_start",
                schema: "ingestion",
                table: "matches",
                column: "game_start_utc");

            migrationBuilder.CreateIndex(
                name: "ix_participants_account_id",
                schema: "ingestion",
                table: "participants",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_participants_match_id_puuid",
                schema: "ingestion",
                table: "participants",
                columns: new[] { "match_id", "puuid" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_patterns_player_profile_id",
                schema: "profile",
                table: "patterns",
                column: "player_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_patterns_prevention_rule_id",
                schema: "profile",
                table: "patterns",
                column: "prevention_rule_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_patterns_root_cause_id",
                schema: "profile",
                table: "patterns",
                column: "root_cause_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_patterns_taxonomy_code",
                schema: "profile",
                table: "patterns",
                column: "taxonomy_code");

            migrationBuilder.CreateIndex(
                name: "ix_pks_participant_time",
                schema: "analysis",
                table: "player_knowledge_states",
                columns: new[] { "participant_id", "timestamp_ms" });

            migrationBuilder.CreateIndex(
                name: "ix_player_profiles_player_id",
                schema: "profile",
                table: "player_profiles",
                column: "player_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prevention_rules_active_training_goal_id",
                schema: "profile",
                table: "prevention_rules",
                column: "active_training_goal_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prevention_rules_pattern_id",
                schema: "profile",
                table: "prevention_rules",
                column: "pattern_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_root_causes_pattern_id",
                schema: "profile",
                table: "root_causes",
                column: "pattern_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_strengths_decision_point_id",
                schema: "analysis",
                table: "strengths",
                column: "decision_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_timelines_match_id",
                schema: "ingestion",
                table: "timelines",
                column: "match_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_training_goals_player_id",
                schema: "profile",
                table: "training_goals",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_training_goals_prevention_rule_id",
                schema: "profile",
                table: "training_goals",
                column: "prevention_rule_id");

            migrationBuilder.AddForeignKey(
                name: "fk_patterns_prevention_rules_prevention_rule_id",
                schema: "profile",
                table: "patterns",
                column: "prevention_rule_id",
                principalSchema: "profile",
                principalTable: "prevention_rules",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_prevention_rules_training_goals_active_training_goal_id",
                schema: "profile",
                table: "prevention_rules",
                column: "active_training_goal_id",
                principalSchema: "profile",
                principalTable: "training_goals",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_training_goals_players_player_id",
                schema: "profile",
                table: "training_goals");

            migrationBuilder.DropForeignKey(
                name: "fk_training_goals_prevention_rules_prevention_rule_id",
                schema: "profile",
                table: "training_goals");

            migrationBuilder.DropTable(
                name: "alternatives",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "champion_recommendations",
                schema: "champion");

            migrationBuilder.DropTable(
                name: "decisions",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "duo_profiles",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "errors",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "game_events",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "game_states",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "insights",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "patterns",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "player_knowledge_states",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "strengths",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "champion_profiles",
                schema: "champion");

            migrationBuilder.DropTable(
                name: "timelines",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "player_profiles",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "root_causes",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "decision_points",
                schema: "analysis");

            migrationBuilder.DropTable(
                name: "participants",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "accounts",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "matches",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "players",
                schema: "ingestion");

            migrationBuilder.DropTable(
                name: "prevention_rules",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "training_goals",
                schema: "profile");
        }
    }
}
