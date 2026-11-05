namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror <c>GeneratedTagStatus</c> phía backend (US-29/AC19) — JSON dạng chuỗi.</summary>
public enum GeneratedTagStatus
{
    Pending,
    Confirmed,
    Cancelled,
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
}

/// <summary>Mirror <c>IssueTesterLabelRequest</c> (US-29/AC10).</summary>
public class IssueTesterLabelRequest
{
    public int WorkStationId { get; set; }

    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    public DateTime? TestStartedAt { get; set; }

    public DateTime TestEndedAt { get; set; }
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
}
