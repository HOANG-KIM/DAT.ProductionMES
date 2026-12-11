namespace ProductionMES.Application.DTOs.Testers;

/// <summary>
/// Tổ trưởng xác nhận đã cài mẫu chuẩn đúng cho Model của kế hoạch đang chạy (US-35 AC1/AC4) —
/// <c>POST api/v1/tester/golden-confirmations</c>, Bearer Tổ trưởng + permission <c>TesterGolden.Confirm</c> (người xác nhận lấy từ claim).
/// </summary>
public class ConfirmTesterGoldenRequest
{
    public int WorkStationId { get; set; }

    /// <summary>GM của mẫu trên máy lúc bấm xác nhận (App ghi nhận, không hiển thị cho Tổ trưởng).</summary>
    public string GoldenCrc { get; set; } = string.Empty;
}

/// <summary>
/// Trạng thái xác nhận mẫu chuẩn của trạm cho kế hoạch đang Running (US-35 AC2-AC4) — <c>GET api/v1/tester/golden-confirmation</c>, StationApiKey.
/// Chỉ trả xác nhận còn hiệu lực: được lưu SAU lần Áp dụng gần nhất của kế hoạch.
/// </summary>
public class TesterGoldenConfirmationStateDto
{
    /// <summary>false = trạm chưa có kế hoạch Running (các field còn lại rỗng).</summary>
    public bool HasRunningPlan { get; set; }

    public int? ProductionPlanId { get; set; }

    public string Model { get; set; } = string.Empty;

    public string? Revision { get; set; }

    /// <summary>GM đã xác nhận (còn hiệu lực); null = chưa xác nhận cho lần áp dụng này.</summary>
    public string? ConfirmedGoldenCrc { get; set; }

    public string? ConfirmedByUserName { get; set; }

    public DateTime? ConfirmedAtUtc { get; set; }
}
