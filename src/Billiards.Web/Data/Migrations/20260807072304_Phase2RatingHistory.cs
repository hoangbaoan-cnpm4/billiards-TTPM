using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase2RatingHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RatingTransactions_AthleteId",
                table: "RatingTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_RatingTransactions_AthleteId_CreatedAtUtc",
                table: "RatingTransactions",
                columns: new[] { "AthleteId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RatingTransactions_AthleteId_CreatedAtUtc",
                table: "RatingTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_RatingTransactions_AthleteId",
                table: "RatingTransactions",
                column: "AthleteId");
        }
    }
}
