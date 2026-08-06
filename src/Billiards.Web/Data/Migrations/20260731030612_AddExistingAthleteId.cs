using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExistingAthleteId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ExistingAthleteId",
                table: "RegistrationRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequests_ExistingAthleteId",
                table: "RegistrationRequests",
                column: "ExistingAthleteId");

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrationRequests_Athletes_ExistingAthleteId",
                table: "RegistrationRequests",
                column: "ExistingAthleteId",
                principalTable: "Athletes",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RegistrationRequests_Athletes_ExistingAthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_RegistrationRequests_ExistingAthleteId",
                table: "RegistrationRequests");

            migrationBuilder.DropColumn(
                name: "ExistingAthleteId",
                table: "RegistrationRequests");
        }
    }
}
