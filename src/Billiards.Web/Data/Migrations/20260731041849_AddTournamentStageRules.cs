using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentStageRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PointsForDraw",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PointsForLoss",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PointsForWalkover",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PointsForWin",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TieBreakerRule",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PointsForDraw",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "PointsForLoss",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "PointsForWalkover",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "PointsForWin",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "TieBreakerRule",
                table: "TournamentStages");
        }
    }
}
