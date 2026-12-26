using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.Testers;

/// <summary>
/// Xin cấp mã + lưu tem Chờ dán khi máy báo <c>RESULT OK</c> (US-29/AC10) — <c>POST api/v1/tester/labels</c>, StationApiKey.
/// Idempotent theo (trạm, <see cref="TesterBootId"/>, <see cref="TesterSeq"/>).
/// </summary>
public class IssueTesterLabelRequest
{
    /// <summary>Field cấp cao để đối chiếu chống giả danh ở tầng xác thực (ADR-005 AC6).</summary>
    public int WorkStationId { get; set; }

    /// <summary><c>BOOT</c> của máy (HELLO).</summary>
    public string TesterBootId { get; set; } = string.Empty;

    /// <summary><c>SEQ</c> của <c>#RESULT</c>.</summary>
    public int TesterSeq { get; set; }

    /// <summary>Thời điểm App thấy máy chuyển sang <c>TESTING</c> (giờ local). null = không bắt được -> tính theo takt time (AC5).</summary>
    public DateTime? TestStartedAt { get; set; }

    /// <summary>Thời điểm App nhận <c>RESULT OK</c> (giờ local).</summary>
    public DateTime TestEndedAt { get; set; }

    /// <summary>US-46: dữ liệu đo, chỉ dùng khi sợi này là hàng mẫu (ghi log lúc lưu mẫu, khi máy đã nhả sợi).</summary>
    public string? GoldenCrc { get; set; }

    public string? Nets { get; set; }

    public string? FirmwareVersion { get; set; }
}

/// <summary>Tem QR đã cấp tại trạm thông điện (US-29/AC19) trả về cho Station.Wpf.</summary>
public class TesterLabelDto
{
    public int Id { get; set; }

    public string TagCode { get; set; } = string.Empty;

    public int SequenceNumber { get; set; }

    /// <summary>Số thứ tự đã định dạng để hiển thị (vd <c>0131</c>).</summary>
    public string SequenceDisplay { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public int ProductionPlanId { get; set; }

    public int TemplateId { get; set; }

    public GeneratedTagStatus Status { get; set; }

    public bool IsManualPrint { get; set; }

    public int PrintCount { get; set; }

    public DateTime TestStartedAt { get; set; }

    public DateTime TestEndedAt { get; set; }

    public bool TestStartEstimated { get; set; }

    /// <summary>true khi đây là tem chờ dán được dùng lại cho kết quả OK mới (AC14) — App KHÔNG in tem mới.</summary>
    public bool IsReused { get; set; }

    /// <summary>US-46: tem hàng mẫu — App nhả máy và chờ QC, KHÔNG chờ quét như tem sản xuất.</summary>
    public bool IsSample { get; set; }
}

/// <summary>Yêu cầu có người duyệt (Bearer Tổ trưởng): in tay (AC17) / in lại (AC13) — Station khai trạm trong body.</summary>
public class TesterLabelApprovalRequest
{
    public int WorkStationId { get; set; }
}

/// <summary>Hủy tem chờ dán (AC16) — Bearer Tổ trưởng + permission <c>TesterLabel.Cancel</c>.</summary>
public class CancelTesterLabelRequest
{
    public int WorkStationId { get; set; }

    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Dữ liệu để trạm in 1 tem (US-31/AC4): loại template, và với loại <c>Designed</c> thì khổ tem, bố cục, nội dung chữ/QR đã
/// ghép sẵn + chỉnh lệch của trạm. Loại <c>Excel</c> chỉ cần <see cref="TemplateType"/> (trạm tải file .xlsx như US-29).
/// </summary>
public class TesterLabelPrintSpecDto
{
    public TesterLabelTemplateType TemplateType { get; set; }

    /// <summary>true = "In thử" (dữ liệu mẫu, không phải tem thật).</summary>
    public bool IsTest { get; set; }

    public string TagCode { get; set; } = string.Empty;

    /// <summary>Model đã bỏ dấu <c>-</c> (chuỗi in cho phần tử Model).</summary>
    public string ModelText { get; set; } = string.Empty;

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    public ProductionMES.Application.DTOs.QrLabels.TesterLabelLayoutDto? Layout { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

/// <summary>US-45: tem Đã xác nhận tìm được để in lại — thông tin đối chiếu + dữ liệu in (chỉnh lệch của TRẠM ĐANG IN).</summary>
public class ConfirmedLabelDto
{
    public int Id { get; set; }

    public string TagCode { get; set; } = string.Empty;

    public string SequenceDisplay { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string? Revision { get; set; }

    public string Lot { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>Tên trạm đã cấp tem (có thể khác trạm đang in lại).</summary>
    public string IssuedWorkStationName { get; set; } = string.Empty;

    public int PrintCount { get; set; }

    public TesterLabelPrintSpecDto PrintSpec { get; set; } = new();
}

/// <summary>US-45/AC13: ghi nhận 1 lần in lại tem Đã xác nhận sau khi trạm gửi lệnh in thành công.</summary>
public class RecordConfirmedReprintRequest
{
    /// <summary>Trạm đang in (không nhất thiết là trạm đã cấp tem).</summary>
    public int WorkStationId { get; set; }

    public string Reason { get; set; } = string.Empty;
}

/// <summary>US-45/AC12: kết quả kiểm tra tem vừa in lại — mã quét từ tem mới + xác nhận chữ in bằng mắt.</summary>
public class VerifyConfirmedReprintRequest
{
    public int WorkStationId { get; set; }

    public string ScannedTagCode { get; set; } = string.Empty;

    public bool TextConfirmed { get; set; }
}

/// <summary>Đổi chỉnh lệch in tem tại trạm (US-31/AC6) — Bearer Tổ trưởng + <c>TesterLabel.Calibrate</c>.</summary>
public class StationCalibrationRequest
{
    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}
