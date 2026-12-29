using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase1MatchRack : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RatingTransactions_MatchId",
                table: "RatingTransactions");

            migrationBuilder.AddColumn<int>(
                name: "BreakRule",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "HandicapSnapshotApplied",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MaxRace",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player1ActualRacks",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player1HandicapRacks",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player2ActualRacks",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Player2HandicapRacks",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RaceTo",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RulesSnapshotVersion",
                table: "Matches",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "WinByTwo",
                table: "Matches",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE Matches
                SET RaceTo = COALESCE((SELECT Race FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 0),
                    WinByTwo = COALESCE((SELECT WinByTwo FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 0),
                    MaxRace = COALESCE(
                        (SELECT MaxRace FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId),
                        (SELECT Race FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId),
                        0),
                    BreakRule = CASE
                        WHEN COALESCE((SELECT BreakRule FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 1) IN (1, 2, 3)
                        THEN COALESCE((SELECT BreakRule FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 1)
                        ELSE 1 END,
                    Player1HandicapRacks = CASE
                        WHEN COALESCE(HandicapA, 0) >= 0
                         AND COALESCE(HandicapA, 0) < COALESCE((SELECT Race FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 0)
                        THEN COALESCE(HandicapA, 0) ELSE 0 END,
                    Player2HandicapRacks = CASE
                        WHEN COALESCE(HandicapB, 0) >= 0
                         AND COALESCE(HandicapB, 0) < COALESCE((SELECT Race FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 0)
                        THEN COALESCE(HandicapB, 0) ELSE 0 END,
                    Player1ActualRacks = MAX(Player1Score - CASE
                        WHEN COALESCE(HandicapA, 0) >= 0
                         AND COALESCE(HandicapA, 0) < COALESCE((SELECT Race FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 0)
                        THEN COALESCE(HandicapA, 0) ELSE 0 END, 0),
                    Player2ActualRacks = MAX(Player2Score - CASE
                        WHEN COALESCE(HandicapB, 0) >= 0
                         AND COALESCE(HandicapB, 0) < COALESCE((SELECT Race FROM TournamentStages WHERE TournamentStages.Id = Matches.StageId), 0)
                        THEN COALESCE(HandicapB, 0) ELSE 0 END, 0),
                    RulesSnapshotVersion = 'MATCH_RULES_V1',
                    HandicapSnapshotApplied = CASE WHEN Player1Id IS NOT NULL AND Player2Id IS NOT NULL THEN 1 ELSE 0 END;
                """);

            // The recursive data conversion below intentionally supports far more
            // racks than a valid billiards match needs. Abort instead of silently
            // truncating malformed legacy aggregate scores.
            migrationBuilder.Sql(
                """
                CREATE TABLE __Phase1ScoreGuard (
                    IsValid INTEGER NOT NULL CHECK (IsValid = 1)
                );
                INSERT INTO __Phase1ScoreGuard (IsValid)
                SELECT CASE
                    WHEN EXISTS (
                        SELECT 1 FROM Matches
                        WHERE Player1ActualRacks > 1000 OR Player2ActualRacks > 1000
                    ) THEN 0 ELSE 1 END;
                DROP TABLE __Phase1ScoreGuard;
                """);

            migrationBuilder.CreateTable(
                name: "MatchRacks",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MatchId = table.Column<int>(type: "INTEGER", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    WinnerEntrantId = table.Column<int>(type: "INTEGER", nullable: false),
                    BreakerEntrantId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    IsVoided = table.Column<bool>(type: "INTEGER", nullable: false),
                    VoidedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    VoidedByUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    VoidReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchRacks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MatchRacks_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchRacks_TournamentEntrants_BreakerEntrantId",
                        column: x => x.BreakerEntrantId,
                        principalTable: "TournamentEntrants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchRacks_TournamentEntrants_WinnerEntrantId",
                        column: x => x.WinnerEntrantId,
                        principalTable: "TournamentEntrants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RatingTransactions_MatchId_AthleteId",
                table: "RatingTransactions",
                columns: new[] { "MatchId", "AthleteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchRacks_BreakerEntrantId",
                table: "MatchRacks",
                column: "BreakerEntrantId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRacks_MatchId_Sequence",
                table: "MatchRacks",
                columns: new[] { "MatchId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchRacks_WinnerEntrantId",
                table: "MatchRacks",
                column: "WinnerEntrantId");

            // Existing aggregate scores cannot recover the historical rack order.
            // Preserve their actual rack counts as explicitly synthetic rack records.
            migrationBuilder.Sql(
                """
                WITH RECURSIVE sequence(value) AS (
                    VALUES(1)
                    UNION ALL
                    SELECT value + 1 FROM sequence WHERE value < 1000
                )
                INSERT INTO MatchRacks
                    (MatchId, Sequence, WinnerEntrantId, BreakerEntrantId, CreatedAtUtc, CreatedByUserId, IsVoided)
                SELECT Matches.Id, sequence.value, Matches.Player1Id, NULL,
                       COALESCE(Matches.CompletedAtUtc, CURRENT_TIMESTAMP), 'migration', 0
                FROM Matches
                JOIN sequence ON sequence.value <= Matches.Player1ActualRacks
                WHERE Matches.Player1Id IS NOT NULL;

                WITH RECURSIVE sequence(value) AS (
                    VALUES(1)
                    UNION ALL
                    SELECT value + 1 FROM sequence WHERE value < 1000
                )
                INSERT INTO MatchRacks
                    (MatchId, Sequence, WinnerEntrantId, BreakerEntrantId, CreatedAtUtc, CreatedByUserId, IsVoided)
                SELECT Matches.Id, Matches.Player1ActualRacks + sequence.value, Matches.Player2Id, NULL,
                       COALESCE(Matches.CompletedAtUtc, CURRENT_TIMESTAMP), 'migration', 0
                FROM Matches
                JOIN sequence ON sequence.value <= Matches.Player2ActualRacks
                WHERE Matches.Player2Id IS NOT NULL;
                """);

            // Keep the legacy columns physically present for now. SQLite rebuilds the
            // whole Matches table when a column is dropped and must temporarily disable
            // foreign keys outside the migration transaction. The application model no
            // longer maps these columns, so retaining them makes the production upgrade
            // atomic without keeping the legacy score model alive in application code.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MatchRacks");

            migrationBuilder.DropIndex(
                name: "IX_RatingTransactions_MatchId_AthleteId",
                table: "RatingTransactions");

            migrationBuilder.Sql(
                """
                UPDATE Matches
                SET HandicapA = Player1HandicapRacks,
                    HandicapB = Player2HandicapRacks,
                    Player1Handicap = RaceTo,
                    Player2Handicap = RaceTo;
                """);

            migrationBuilder.DropColumn(
                name: "BreakRule",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "HandicapSnapshotApplied",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "MaxRace",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player1ActualRacks",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player1HandicapRacks",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player2ActualRacks",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "Player2HandicapRacks",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "RaceTo",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "RulesSnapshotVersion",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "WinByTwo",
                table: "Matches");

            migrationBuilder.CreateIndex(
                name: "IX_RatingTransactions_MatchId",
                table: "RatingTransactions",
                column: "MatchId");
        }
    }
}
