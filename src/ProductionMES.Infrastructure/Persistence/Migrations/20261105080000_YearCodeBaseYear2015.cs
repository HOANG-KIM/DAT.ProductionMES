using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProductionMES.Infrastructure.Persistence;

#nullable disable

namespace ProductionMES.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Chỉ đổi dữ liệu, không đổi schema (model snapshot giữ nguyên): bảng mã năm chuyển từ "A = 2016, bỏ chữ I" sang
    /// "A = 2015, đếm liền đủ 26 chữ cái" (US-29 quyết định 17). Hai cách cho cùng kết quả mọi năm từ 2024, nên chỉ đổi dòng
    /// cấu hình còn đang giữ giá trị mặc định cũ 2016; giá trị Admin đã tự đổi khác thì giữ nguyên.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261105080000_YearCodeBaseYear2015")]
    public partial class YearCodeBaseYear2015 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `QrLabelSettings` SET `YearCodeBaseYear` = 2015 WHERE `YearCodeBaseYear` = 2016;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `QrLabelSettings` SET `YearCodeBaseYear` = 2016 WHERE `YearCodeBaseYear` = 2015;");
        }
    }
}
