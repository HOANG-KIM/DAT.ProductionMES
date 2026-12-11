namespace ProductionMES.Domain.Entities;

/// <summary>
/// 1 lần Tổ trưởng xác nhận "đã cài mẫu chuẩn đúng cho Model này" tại trạm thông điện (US-35 AC4): trạm, kế hoạch, Model/Revision
/// (snapshot), GM của mẫu trên máy lúc xác nhận (App tự ghi nhận, không hiển thị), người xác nhận, thời điểm.
/// </summary>
/// <remarks>Không dùng khoá ngoại ở DB (CLAUDE.md). Thời điểm là giờ local (API-Conventions mục 10).</remarks>
public class TesterGoldenConfirmation
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public int ProductionPlanId { get; set; }

    public string Model { get; set; } = string.Empty;

    public string? Revision { get; set; }

    /// <summary>GM (4 ký tự hex) của mẫu trên máy lúc xác nhận.</summary>
    public string GoldenCrc { get; set; } = string.Empty;

    public int ConfirmedByUserId { get; set; }

    public string ConfirmedByUserName { get; set; } = string.Empty;

    public DateTime ConfirmedAtUtc { get; set; }
}
