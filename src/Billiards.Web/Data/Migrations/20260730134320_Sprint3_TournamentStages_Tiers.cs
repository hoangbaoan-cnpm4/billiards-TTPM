using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Sprint3_TournamentStages_Tiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TierThresholds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tier = table.Column<int>(type: "INTEGER", nullable: false),
                    MinimumRating = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TierThresholds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TierThresholds_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TournamentEntrants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentId = table.Column<int>(type: "INTEGER", nullable: false),
                    AthleteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RatingSnapshot = table.Column<int>(type: "INTEGER", nullable: true),
                    RatedMatchCountSnapshot = table.Column<int>(type: "INTEGER", nullable: true),
                    ProposedTier = table.Column<int>(type: "INTEGER", nullable: true),
                    FinalTier = table.Column<int>(type: "INTEGER", nullable: true),
                    TierOverrideReason = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentEntrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentEntrants_Athletes_AthleteId",
                        column: x => x.AthleteId,
                        principalTable: "Athletes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TournamentEntrants_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TournamentStages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    Race = table.Column<int>(type: "INTEGER", nullable: false),
                    GroupCount = table.Column<int>(type: "INTEGER", nullable: true),
                    ParticipantsToAdvancePerGroup = table.Column<int>(type: "INTEGER", nullable: true),
                    ExpectedMatchDurationMinutes = table.Column<int>(type: "INTEGER", nullable: true),
                    UseTournamentHandicapMatrix = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentStages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentStages_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TierHandicapRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TournamentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StageId = table.Column<int>(type: "INTEGER", nullable: true),
                    StrongerTier = table.Column<int>(type: "INTEGER", nullable: false),
                    WeakerTier = table.Column<int>(type: "INTEGER", nullable: false),
                    HandicapRacks = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TierHandicapRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TierHandicapRules_TournamentStages_StageId",
                        column: x => x.StageId,
                        principalTable: "TournamentStages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TierHandicapRules_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TierHandicapRules_StageId_StrongerTier_WeakerTier",
                table: "TierHandicapRules",
                columns: new[] { "StageId", "StrongerTier", "WeakerTier" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TierHandicapRules_TournamentId",
                table: "TierHandicapRules",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_TierThresholds_TournamentId",
                table: "TierThresholds",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrants_AthleteId",
                table: "TournamentEntrants",
                column: "AthleteId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntrants_TournamentId_AthleteId",
                table: "TournamentEntrants",
                columns: new[] { "TournamentId", "AthleteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TournamentStages_TournamentId",
                table: "TournamentStages",
                column: "TournamentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TierHandicapRules");

            migrationBuilder.DropTable(
                name: "TierThresholds");

            migrationBuilder.DropTable(
                name: "TournamentEntrants");

            migrationBuilder.DropTable(
                name: "TournamentStages");
        }
    }
}
