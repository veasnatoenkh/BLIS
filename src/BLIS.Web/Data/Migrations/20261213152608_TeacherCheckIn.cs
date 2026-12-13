using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BLIS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeacherCheckIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CheckInZones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Latitude = table.Column<double>(type: "REAL", nullable: false),
                    Longitude = table.Column<double>(type: "REAL", nullable: false),
                    RadiusMeters = table.Column<int>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckInZones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TeacherCheckIns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TeacherId = table.Column<int>(type: "INTEGER", nullable: false),
                    ZoneId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckInAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    InLatitude = table.Column<double>(type: "REAL", nullable: false),
                    InLongitude = table.Column<double>(type: "REAL", nullable: false),
                    InAccuracy = table.Column<double>(type: "REAL", nullable: false),
                    InDistance = table.Column<double>(type: "REAL", nullable: false),
                    CheckOutAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    OutLatitude = table.Column<double>(type: "REAL", nullable: true),
                    OutLongitude = table.Column<double>(type: "REAL", nullable: true),
                    OutAccuracy = table.Column<double>(type: "REAL", nullable: true),
                    OutDistance = table.Column<double>(type: "REAL", nullable: true),
                    ManualCheckOut = table.Column<bool>(type: "INTEGER", nullable: false),
                    Hours = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TeachingLogId = table.Column<int>(type: "INTEGER", nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherCheckIns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeacherCheckIns_CheckInZones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "CheckInZones",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TeacherCheckIns_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherCheckIns_TeacherId_CheckInAt",
                table: "TeacherCheckIns",
                columns: new[] { "TeacherId", "CheckInAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherCheckIns_ZoneId",
                table: "TeacherCheckIns",
                column: "ZoneId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TeacherCheckIns");

            migrationBuilder.DropTable(
                name: "CheckInZones");
        }
    }
}
