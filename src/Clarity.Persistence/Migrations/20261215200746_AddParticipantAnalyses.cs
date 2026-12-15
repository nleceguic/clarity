using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddParticipantAnalyses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "participant_analyses",
                schema: "analysis",
                columns: table => new
                {
                    participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_engine_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    knowledge_engine_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    analyzed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participant_analyses", x => new { x.participant_id, x.decision_engine_version, x.knowledge_engine_version });
                    table.ForeignKey(
                        name: "fk_participant_analyses_participants_participant_id",
                        column: x => x.participant_id,
                        principalSchema: "ingestion",
                        principalTable: "participants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "participant_analyses",
                schema: "analysis");
        }
    }
}
