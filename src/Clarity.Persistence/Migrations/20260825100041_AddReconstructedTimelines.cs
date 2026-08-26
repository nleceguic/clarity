using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReconstructedTimelines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reconstructed_timelines",
                schema: "analysis",
                columns: table => new
                {
                    match_id = table.Column<Guid>(type: "uuid", nullable: false),
                    engine_version = table.Column<string>(type: "text", nullable: false),
                    participant_frames_json = table.Column<string>(type: "jsonb", nullable: false),
                    normalized_events_json = table.Column<string>(type: "jsonb", nullable: false),
                    computed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconstructed_timelines", x => x.match_id);
                    table.ForeignKey(
                        name: "fk_reconstructed_timelines_matches_match_id",
                        column: x => x.match_id,
                        principalSchema: "ingestion",
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reconstructed_timelines",
                schema: "analysis");
        }
    }
}
