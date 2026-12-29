using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase3RegistrationIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AthleteId",
                table: "RegistrationRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntrantId",
                table: "RegistrationRequests",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.Sql("UPDATE \"Athletes\" SET \"GlobalRating\" = MAX(0, \"GlobalRating\"), \"RatedMatchCount\" = MAX(0, \"RatedMatchCount\");");
            migrationBuilder.Sql("UPDATE \"Tournaments\" SET \"RegistrationCloseAtUtc\" = \"RegistrationOpenAtUtc\" WHERE \"RegistrationCloseAtUtc\" < \"RegistrationOpenAtUtc\";");
            migrationBuilder.Sql("UPDATE \"Tournaments\" SET \"MaxParticipants\" = NULL WHERE \"MaxParticipants\" <= 0;");
            migrationBuilder.Sql("UPDATE \"Tournaments\" SET \"NumberOfTiers\" = 1 WHERE \"NumberOfTiers\" <= 0;");
            migrationBuilder.Sql("""
                WITH ordered AS (
                    SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "TournamentId" ORDER BY "Sequence", "Id") AS NewSequence
                    FROM "TournamentStages"
                )
                UPDATE "TournamentStages"
                SET "Sequence" = (SELECT NewSequence FROM ordered WHERE ordered."Id" = "TournamentStages"."Id");
                """);
            migrationBuilder.Sql("UPDATE \"TournamentStages\" SET \"Race\" = MAX(1, \"Race\"), \"CycleCount\" = MAX(1, \"CycleCount\");");
            migrationBuilder.Sql("UPDATE \"TournamentStages\" SET \"MaxRace\" = \"Race\" WHERE \"MaxRace\" IS NOT NULL AND \"MaxRace\" < \"Race\";");
            migrationBuilder.Sql("UPDATE \"TournamentStages\" SET \"GroupCount\" = NULL WHERE \"GroupCount\" <= 0;");
            migrationBuilder.Sql("UPDATE \"TournamentStages\" SET \"ParticipantsToAdvancePerGroup\" = NULL WHERE \"ParticipantsToAdvancePerGroup\" <= 0;");
            migrationBuilder.Sql("UPDATE \"TournamentEntrants\" SET \"RatingSnapshot\" = MAX(0, \"RatingSnapshot\") WHERE \"RatingSnapshot\" IS NOT NULL;");
            migrationBuilder.Sql("UPDATE \"TournamentEntrants\" SET \"RatedMatchCountSnapshot\" = MAX(0, \"RatedMatchCountSnapshot\") WHERE \"RatedMatchCountSnapshot\" IS NOT NULL;");
            migrationBuilder.Sql("UPDATE \"TournamentEntrants\" SET \"ProposedTier\" = NULL WHERE \"ProposedTier\" <= 0;");
            migrationBuilder.Sql("UPDATE \"TournamentEntrants\" SET \"FinalTier\" = NULL WHERE \"FinalTier\" <= 0;");
            migrationBuilder.Sql("UPDATE \"TierThresholds\" SET \"Tier\" = MAX(1, \"Tier\"), \"MinimumRating\" = MAX(0, \"MinimumRating\");");
            migrationBuilder.Sql("DELETE FROM \"TierThresholds\" WHERE \"Id\" NOT IN (SELECT MIN(\"Id\") FROM \"TierThresholds\" GROUP BY \"TournamentId\", \"Tier\");");
            migrationBuilder.Sql("DELETE FROM \"TierHandicapRules\" WHERE \"StrongerTier\" <= 0 OR \"WeakerTier\" <= 0 OR \"WeakerTier\" < \"StrongerTier\" OR \"HandicapRacks\" < 0;");
            migrationBuilder.Sql("DELETE FROM \"GroupMembers\" WHERE \"Id\" NOT IN (SELECT MIN(\"Id\") FROM \"GroupMembers\" GROUP BY \"GroupId\", \"EntrantId\");");
            migrationBuilder.Sql("UPDATE \"GroupMembers\" SET \"GamesWon\" = MAX(0, \"GamesWon\"), \"GamesLost\" = MAX(0, \"GamesLost\"), \"Rank\" = CASE WHEN \"Rank\" <= 0 THEN NULL ELSE \"Rank\" END;");
            migrationBuilder.Sql("UPDATE \"Matches\" SET \"Player1Score\" = MAX(0, \"Player1Score\"), \"Player2Score\" = MAX(0, \"Player2Score\"), \"Player1ActualRacks\" = MAX(0, \"Player1ActualRacks\"), \"Player2ActualRacks\" = MAX(0, \"Player2ActualRacks\"), \"Player1HandicapRacks\" = MAX(0, \"Player1HandicapRacks\"), \"Player2HandicapRacks\" = MAX(0, \"Player2HandicapRacks\"), \"RaceTo\" = MAX(1, \"RaceTo\"), \"Version\" = MAX(1, \"Version\");");
            migrationBuilder.Sql("UPDATE \"Matches\" SET \"MaxRace\" = \"RaceTo\" WHERE \"MaxRace\" < \"RaceTo\";");
            migrationBuilder.Sql("UPDATE \"Matches\" SET \"Player1BreakAndRun\" = MAX(0, \"Player1BreakAndRun\"), \"Player2BreakAndRun\" = MAX(0, \"Player2BreakAndRun\"), \"Player1HighRun\" = MAX(0, \"Player1HighRun\"), \"Player2HighRun\" = MAX(0, \"Player2HighRun\"), \"Player1Timeouts\" = MAX(0, \"Player1Timeouts\"), \"Player2Timeouts\" = MAX(0, \"Player2Timeouts\");");
            migrationBuilder.Sql("UPDATE \"Matches\" SET \"Player2Id\" = NULL WHERE \"Player1Id\" IS NOT NULL AND \"Player1Id\" = \"Player2Id\";");
            migrationBuilder.Sql("UPDATE \"Matches\" SET \"WinnerId\" = NULL WHERE \"WinnerId\" IS NOT NULL AND \"WinnerId\" IS NOT \"Player1Id\" AND \"WinnerId\" IS NOT \"Player2Id\";");

            // Resolve legacy approvals only through existing authoritative IDs; names are never used as keys.
            migrationBuilder.Sql("""
                UPDATE "RegistrationRequests" AS request
                SET "AthleteId" = "ExistingAthleteId",
                    "EntrantId" = (
                        SELECT entrant."Id"
                        FROM "TournamentEntrants" AS entrant
                        INNER JOIN "TournamentEntrantMembers" AS member
                            ON member."TournamentEntrantId" = entrant."Id"
                        WHERE entrant."TournamentId" = request."TournamentId"
                          AND member."AthleteId" = request."ExistingAthleteId"
                        ORDER BY entrant."Id"
                        LIMIT 1
                    ),
                    "ReviewedAtUtc" = COALESCE("ReviewedAtUtc", "CreatedAtUtc")
                WHERE "Status" = 1;
                """);
            migrationBuilder.Sql("UPDATE \"RegistrationRequests\" SET \"AthleteId\" = NULL, \"EntrantId\" = NULL WHERE \"Status\" <> 1;");
            migrationBuilder.Sql("UPDATE \"RegistrationRequests\" SET \"ReviewedAtUtc\" = COALESCE(\"ReviewedAtUtc\", \"CreatedAtUtc\") WHERE \"Status\" IN (2, 3);");

            migrationBuilder.DropForeignKey(
                name: "FK_RegistrationRequests_Athletes_ExistingAthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_TournamentStages_TournamentId",
                table: "TournamentStages");

            migrationBuilder.DropIndex(
                name: "IX_TierThresholds_TournamentId",
                table: "TierThresholds");

            migrationBuilder.DropIndex(
                name: "IX_RegistrationRequests_TournamentId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_GroupMembers_GroupId",
                table: "GroupMembers");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentStages_TournamentId_Sequence",
                table: "TournamentStages",
                columns: new[] { "TournamentId", "Sequence" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentStages_AdvanceCount",
                table: "TournamentStages",
                sql: "\"ParticipantsToAdvancePerGroup\" IS NULL OR \"ParticipantsToAdvancePerGroup\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentStages_CycleCount",
                table: "TournamentStages",
                sql: "\"CycleCount\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentStages_GroupCount",
                table: "TournamentStages",
                sql: "\"GroupCount\" IS NULL OR \"GroupCount\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentStages_MaxRace",
                table: "TournamentStages",
                sql: "\"MaxRace\" IS NULL OR \"MaxRace\" >= \"Race\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentStages_Race",
                table: "TournamentStages",
                sql: "\"Race\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentStages_Sequence",
                table: "TournamentStages",
                sql: "\"Sequence\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tournaments_MaxParticipants",
                table: "Tournaments",
                sql: "\"MaxParticipants\" IS NULL OR \"MaxParticipants\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tournaments_NumberOfTiers",
                table: "Tournaments",
                sql: "\"NumberOfTiers\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tournaments_RegistrationWindow",
                table: "Tournaments",
                sql: "\"RegistrationCloseAtUtc\" >= \"RegistrationOpenAtUtc\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentEntrants_FinalTier",
                table: "TournamentEntrants",
                sql: "\"FinalTier\" IS NULL OR \"FinalTier\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentEntrants_ProposedTier",
                table: "TournamentEntrants",
                sql: "\"ProposedTier\" IS NULL OR \"ProposedTier\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentEntrants_RatedMatchCountSnapshot",
                table: "TournamentEntrants",
                sql: "\"RatedMatchCountSnapshot\" IS NULL OR \"RatedMatchCountSnapshot\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TournamentEntrants_RatingSnapshot",
                table: "TournamentEntrants",
                sql: "\"RatingSnapshot\" IS NULL OR \"RatingSnapshot\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_TierThresholds_TournamentId_Tier",
                table: "TierThresholds",
                columns: new[] { "TournamentId", "Tier" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TierThresholds_MinimumRating",
                table: "TierThresholds",
                sql: "\"MinimumRating\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TierThresholds_Tier",
                table: "TierThresholds",
                sql: "\"Tier\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TierHandicapRules_Handicap",
                table: "TierHandicapRules",
                sql: "\"HandicapRacks\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TierHandicapRules_Tiers",
                table: "TierHandicapRules",
                sql: "\"StrongerTier\" > 0 AND \"WeakerTier\" > 0 AND \"StrongerTier\" <= \"WeakerTier\"");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequests_AthleteId",
                table: "RegistrationRequests",
                column: "AthleteId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequests_EntrantId",
                table: "RegistrationRequests",
                column: "EntrantId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequests_TournamentId_AthleteId",
                table: "RegistrationRequests",
                columns: new[] { "TournamentId", "AthleteId" },
                unique: true,
                filter: "\"AthleteId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequests_TournamentId_ExistingAthleteId",
                table: "RegistrationRequests",
                columns: new[] { "TournamentId", "ExistingAthleteId" },
                unique: true,
                filter: "\"ExistingAthleteId\" IS NOT NULL AND \"Status\" IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RegistrationRequests_Resolution",
                table: "RegistrationRequests",
                sql: "(\"Status\" = 0 AND \"AthleteId\" IS NULL AND \"EntrantId\" IS NULL) OR (\"Status\" = 1 AND \"AthleteId\" IS NOT NULL AND \"EntrantId\" IS NOT NULL AND \"ReviewedAtUtc\" IS NOT NULL) OR (\"Status\" IN (2, 3) AND \"AthleteId\" IS NULL AND \"EntrantId\" IS NULL AND \"ReviewedAtUtc\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_ActualRacks",
                table: "Matches",
                sql: "\"Player1ActualRacks\" >= 0 AND \"Player2ActualRacks\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_DistinctPlayers",
                table: "Matches",
                sql: "\"Player1Id\" IS NULL OR \"Player2Id\" IS NULL OR \"Player1Id\" <> \"Player2Id\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_HandicapRacks",
                table: "Matches",
                sql: "\"Player1HandicapRacks\" >= 0 AND \"Player2HandicapRacks\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_Race",
                table: "Matches",
                sql: "\"RaceTo\" > 0 AND \"MaxRace\" >= \"RaceTo\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_Scores",
                table: "Matches",
                sql: "\"Player1Score\" >= 0 AND \"Player2Score\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_Stats",
                table: "Matches",
                sql: "\"Player1BreakAndRun\" >= 0 AND \"Player2BreakAndRun\" >= 0 AND \"Player1HighRun\" >= 0 AND \"Player2HighRun\" >= 0 AND \"Player1Timeouts\" >= 0 AND \"Player2Timeouts\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_Version",
                table: "Matches",
                sql: "\"Version\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Matches_WinnerIsPlayer",
                table: "Matches",
                sql: "\"WinnerId\" IS NULL OR \"WinnerId\" = \"Player1Id\" OR \"WinnerId\" = \"Player2Id\"");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMembers_GroupId_EntrantId",
                table: "GroupMembers",
                columns: new[] { "GroupId", "EntrantId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_GroupMembers_GamesLost",
                table: "GroupMembers",
                sql: "\"GamesLost\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GroupMembers_GamesWon",
                table: "GroupMembers",
                sql: "\"GamesWon\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GroupMembers_Rank",
                table: "GroupMembers",
                sql: "\"Rank\" IS NULL OR \"Rank\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Athletes_GlobalRating",
                table: "Athletes",
                sql: "\"GlobalRating\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Athletes_RatedMatchCount",
                table: "Athletes",
                sql: "\"RatedMatchCount\" >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrationRequests_Athletes_AthleteId",
                table: "RegistrationRequests",
                column: "AthleteId",
                principalTable: "Athletes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrationRequests_Athletes_ExistingAthleteId",
                table: "RegistrationRequests",
                column: "ExistingAthleteId",
                principalTable: "Athletes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrationRequests_TournamentEntrants_EntrantId",
                table: "RegistrationRequests",
                column: "EntrantId",
                principalTable: "TournamentEntrants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RegistrationRequests_Athletes_AthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_RegistrationRequests_Athletes_ExistingAthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_RegistrationRequests_TournamentEntrants_EntrantId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_TournamentStages_TournamentId_Sequence",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentStages_AdvanceCount",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentStages_CycleCount",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentStages_GroupCount",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentStages_MaxRace",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentStages_Race",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentStages_Sequence",
                table: "TournamentStages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tournaments_MaxParticipants",
                table: "Tournaments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tournaments_NumberOfTiers",
                table: "Tournaments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tournaments_RegistrationWindow",
                table: "Tournaments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentEntrants_FinalTier",
                table: "TournamentEntrants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentEntrants_ProposedTier",
                table: "TournamentEntrants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentEntrants_RatedMatchCountSnapshot",
                table: "TournamentEntrants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TournamentEntrants_RatingSnapshot",
                table: "TournamentEntrants");

            migrationBuilder.DropIndex(
                name: "IX_TierThresholds_TournamentId_Tier",
                table: "TierThresholds");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TierThresholds_MinimumRating",
                table: "TierThresholds");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TierThresholds_Tier",
                table: "TierThresholds");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TierHandicapRules_Handicap",
                table: "TierHandicapRules");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TierHandicapRules_Tiers",
                table: "TierHandicapRules");

            migrationBuilder.DropIndex(
                name: "IX_RegistrationRequests_AthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_RegistrationRequests_EntrantId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_RegistrationRequests_TournamentId_AthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_RegistrationRequests_TournamentId_ExistingAthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RegistrationRequests_Resolution",
                table: "RegistrationRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_ActualRacks",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_DistinctPlayers",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_HandicapRacks",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_Race",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_Scores",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_Stats",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_Version",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Matches_WinnerIsPlayer",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_GroupMembers_GroupId_EntrantId",
                table: "GroupMembers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GroupMembers_GamesLost",
                table: "GroupMembers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GroupMembers_GamesWon",
                table: "GroupMembers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GroupMembers_Rank",
                table: "GroupMembers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Athletes_GlobalRating",
                table: "Athletes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Athletes_RatedMatchCount",
                table: "Athletes");

            migrationBuilder.DropColumn(
                name: "AthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropColumn(
                name: "EntrantId",
                table: "RegistrationRequests");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentStages_TournamentId",
                table: "TournamentStages",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_TierThresholds_TournamentId",
                table: "TierThresholds",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequests_TournamentId",
                table: "RegistrationRequests",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMembers_GroupId",
                table: "GroupMembers",
                column: "GroupId");

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrationRequests_Athletes_ExistingAthleteId",
                table: "RegistrationRequests",
                column: "ExistingAthleteId",
                principalTable: "Athletes",
                principalColumn: "Id");
        }
    }
}
