using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProductionMES.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTesterNgNoTagReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NoTagApprovedByUserId",
                table: "TesterTestLog",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NoTagApprovedByUserName",
                table: "TesterTestLog",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NoTagReason",
                table: "TesterTestLog",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_TesterTestLog_TagCode",
                table: "TesterTestLog",
                column: "TagCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TesterTestLog_TagCode",
                table: "TesterTestLog");

            migrationBuilder.DropColumn(
                name: "NoTagApprovedByUserId",
                table: "TesterTestLog");

            migrationBuilder.DropColumn(
                name: "NoTagApprovedByUserName",
                table: "TesterTestLog");

            migrationBuilder.DropColumn(
                name: "NoTagReason",
                table: "TesterTestLog");
        }
    }
}
