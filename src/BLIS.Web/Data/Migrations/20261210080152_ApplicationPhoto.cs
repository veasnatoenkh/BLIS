using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BLIS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationPhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhotoPath",
                table: "Applications",
                type: "TEXT",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PhotoPath",
                table: "Applications");
        }
    }
}
