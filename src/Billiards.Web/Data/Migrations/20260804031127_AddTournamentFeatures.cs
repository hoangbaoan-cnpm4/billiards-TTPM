using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TournamentEntrants_Athletes_AthleteId",
                table: "TournamentEntrants");

            migrationBuilder.DropIndex(
                name: "IX_TournamentEntrants_AthleteId",
                table: "TournamentEntrants");

            migrationBuilder.DropIndex(
                name: "IX_TournamentEntrants_TournamentId_AthleteId",
                table: "TournamentEntrants");

            migrationBuilder.DropColumn(
                name: "AthleteId",
                table: "TournamentEntrants");

            migrationBuilder.AddColumn<int>(
                name: "BreakRule",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CycleCount",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxRace",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WinByTwo",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Format",
                table: "Tournaments",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsCheckedIn",
                table: "TournamentEntrants",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PaymentStatus",
                table: "TournamentEntrants",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TeamName",
                table: "TournamentEntrants",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Player1BreakAndRun",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player1HighRun",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player1Timeouts",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player2BreakAndRun",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player2HighRun",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player2Timeouts",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TableId",
                table: "Matches",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TableName",
                table: "Matches",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TournamentEntrantMembers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentEntrantId = table.Column<int>(type: "INTEGER", nullable: false),
                    AthleteId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentEntrantMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentEntrantMembers_Athletes_AthleteId",
                        column: x => x.AthleteId,
                        principalTable: "Athletes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TournamentEntrantMembers_TournamentEntrants_TournamentEntrantId",
                        column: x => x.TournamentEntrantId,
                        principalTable: "TournamentEntrants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TournamentPrizes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    IsSidePrize = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentPrizes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentPrizes_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TournamentSponsors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    LogoUrl = table.Column<string>(type: "TEXT", nullable: true),
                    WebsiteUrl = table.Column<string>(type: "TEXT", nullable: true),
                    Tier = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentSponsors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentSponsors_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrants_TournamentId",
                table: "TournamentEntrants",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrantMembers_AthleteId",
                table: "TournamentEntrantMembers",
                column: "AthleteId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrantMembers_TournamentEntrantId_AthleteId",
                table: "TournamentEntrantMembers",
                columns: new[] { "TournamentEntrantId", "AthleteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TournamentPrizes_TournamentId",
                table: "TournamentPrizes",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentSponsors_TournamentId",
                table: "TournamentSponsors",
                column: "TournamentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TournamentEntrantMembers");

            migrationBuilder.DropTable(
                name: "TournamentPrizes");

            migrationBuilder.DropTable(
                name: "TournamentSponsors");

            migrationBuilder.DropIndex(
                name: "IX_TournamentEntrants_TournamentId",
                table: "TournamentEntrants");

            migrationBuilder.DropColumn(
                name: "BreakRule",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "CycleCount",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "MaxRace",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "WinByTwo",
                table: "TournamentStages");

            migrationBuilder.DropColumn(
                name: "Format",
                table: "Tournaments");

            migrationBuilder.DropColumn(
                name: "IsCheckedIn",
                table: "TournamentEntrants");

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                table: "TournamentEntrants");

            migrationBuilder.DropColumn(
                name: "TeamName",
                table: "TournamentEntrants");

            migrationBuilder.DropColumn(
                name: "Player1BreakAndRun",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player1HighRun",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player1Timeouts",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player2BreakAndRun",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player2HighRun",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player2Timeouts",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "TableId",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "TableName",
                table: "Matches");

            migrationBuilder.AddColumn<Guid>(
                name: "AthleteId",
                table: "TournamentEntrants",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrants_AthleteId",
                table: "TournamentEntrants",
                column: "AthleteId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrants_TournamentId_AthleteId",
                table: "TournamentEntrants",
                columns: new[] { "TournamentId", "AthleteId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TournamentEntrants_Athletes_AthleteId",
                table: "TournamentEntrants",
                column: "AthleteId",
                principalTable: "Athletes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
