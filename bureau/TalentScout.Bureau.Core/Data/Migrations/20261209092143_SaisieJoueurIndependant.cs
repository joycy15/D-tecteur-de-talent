using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentScout.Bureau.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class SaisieJoueurIndependant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DeclareParJoueur",
                table: "Tests",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DeclareParJoueur",
                table: "Matchs",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeclareParJoueur",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "DeclareParJoueur",
                table: "Matchs");
        }
    }
}
