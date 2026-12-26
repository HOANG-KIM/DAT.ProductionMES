using ProductionMES.Domain.Enums;

namespace ProductionMES.Domain.Entities;

/// <summary>
/// Hàng mẫu: sợi đầu tiên của 1 kế hoạch thông điện OK tại Thông điện 1, phải có QC xác nhận (US-46). Mỗi (Kế hoạch, Công đoạn) có đúng
/// 1 bản ghi, dùng chung cho mọi trạm Thông điện 1 chạy kế hoạch đó.
/// </summary>
/// <remarks>
/// Hàng mẫu KHÔNG có bản ghi <see cref="Scan"/> nên không lẫn vào bất kỳ số đếm OK nào (ACTUAL, tự Completed, báo cáo, đóng thùng).
/// Không dùng khoá ngoại ở DB (CLAUDE.md). Thời điểm là giờ local (API-Conventions mục 10).
/// </remarks>
public class FirstArticle
{
    public int Id { get; set; }

    public int ProductionPlanId { get; set; }

    public int StageId { get; set; }

    /// <summary>Trạm đã thông điện sợi mẫu (lần gần nhất).</summary>
    public int WorkStationId { get; set; }

    /// <summary><see cref="GeneratedTag"/> của hàng mẫu (trạng thái <see cref="GeneratedTagStatus.Sample"/>).</summary>
    public int GeneratedTagId { get; set; }

    public FirstArticleStatus Status { get; set; } = FirstArticleStatus.WaitingQc;

    /// <summary>Số lần QC kiểm tra NG.</summary>
    public int NgCount { get; set; }

    public DateTime? LastNgAtUtc { get; set; }

    public int? QcConfirmedByUserId { get; set; }

    public string? QcConfirmedByUserName { get; set; }

    public DateTime? QcConfirmedAtUtc { get; set; }

    public DateTime? SavedAtUtc { get; set; }

    /// <summary>GM của mẫu chuẩn lúc đo — null khi in tay ở Bypass (không có kết quả máy, không ghi log thông điện).</summary>
    public string? GoldenCrc { get; set; }

    public string? Nets { get; set; }

    public string? FirmwareVersion { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
