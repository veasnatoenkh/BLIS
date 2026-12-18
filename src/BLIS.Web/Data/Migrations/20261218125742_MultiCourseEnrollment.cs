using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BLIS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class MultiCourseEnrollment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WeekendTimeSlots",
                table: "Courses",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "StudyTime",
                table: "CourseEnrollments",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "ApplicationCourses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ApplicationId = table.Column<int>(type: "INTEGER", nullable: false),
                    CourseId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudyTime = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Price = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationCourses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationCourses_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationCourses_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationCourses_ApplicationId",
                table: "ApplicationCourses",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationCourses_CourseId",
                table: "ApplicationCourses",
                column: "CourseId");

            // Saturday-Sunday classes are 2 hours a day: 8-10 AM and 2-4 PM (requested Dec 18).
            migrationBuilder.Sql("UPDATE Courses SET WeekendTimeSlots = '08:00-10:00, 14:00-16:00' WHERE Days LIKE '%Sat-Sun%'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationCourses");

            migrationBuilder.DropColumn(
                name: "WeekendTimeSlots",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "StudyTime",
                table: "CourseEnrollments");
        }
    }
}
