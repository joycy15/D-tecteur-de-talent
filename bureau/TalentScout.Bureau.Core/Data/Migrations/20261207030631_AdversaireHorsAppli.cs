using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentScout.Bureau.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdversaireHorsAppli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HorsAppli",
                table: "Clubs",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HorsAppli",
                table: "Clubs");
        }
    }
}
