using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroupSwitch.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Students",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StudentNumber = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FirstName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 254, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Students", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudyBlocks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyBlocks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VirtualCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VirtualCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Activities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    StudyBlockId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Activities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Activities_StudyBlocks_StudyBlockId",
                        column: x => x.StudyBlockId,
                        principalTable: "StudyBlocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PedagogicalGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Capacity = table.Column<int>(type: "INTEGER", nullable: false),
                    StudyBlockId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PedagogicalGroups", x => x.Id);
                    table.UniqueConstraint("AK_PedagogicalGroups_Id_StudyBlockId", x => new { x.Id, x.StudyBlockId });
                    table.CheckConstraint("CK_Group_Capacity", "Capacity > 0");
                    table.ForeignKey(
                        name: "FK_PedagogicalGroups_StudyBlocks_StudyBlockId",
                        column: x => x.StudyBlockId,
                        principalTable: "StudyBlocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentVirtualCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    VirtualCategoryId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentVirtualCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentVirtualCategories_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentVirtualCategories_VirtualCategories_VirtualCategoryId",
                        column: x => x.VirtualCategoryId,
                        principalTable: "VirtualCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentActivities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ActivityId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentActivities_Activities_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "Activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentActivities_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Assignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudyBlockId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assignments", x => x.Id);
                    table.UniqueConstraint("AK_Assignments_Id_StudyBlockId", x => new { x.Id, x.StudyBlockId });
                    table.ForeignKey(
                        name: "FK_Assignments_PedagogicalGroups_GroupId_StudyBlockId",
                        columns: x => new { x.GroupId, x.StudyBlockId },
                        principalTable: "PedagogicalGroups",
                        principalColumns: new[] { "Id", "StudyBlockId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assignments_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assignments_StudyBlocks_StudyBlockId",
                        column: x => x.StudyBlockId,
                        principalTable: "StudyBlocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledSessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ActivityId = table.Column<int>(type: "INTEGER", nullable: false),
                    PedagogicalGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    StartTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Room = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledSessions", x => x.Id);
                    table.CheckConstraint("CK_Session_Time", "EndTime > StartTime");
                    table.ForeignKey(
                        name: "FK_ScheduledSessions_Activities_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "Activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledSessions_PedagogicalGroups_PedagogicalGroupId",
                        column: x => x.PedagogicalGroupId,
                        principalTable: "PedagogicalGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChangeRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AssignmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudyBlockId = table.Column<int>(type: "INTEGER", nullable: false),
                    CurrentGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    DesiredGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeRequests", x => x.Id);
                    table.CheckConstraint("CK_ChangeRequest_DifferentGroup", "CurrentGroupId <> DesiredGroupId");
                    table.CheckConstraint("CK_ChangeRequest_Reason", "length(trim(Reason)) BETWEEN 1 AND 1000");
                    table.CheckConstraint("CK_ChangeRequest_Status", "Status IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_ChangeRequests_Assignments_AssignmentId_StudyBlockId",
                        columns: x => new { x.AssignmentId, x.StudyBlockId },
                        principalTable: "Assignments",
                        principalColumns: new[] { "Id", "StudyBlockId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeRequests_PedagogicalGroups_CurrentGroupId_StudyBlockId",
                        columns: x => new { x.CurrentGroupId, x.StudyBlockId },
                        principalTable: "PedagogicalGroups",
                        principalColumns: new[] { "Id", "StudyBlockId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeRequests_PedagogicalGroups_DesiredGroupId_StudyBlockId",
                        columns: x => new { x.DesiredGroupId, x.StudyBlockId },
                        principalTable: "PedagogicalGroups",
                        principalColumns: new[] { "Id", "StudyBlockId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_StudyBlockId",
                table: "Activities",
                column: "StudyBlockId");

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_GroupId_StudyBlockId",
                table: "Assignments",
                columns: new[] { "GroupId", "StudyBlockId" });

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_StudentId_StudyBlockId",
                table: "Assignments",
                columns: new[] { "StudentId", "StudyBlockId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_StudyBlockId",
                table: "Assignments",
                column: "StudyBlockId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeRequests_AssignmentId_StudyBlockId",
                table: "ChangeRequests",
                columns: new[] { "AssignmentId", "StudyBlockId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeRequests_CurrentGroupId_StudyBlockId",
                table: "ChangeRequests",
                columns: new[] { "CurrentGroupId", "StudyBlockId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeRequests_DesiredGroupId_StudyBlockId",
                table: "ChangeRequests",
                columns: new[] { "DesiredGroupId", "StudyBlockId" });

            migrationBuilder.CreateIndex(
                name: "IX_PedagogicalGroups_StudyBlockId_Name",
                table: "PedagogicalGroups",
                columns: new[] { "StudyBlockId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledSessions_ActivityId",
                table: "ScheduledSessions",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledSessions_PedagogicalGroupId",
                table: "ScheduledSessions",
                column: "PedagogicalGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentActivities_ActivityId",
                table: "StudentActivities",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentActivities_StudentId_ActivityId",
                table: "StudentActivities",
                columns: new[] { "StudentId", "ActivityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_StudentNumber",
                table: "Students",
                column: "StudentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentVirtualCategories_StudentId_VirtualCategoryId",
                table: "StudentVirtualCategories",
                columns: new[] { "StudentId", "VirtualCategoryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentVirtualCategories_VirtualCategoryId",
                table: "StudentVirtualCategories",
                column: "VirtualCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_StudyBlocks_Name",
                table: "StudyBlocks",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VirtualCategories_Name",
                table: "VirtualCategories",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeRequests");

            migrationBuilder.DropTable(
                name: "ScheduledSessions");

            migrationBuilder.DropTable(
                name: "StudentActivities");

            migrationBuilder.DropTable(
                name: "StudentVirtualCategories");

            migrationBuilder.DropTable(
                name: "Assignments");

            migrationBuilder.DropTable(
                name: "Activities");

            migrationBuilder.DropTable(
                name: "VirtualCategories");

            migrationBuilder.DropTable(
                name: "PedagogicalGroups");

            migrationBuilder.DropTable(
                name: "Students");

            migrationBuilder.DropTable(
                name: "StudyBlocks");
        }
    }
}
