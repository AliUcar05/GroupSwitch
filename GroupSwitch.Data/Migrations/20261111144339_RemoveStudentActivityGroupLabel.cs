using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroupSwitch.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveStudentActivityGroupLabel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HyperplanningGroupLabel",
                table: "StudentActivities");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HyperplanningGroupLabel",
                table: "StudentActivities",
                type: "TEXT",
                maxLength: 10,
                nullable: true);
        }
    }
}
