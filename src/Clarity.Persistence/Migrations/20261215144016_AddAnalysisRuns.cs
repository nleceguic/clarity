using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalysisRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "analysis_runs",
                schema: "analysis",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    requested_match_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    current_step = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    matches_total = table.Column<int>(type: "integer", nullable: true),
                    matches_fetched = table.Column<int>(type: "integer", nullable: false),
                    matches_skipped = table.Column<int>(type: "integer", nullable: false),
                    matches_to_analyze = table.Column<int>(type: "integer", nullable: true),
                    matches_analyzed = table.Column<int>(type: "integer", nullable: false),
                    matches_failed = table.Column<int>(type: "integer", nullable: false),
                    failures = table.Column<string>(type: "jsonb", nullable: false),
                    error_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_analysis_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_analysis_runs_accounts_account_id",
                        column: x => x.account_id,
                        principalSchema: "ingestion",
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_analysis_runs_players_player_id",
                        column: x => x.player_id,
                        principalSchema: "ingestion",
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_analysis_runs_player_id",
                schema: "analysis",
                table: "analysis_runs",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ux_analysis_runs_active_account",
                schema: "analysis",
                table: "analysis_runs",
                column: "account_id",
                unique: true,
                filter: "status IN ('Queued', 'Fetching', 'Analyzing')");

            migrationBuilder.CreateIndex(
                name: "ux_analysis_runs_active_recompute_player",
                schema: "analysis",
                table: "analysis_runs",
                column: "player_id",
                unique: true,
                filter: "kind = 'Recompute' AND status IN ('Queued', 'Fetching', 'Analyzing')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analysis_runs",
                schema: "analysis");
        }
    }
}
