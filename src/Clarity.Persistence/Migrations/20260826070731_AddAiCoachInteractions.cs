using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiCoachInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_coach_interactions",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question = table.Column<string>(type: "text", nullable: false),
                    response = table.Column<string>(type: "text", nullable: false),
                    cited_insight_ids = table.Column<string>(type: "jsonb", nullable: false),
                    guardrail_fallback_used = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_coach_interactions", x => x.id);
                    table.ForeignKey(
                        name: "fk_ai_coach_interactions_players_player_id",
                        column: x => x.player_id,
                        principalSchema: "ingestion",
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_coach_interactions_created_at_utc",
                schema: "profile",
                table: "ai_coach_interactions",
                column: "created_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_ai_coach_interactions_player_id",
                schema: "profile",
                table: "ai_coach_interactions",
                column: "player_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_coach_interactions",
                schema: "profile");
        }
    }
}
