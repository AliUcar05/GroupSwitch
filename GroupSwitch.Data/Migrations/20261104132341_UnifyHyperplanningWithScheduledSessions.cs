using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroupSwitch.Data.Migrations
{
    /// <inheritdoc />
    public partial class UnifyHyperplanningWithScheduledSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Activities_StudyBlockId",
                table: "Activities");

            migrationBuilder.AddColumn<string>(
                name: "AcademicYear",
                table: "ScheduledSessions",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "ScheduledSessions",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                table: "ScheduledSessions",
                type: "TEXT",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HyperplanningWeek",
                table: "ScheduledSessions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ImportedAtUtc",
                table: "ScheduledSessions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCancelled",
                table: "ScheduledSessions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SourceKey",
                table: "ScheduledSessions",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Teacher",
                table: "ScheduledSessions",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HyperplanningSyncs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AcademicYear = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Promotion = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Week = table.Column<int>(type: "INTEGER", nullable: false),
                    ImportedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EventCount = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HyperplanningSyncs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Students_Email",
                table: "Students",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledSessions_AcademicYear_HyperplanningWeek_PedagogicalGroupId",
                table: "ScheduledSessions",
                columns: new[] { "AcademicYear", "HyperplanningWeek", "PedagogicalGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledSessions_SourceKey",
                table: "ScheduledSessions",
                column: "SourceKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Activities_StudyBlockId_Name",
                table: "Activities",
                columns: new[] { "StudyBlockId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_HyperplanningSyncs_AcademicYear_Promotion_Week",
                table: "HyperplanningSyncs",
                columns: new[] { "AcademicYear", "Promotion", "Week" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HyperplanningSyncs");

            migrationBuilder.DropIndex(
                name: "IX_Students_Email",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_ScheduledSessions_AcademicYear_HyperplanningWeek_PedagogicalGroupId",
                table: "ScheduledSessions");

            migrationBuilder.DropIndex(
                name: "IX_ScheduledSessions_SourceKey",
                table: "ScheduledSessions");

            migrationBuilder.DropIndex(
                name: "IX_Activities_StudyBlockId_Name",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "AcademicYear",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "HyperplanningWeek",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "ImportedAtUtc",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "IsCancelled",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "SourceKey",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "Teacher",
                table: "ScheduledSessions");

            migrationBuilder.CreateIndex(
                name: "IX_Activities_StudyBlockId",
                table: "Activities",
                column: "StudyBlockId");
        }
    }
}
