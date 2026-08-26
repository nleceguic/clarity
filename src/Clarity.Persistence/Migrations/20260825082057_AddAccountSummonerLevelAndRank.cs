using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountSummonerLevelAndRank : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "current_rank_division",
                schema: "ingestion",
                table: "accounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "current_rank_league_points",
                schema: "ingestion",
                table: "accounts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "current_rank_tier",
                schema: "ingestion",
                table: "accounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "summoner_level",
                schema: "ingestion",
                table: "accounts",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "current_rank_division",
                schema: "ingestion",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "current_rank_league_points",
                schema: "ingestion",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "current_rank_tier",
                schema: "ingestion",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "summoner_level",
                schema: "ingestion",
                table: "accounts");
        }
    }
}
