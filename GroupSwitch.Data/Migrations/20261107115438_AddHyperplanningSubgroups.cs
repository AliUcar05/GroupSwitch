using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroupSwitch.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddHyperplanningSubgroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScheduledSessions_ActivityId",
                table: "ScheduledSessions");

            migrationBuilder.AddColumn<string>(
                name: "HyperplanningGroupLabel",
                table: "StudentActivities",
                type: "TEXT",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "PedagogicalGroupId",
                table: "ScheduledSessions",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddColumn<string>(
                name: "HyperplanningGroupLabel",
                table: "ScheduledSessions",
                type: "TEXT",
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledSessions_ActivityId_HyperplanningGroupLabel_StartTime",
                table: "ScheduledSessions",
                columns: new[] { "ActivityId", "HyperplanningGroupLabel", "StartTime" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Session_GroupChoice",
                table: "ScheduledSessions",
                sql: "(PedagogicalGroupId IS NOT NULL AND HyperplanningGroupLabel IS NULL) OR (PedagogicalGroupId IS NULL AND HyperplanningGroupLabel IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScheduledSessions_ActivityId_HyperplanningGroupLabel_StartTime",
                table: "ScheduledSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Session_GroupChoice",
                table: "ScheduledSessions");

            migrationBuilder.DropColumn(
                name: "HyperplanningGroupLabel",
                table: "StudentActivities");

            migrationBuilder.DropColumn(
                name: "HyperplanningGroupLabel",
                table: "ScheduledSessions");

            migrationBuilder.AlterColumn<int>(
                name: "PedagogicalGroupId",
                table: "ScheduledSessions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledSessions_ActivityId",
                table: "ScheduledSessions",
                column: "ActivityId");
        }
    }
}
