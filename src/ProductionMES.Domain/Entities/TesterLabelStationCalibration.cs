namespace ProductionMES.Domain.Entities;

/// <summary>Chỉnh lệch in tem thiết kế theo từng trạm (US-31/AC6): lệch X/Y (mm, có thể âm) + xoay cả tem 180°. Không FK; mỗi trạm tối đa 1 dòng.</summary>
public class TesterLabelStationCalibration
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}

/// <summary>Log mỗi lần đổi chỉnh lệch trạm (US-31/AC6): người, thời điểm, giá trị cũ -> mới.</summary>
public class TesterLabelCalibrationLog
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public DateTime ChangedAtUtc { get; set; }

    public string? ChangedByUserName { get; set; }

    public decimal OldOffsetXMm { get; set; }

    public decimal OldOffsetYMm { get; set; }

    public bool OldRotate180 { get; set; }

    public decimal NewOffsetXMm { get; set; }

    public decimal NewOffsetYMm { get; set; }

    public bool NewRotate180 { get; set; }
}
