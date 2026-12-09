using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentScout.Bureau.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChangementMotDePasse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DoitChangerMotDePasse",
                table: "Utilisateurs",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DoitChangerMotDePasse",
                table: "Utilisateurs");
        }
    }
}
