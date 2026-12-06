using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentScout.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class MotifCartons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MotifCartons",
                table: "Performances",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MotifCartons",
                table: "Performances");
        }
    }
}
