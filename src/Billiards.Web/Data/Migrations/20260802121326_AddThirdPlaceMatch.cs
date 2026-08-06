using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billiards.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddThirdPlaceMatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasThirdPlaceMatch",
                table: "TournamentStages",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasThirdPlaceMatch",
                table: "TournamentStages");
        }
    }
}
