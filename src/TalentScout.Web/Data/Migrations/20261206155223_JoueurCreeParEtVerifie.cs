using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentScout.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class JoueurCreeParEtVerifie : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreeParId",
                table: "Joueurs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Verifie",
                table: "Joueurs",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreeParId",
                table: "Joueurs");

            migrationBuilder.DropColumn(
                name: "Verifie",
                table: "Joueurs");
        }
    }
}
