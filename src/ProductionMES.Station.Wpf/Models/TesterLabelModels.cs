namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror <c>GeneratedTagStatus</c> phía backend (US-29/AC19) — JSON dạng chuỗi.</summary>
public enum GeneratedTagStatus
{
    Pending,
    Confirmed,
    Cancelled,

    /// <summary>US-46: tem hàng mẫu.</summary>
    Sample,
}

/// <summary>Mirror JSON của <c>TesterLabelDto</c> phía backend (US-29).</summary>
public class TesterLabelDto
{
    public int Id { get; set; }

    public string TagCode { get; set; } = string.Empty;

    public int SequenceNumber { get; set; }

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

    public bool IsReused { get; set; }

    /// <summary>US-46: tem hàng mẫu (sợi đầu tiên của kế hoạch).</summary>
    public bool IsSample { get; set; }
}

/// <summary>Mirror <c>IssueTesterLabelRequest</c> (US-29/AC10).</summary>
public class IssueTesterLabelRequest
{
    public int WorkStationId { get; set; }

    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    public DateTime? TestStartedAt { get; set; }

    public DateTime TestEndedAt { get; set; }

    public string? GoldenCrc { get; set; }

    public string? Nets { get; set; }

    public string? FirmwareVersion { get; set; }
}

/// <summary>Mirror <c>TesterLabelApprovalRequest</c>.</summary>
public class TesterLabelApprovalRequest
{
    public int WorkStationId { get; set; }
}

/// <summary>Mirror <c>CancelTesterLabelRequest</c> (AC16).</summary>
public class CancelTesterLabelRequest
{
    public int WorkStationId { get; set; }

    public string Reason { get; set; } = string.Empty;
}

/// <summary>Mirror <c>TesterLabelTemplateDto</c> (US-29/AC8) — danh sách chọn khi áp dụng kế hoạch.</summary>
public class TesterLabelTemplateDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    /// <summary>US-31/AC1: JSON dạng chuỗi (Excel/Designed).</summary>
    public TesterLabelTemplateType TemplateType { get; set; }

    /// <summary>Tên hiển thị kèm nhãn loại (AC1).</summary>
    public string DisplayName => TemplateType == TesterLabelTemplateType.Designed ? $"{Name} [Thiết kế]" : $"{Name} [Excel]";
}

/// <summary>Mirror <c>TesterLabelTemplateType</c> (US-31/AC1) — JSON dạng chuỗi.</summary>
public enum TesterLabelTemplateType
{
    Excel,
    Designed,
}

/// <summary>Mirror <c>TesterLabelElementKind</c> (US-31/AC2).</summary>
public enum TesterLabelElementKind
{
    StaticText,
    Model,
    QrCode,
}

/// <summary>Mirror <c>TesterLabelElementDto</c> (US-31).</summary>
public class TesterLabelElementDto
{
    public TesterLabelElementKind Kind { get; set; }

    public decimal XMm { get; set; }

    public decimal YMm { get; set; }

    public int Rotation { get; set; }

    public string? FontFamily { get; set; }

    public decimal? FontSizePt { get; set; }

    public bool Bold { get; set; }

    public string? Text { get; set; }

    public decimal? SizeMm { get; set; }
}

public class TesterLabelLayoutDto
{
    public List<TesterLabelElementDto> Elements { get; set; } = new();
}

/// <summary>Mirror <c>TesterLabelPrintSpecDto</c> (US-31/AC4/AC6).</summary>
public class TesterLabelPrintSpecDto
{
    public TesterLabelTemplateType TemplateType { get; set; }

    public bool IsTest { get; set; }

    public string TagCode { get; set; } = string.Empty;

    public string ModelText { get; set; } = string.Empty;

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    public TesterLabelLayoutDto? Layout { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

/// <summary>Mirror <c>TesterLabelCalibrationDto</c> (US-31/AC6).</summary>
public class TesterLabelCalibrationDto
{
    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

/// <summary>Mirror <c>StationCalibrationRequest</c> (US-31/AC6).</summary>
public class StationCalibrationRequest
{
    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}
