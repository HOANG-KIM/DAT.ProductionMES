namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror <c>PackingLabelTemplateType</c> (US-38/AC1) — JSON dạng chuỗi.</summary>
public enum PackingLabelTemplateType
{
    Excel,
    Designed,
}

/// <summary>Mirror <c>PackingLabelElementKind</c> (US-38/AC3).</summary>
public enum PackingLabelElementKind
{
    Text,
    Line,
    Rectangle,
    QrCode,
}

public enum PackingLabelHorizontalAlign
{
    Left,
    Center,
    Right,
}

public enum PackingLabelVerticalAlign
{
    Top,
    Middle,
    Bottom,
}

public enum PackingLabelLineOrientation
{
    Horizontal,
    Vertical,
}

/// <summary>Mirror <c>PackingLabelElementDto</c> (US-38/AC3). Toạ độ mm từ góc trên-trái tem.</summary>
public class PackingLabelElementDto
{
    public PackingLabelElementKind Kind { get; set; }

    public decimal XMm { get; set; }

    public decimal YMm { get; set; }

    public decimal? WidthMm { get; set; }

    public decimal? HeightMm { get; set; }

    public decimal? LengthMm { get; set; }

    public PackingLabelLineOrientation? Orientation { get; set; }

    public decimal? ThicknessMm { get; set; }

    public decimal? SizeMm { get; set; }

    public string? Text { get; set; }

    public string? FontFamily { get; set; }

    public decimal? FontSizePt { get; set; }

    public bool Bold { get; set; }

    public PackingLabelHorizontalAlign? HorizontalAlign { get; set; }

    public PackingLabelVerticalAlign? VerticalAlign { get; set; }

    public int Rotation { get; set; }
}

public class PackingLabelLayoutDto
{
    public List<PackingLabelElementDto> Elements { get; set; } = new();
}

/// <summary>Mirror <c>PackingLabelPrintSpecDto</c> (US-38/AC6/AC7) — chữ đã thay token ở server.</summary>
public class PackingLabelPrintSpecDto
{
    public PackingLabelTemplateType TemplateType { get; set; }

    public bool IsTest { get; set; }

    public int? BoxId { get; set; }

    public int BoxNo { get; set; }

    public string TemplateName { get; set; } = string.Empty;

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    public PackingLabelLayoutDto? Layout { get; set; }

    public string QrContent { get; set; } = string.Empty;

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

/// <summary>Mirror <c>PackingLabelTemplateDto</c> — trang Canh tem thùng chọn mẫu để In thử.</summary>
public class PackingLabelTemplateSummaryDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    public string DisplayName => $"{Name} ({LabelWidthMm:0.##} × {LabelHeightMm:0.##} mm)";
}

/// <summary>Mirror <c>PackingLabelCalibrationDto</c> (US-38/AC7).</summary>
public class PackingLabelCalibrationDto
{
    public int WorkStationId { get; set; }

    public string WorkStationName { get; set; } = string.Empty;

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}

/// <summary>Mirror <c>StationPackingLabelCalibrationRequest</c> (US-38/AC7).</summary>
public class StationPackingLabelCalibrationRequest
{
    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}
