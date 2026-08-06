using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSprint6Features : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HandicapA",
                table: "Matches",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HandicapB",
                table: "Matches",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RatingTransactions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AthleteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MatchId = table.Column<int>(type: "INTEGER", nullable: false),
                    RatingBefore = table.Column<int>(type: "INTEGER", nullable: false),
                    Delta = table.Column<int>(type: "INTEGER", nullable: false),
                    RatingAfter = table.Column<int>(type: "INTEGER", nullable: false),
                    RacksWon = table.Column<int>(type: "INTEGER", nullable: false),
                    OpponentRacksWon = table.Column<int>(type: "INTEGER", nullable: false),
                    KFactor = table.Column<int>(type: "INTEGER", nullable: false),
                    FormulaVersion = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RatingTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RatingTransactions_Athletes_AthleteId",
                        column: x => x.AthleteId,
                        principalTable: "Athletes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RatingTransactions_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RatingTransactions_AthleteId",
                table: "RatingTransactions",
                column: "AthleteId");

            migrationBuilder.CreateIndex(
                name: "IX_RatingTransactions_MatchId",
                table: "RatingTransactions",
                column: "MatchId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RatingTransactions");

            migrationBuilder.DropColumn(
                name: "HandicapA",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "HandicapB",
                table: "Matches");
        }
    }
}
