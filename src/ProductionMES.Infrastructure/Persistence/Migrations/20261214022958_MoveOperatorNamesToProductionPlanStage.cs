using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProductionMES.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// US-39 (14/12/2026): chuyển người vận hành từ ProductionPlan (dùng chung cả kế hoạch) xuống ProductionPlanStage
    /// (theo cặp Kế hoạch, Công đoạn). BACKUP DB TRƯỚC KHI CHẠY (cột ProductionPlan.OperatorNames bị bỏ). Không dùng khoá ngoại.
    /// </summary>
    /// <inheritdoc />
    public partial class MoveOperatorNamesToProductionPlanStage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OperatorNames",
                table: "ProductionPlanStage",
                type: "varchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            // (a) Mọi công đoạn đang dùng chung 1 giá trị -> sao chép giá trị của kế hoạch cho mọi bản ghi ProductionPlanStage đã có.
            migrationBuilder.Sql(@"
UPDATE ProductionPlanStage s
INNER JOIN ProductionPlan p ON p.Id = s.ProductionPlanId
SET s.OperatorNames = p.OperatorNames;");

            // (b) Công đoạn thuộc trình tự Line mà kế hoạch chưa có bản ghi -> tạo bản ghi Draft mang giá trị của kế hoạch
            // (giữ đúng hiện trạng: mọi công đoạn cùng hiện 1 tên cho tới khi Tổ trưởng sửa riêng từng công đoạn).
            migrationBuilder.Sql(@"
INSERT INTO ProductionPlanStage (ProductionPlanId, StageId, LineId, PlanStatus, OperatorNames)
SELECT p.Id, l.StageId, p.LineId, 'Draft', p.OperatorNames
FROM ProductionPlan p
INNER JOIN LineStageSequence l ON l.LineId = p.LineId
WHERE NOT EXISTS (
    SELECT 1 FROM ProductionPlanStage s
    WHERE s.ProductionPlanId = p.Id AND s.StageId = l.StageId);");

            migrationBuilder.DropColumn(
                name: "OperatorNames",
                table: "ProductionPlan");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OperatorNames",
                table: "ProductionPlan",
                type: "varchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            // Khôi phục từ công đoạn có SequenceNumber nhỏ nhất của kế hoạch; nếu không công đoạn nào còn trong trình tự Line
            // thì lấy bản ghi đầu tiên có tên; không có thì rỗng. Giá trị riêng của các công đoạn còn lại bị mất (chấp nhận khi rollback).
            migrationBuilder.Sql(@"
UPDATE ProductionPlan p
SET p.OperatorNames = COALESCE(
    (SELECT s.OperatorNames
     FROM ProductionPlanStage s
     INNER JOIN LineStageSequence l ON l.LineId = s.LineId AND l.StageId = s.StageId
     WHERE s.ProductionPlanId = p.Id
     ORDER BY l.SequenceNumber ASC
     LIMIT 1),
    (SELECT s2.OperatorNames
     FROM ProductionPlanStage s2
     WHERE s2.ProductionPlanId = p.Id AND s2.OperatorNames <> ''
     ORDER BY s2.Id ASC
     LIMIT 1),
    ''
);");

            migrationBuilder.DropColumn(
                name: "OperatorNames",
                table: "ProductionPlanStage");
        }
    }
}
