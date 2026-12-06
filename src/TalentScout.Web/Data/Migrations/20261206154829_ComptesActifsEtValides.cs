using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentScout.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ComptesActifsEtValides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Actif",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Valide",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Actif",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "Valide",
                table: "AspNetUsers");
        }
    }
}
