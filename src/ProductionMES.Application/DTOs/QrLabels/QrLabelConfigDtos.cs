using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.QrLabels;

/// <summary>Hằng số chung của mã QR (US-29/AC2).</summary>
public class QrLabelSettingsDto
{
    public string IndustryCode { get; set; } = string.Empty;

    public string SupplierCode { get; set; } = string.Empty;

    public string ClassificationCode { get; set; } = string.Empty;

    public string ProductionPlaceCode { get; set; } = string.Empty;

    public string ItemCount { get; set; } = string.Empty;

    public string InspectionItemCode { get; set; } = string.Empty;

    public string MeasuredValue { get; set; } = string.Empty;

    public string UpperLimit { get; set; } = string.Empty;

    public string LowerLimit { get; set; } = string.Empty;

    public string ReworkHistory { get; set; } = string.Empty;

    /// <summary>Năm ứng với ký tự <c>A</c> của mã năm (mặc định 2015, đếm liền đủ 26 chữ cái).</summary>
    public int YearCodeBaseYear { get; set; }
}

public class QrLabelLineCodeDto
{
    public int LineId { get; set; }

    public string LineName { get; set; } = string.Empty;

    /// <summary>null/rỗng = chưa cấu hình.</summary>
    public string? Code { get; set; }
}

public class QrLabelStationCodeDto
{
    public int WorkStationId { get; set; }

    public string WorkStationName { get; set; } = string.Empty;

    public int LineId { get; set; }

    public bool UseArduino { get; set; }

    /// <summary>Số hiệu thiết bị; null/rỗng = chưa cấu hình.</summary>
    public string? Code { get; set; }

    /// <summary>US-31/AC6: chỉnh lệch in tem thiết kế của trạm.</summary>
    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

/// <summary>Toàn bộ màn hình "Cấu hình tem QR" (US-29/AC7) trong 1 response.</summary>
public class QrLabelConfigDto
{
    public QrLabelSettingsDto Settings { get; set; } = new();

    public IReadOnlyList<QrLabelLineCodeDto> LineCodes { get; set; } = Array.Empty<QrLabelLineCodeDto>();

    public IReadOnlyList<QrLabelStationCodeDto> StationCodes { get; set; } = Array.Empty<QrLabelStationCodeDto>();
}

public class QrLabelCodeEntryRequest
{
    /// <summary>LineId hoặc WorkStationId tuỳ danh sách.</summary>
    public int Id { get; set; }

    /// <summary>Rỗng/null = xoá cấu hình.</summary>
    public string? Code { get; set; }
}

/// <summary>Lưu toàn bộ cấu hình tem QR (<c>PUT api/v1/qr-label-config</c>, chỉ Admin).</summary>
public class UpdateQrLabelConfigRequest
{
    public QrLabelSettingsDto Settings { get; set; } = new();

    public IReadOnlyList<QrLabelCodeEntryRequest> LineCodes { get; set; } = Array.Empty<QrLabelCodeEntryRequest>();

    public IReadOnlyList<QrLabelCodeEntryRequest> StationCodes { get; set; } = Array.Empty<QrLabelCodeEntryRequest>();
}

public class TesterLabelTemplateDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }

    public TesterLabelTemplateType TemplateType { get; set; }

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    /// <summary>Bố cục (chỉ loại Designed).</summary>
    public TesterLabelLayoutDto? Layout { get; set; }

    /// <summary>Số trạm thông điện đang chạy kế hoạch dùng template này (US-31/AC3).</summary>
    public int InUseStationCount { get; set; }
}

public class UpdateTesterLabelTemplateRequest
{
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

/// <summary>Kết quả upload template: kèm cảnh báo (không chặn) nếu thiếu token hợp lệ.</summary>
public class UploadTesterLabelTemplateResultDto
{
    public TesterLabelTemplateDto Template { get; set; } = new();

    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();
}

/// <summary>1 thông số trên tem thiết kế (US-31/AC2). Toạ độ tính từ góc trên-trái của tem khi nhìn đúng chiều; (X, Y) là góc trên-trái của hình chữ nhật bao phần tử SAU khi xoay.</summary>
public class TesterLabelElementDto
{
    public TesterLabelElementKind Kind { get; set; }

    public decimal XMm { get; set; }

    public decimal YMm { get; set; }

    /// <summary>0 / 90 / 180 / 270.</summary>
    public int Rotation { get; set; }

    /// <summary>Chỉ với chữ (StaticText/Model).</summary>
    public string? FontFamily { get; set; }

    public decimal? FontSizePt { get; set; }

    public bool Bold { get; set; }

    /// <summary>Nội dung chữ cố định (chỉ StaticText).</summary>
    public string? Text { get; set; }

    /// <summary>Cạnh QR (mm, không tính viền trắng) — chỉ QrCode.</summary>
    public decimal? SizeMm { get; set; }
}

public class TesterLabelLayoutDto
{
    public IReadOnlyList<TesterLabelElementDto> Elements { get; set; } = Array.Empty<TesterLabelElementDto>();
}

/// <summary>Tạo/sửa template loại Thiết kế (US-31/AC2).</summary>
public class SaveDesignedTesterLabelTemplateRequest
{
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public decimal LabelWidthMm { get; set; } = 70m;

    public decimal LabelHeightMm { get; set; } = 15m;

    public TesterLabelLayoutDto Layout { get; set; } = new();
}

public class DuplicateTesterLabelTemplateRequest
{
    public string Name { get; set; } = string.Empty;
}

public class TesterLabelTemplateRevisionDto
{
    public int Id { get; set; }

    public int TemplateId { get; set; }

    public DateTime ChangedAtUtc { get; set; }

    public string? ChangedByUserName { get; set; }

    public string Action { get; set; } = string.Empty;

    /// <summary>Snapshot JSON trước khi sửa; null khi tạo mới.</summary>
    public string? BeforeJson { get; set; }

    public string AfterJson { get; set; } = string.Empty;
}

/// <summary>Chỉnh lệch in tem theo trạm (US-31/AC6).</summary>
public class TesterLabelCalibrationDto
{
    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

public class UpdateTesterLabelCalibrationRequest
{
    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}
