using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clarity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChampionProfileComboComplexityAndMetaStrength : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "combo_complexity",
                schema: "champion",
                table: "champion_profiles",
                type: "numeric(5,4)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "meta_strength",
                schema: "champion",
                table: "champion_profiles",
                type: "numeric(5,4)",
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "combo_complexity",
                schema: "champion",
                table: "champion_profiles");

            migrationBuilder.DropColumn(
                name: "meta_strength",
                schema: "champion",
                table: "champion_profiles");
        }
    }
}
