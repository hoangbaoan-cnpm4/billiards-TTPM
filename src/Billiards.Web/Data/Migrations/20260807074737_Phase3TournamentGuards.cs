using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase3TournamentGuards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TRIGGER "TRG_EntrantMembers_SameTournament_Insert"
                BEFORE INSERT ON "TournamentEntrantMembers"
                WHEN EXISTS (
                    SELECT 1
                    FROM "TournamentEntrantMembers" existing
                    JOIN "TournamentEntrants" existingEntrant ON existingEntrant."Id" = existing."TournamentEntrantId"
                    JOIN "TournamentEntrants" newEntrant ON newEntrant."Id" = NEW."TournamentEntrantId"
                    WHERE existing."AthleteId" = NEW."AthleteId"
                      AND existingEntrant."TournamentId" = newEntrant."TournamentId"
                      AND existing."TournamentEntrantId" <> NEW."TournamentEntrantId"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Athlete already belongs to another entrant in this tournament');
                END;

                CREATE TRIGGER "TRG_EntrantMembers_SameTournament_Update"
                BEFORE UPDATE OF "TournamentEntrantId", "AthleteId" ON "TournamentEntrantMembers"
                WHEN EXISTS (
                    SELECT 1
                    FROM "TournamentEntrantMembers" existing
                    JOIN "TournamentEntrants" existingEntrant ON existingEntrant."Id" = existing."TournamentEntrantId"
                    JOIN "TournamentEntrants" newEntrant ON newEntrant."Id" = NEW."TournamentEntrantId"
                    WHERE existing."AthleteId" = NEW."AthleteId"
                      AND existingEntrant."TournamentId" = newEntrant."TournamentId"
                      AND existing."Id" <> NEW."Id"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Athlete already belongs to another entrant in this tournament');
                END;

                CREATE TRIGGER "TRG_GroupMembers_SameTournament_Insert"
                BEFORE INSERT ON "GroupMembers"
                WHEN NOT EXISTS (
                    SELECT 1
                    FROM "TournamentGroups" g
                    JOIN "TournamentStages" s ON s."Id" = g."StageId"
                    JOIN "TournamentEntrants" e ON e."Id" = NEW."EntrantId"
                    WHERE g."Id" = NEW."GroupId" AND s."TournamentId" = e."TournamentId"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Group and entrant must belong to the same tournament');
                END;

                CREATE TRIGGER "TRG_GroupMembers_SameTournament_Update"
                BEFORE UPDATE OF "GroupId", "EntrantId" ON "GroupMembers"
                WHEN NOT EXISTS (
                    SELECT 1
                    FROM "TournamentGroups" g
                    JOIN "TournamentStages" s ON s."Id" = g."StageId"
                    JOIN "TournamentEntrants" e ON e."Id" = NEW."EntrantId"
                    WHERE g."Id" = NEW."GroupId" AND s."TournamentId" = e."TournamentId"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Group and entrant must belong to the same tournament');
                END;

                CREATE TRIGGER "TRG_Matches_SameTournament_Insert"
                BEFORE INSERT ON "Matches"
                WHEN NOT EXISTS (SELECT 1 FROM "TournamentStages" s WHERE s."Id" = NEW."StageId" AND s."TournamentId" = NEW."TournamentId")
                  OR (NEW."GroupId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentGroups" g WHERE g."Id" = NEW."GroupId" AND g."StageId" = NEW."StageId"))
                  OR (NEW."Player1Id" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentEntrants" e WHERE e."Id" = NEW."Player1Id" AND e."TournamentId" = NEW."TournamentId"))
                  OR (NEW."Player2Id" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentEntrants" e WHERE e."Id" = NEW."Player2Id" AND e."TournamentId" = NEW."TournamentId"))
                  OR (NEW."WinnerId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentEntrants" e WHERE e."Id" = NEW."WinnerId" AND e."TournamentId" = NEW."TournamentId"))
                BEGIN
                    SELECT RAISE(ABORT, 'Match references must belong to the same tournament and stage');
                END;

                CREATE TRIGGER "TRG_Matches_SameTournament_Update"
                BEFORE UPDATE OF "TournamentId", "StageId", "GroupId", "Player1Id", "Player2Id", "WinnerId" ON "Matches"
                WHEN NOT EXISTS (SELECT 1 FROM "TournamentStages" s WHERE s."Id" = NEW."StageId" AND s."TournamentId" = NEW."TournamentId")
                  OR (NEW."GroupId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentGroups" g WHERE g."Id" = NEW."GroupId" AND g."StageId" = NEW."StageId"))
                  OR (NEW."Player1Id" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentEntrants" e WHERE e."Id" = NEW."Player1Id" AND e."TournamentId" = NEW."TournamentId"))
                  OR (NEW."Player2Id" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentEntrants" e WHERE e."Id" = NEW."Player2Id" AND e."TournamentId" = NEW."TournamentId"))
                  OR (NEW."WinnerId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "TournamentEntrants" e WHERE e."Id" = NEW."WinnerId" AND e."TournamentId" = NEW."TournamentId"))
                BEGIN
                    SELECT RAISE(ABORT, 'Match references must belong to the same tournament and stage');
                END;

                CREATE TRIGGER "TRG_TierHandicapRules_SameTournament_Insert"
                BEFORE INSERT ON "TierHandicapRules"
                WHEN NEW."StageId" IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM "TournamentStages" s
                    WHERE s."Id" = NEW."StageId" AND s."TournamentId" = NEW."TournamentId"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Handicap stage must belong to the same tournament');
                END;

                CREATE TRIGGER "TRG_TierHandicapRules_SameTournament_Update"
                BEFORE UPDATE OF "TournamentId", "StageId" ON "TierHandicapRules"
                WHEN NEW."StageId" IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM "TournamentStages" s
                    WHERE s."Id" = NEW."StageId" AND s."TournamentId" = NEW."TournamentId"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Handicap stage must belong to the same tournament');
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TRG_EntrantMembers_SameTournament_Insert";
                DROP TRIGGER IF EXISTS "TRG_EntrantMembers_SameTournament_Update";
                DROP TRIGGER IF EXISTS "TRG_GroupMembers_SameTournament_Insert";
                DROP TRIGGER IF EXISTS "TRG_GroupMembers_SameTournament_Update";
                DROP TRIGGER IF EXISTS "TRG_Matches_SameTournament_Insert";
                DROP TRIGGER IF EXISTS "TRG_Matches_SameTournament_Update";
                DROP TRIGGER IF EXISTS "TRG_TierHandicapRules_SameTournament_Insert";
                DROP TRIGGER IF EXISTS "TRG_TierHandicapRules_SameTournament_Update";
                """);
        }
    }
}
