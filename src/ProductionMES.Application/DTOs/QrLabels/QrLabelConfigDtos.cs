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

    /// <summary>Năm ứng với ký tự <c>A</c> của mã năm (mặc định 2016).</summary>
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
