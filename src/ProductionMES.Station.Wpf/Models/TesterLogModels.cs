using ProductionMES.Station.Tester.Station;

namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror JSON của <c>SaveTesterGoldenRequest</c> phía backend (US-34 AC3) — <c>POST api/v1/tester/golden</c>.</summary>
public class SaveTesterGoldenRequest
{
    public int WorkStationId { get; set; }

    public string GoldenCrc { get; set; } = string.Empty;

    public int Pins { get; set; }

    public string Nets { get; set; } = string.Empty;

    public string? FirmwareVersion { get; set; }

    public string? BootId { get; set; }
}

/// <summary>
/// Mirror JSON của <c>RecordTesterTestLogRequest</c> phía backend (US-34 AC1/AC2) — <c>POST api/v1/tester/test-logs</c>.
/// <see cref="Result"/> khớp TÊN với <c>TesterTestResult</c> phía backend (JSON dạng chuỗi).
/// </summary>
public class RecordTesterTestLogRequest
{
    public int WorkStationId { get; set; }

    public TesterLogResult Result { get; set; }

    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    public string GoldenCrc { get; set; } = string.Empty;

    public string? Nets { get; set; }

    public string? FirmwareVersion { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime EndedAt { get; set; }

    public string? TagCode { get; set; }

    public string? RejectReason { get; set; }

    /// <summary>US-37 AC10: lý do NG không có mã tem (khớp TÊN với <c>TesterNoTagReason</c> phía backend).</summary>
    public TesterNoTagReason? NoTagReason { get; set; }
}

/// <summary>Mirror JSON của <c>TesterTestLogLookupDto</c> phía backend (US-37 AC8) — <c>GET api/v1/tester/test-logs/lookup</c>.</summary>
public class TesterTestLogLookupDto
{
    public bool Exists { get; set; }

    public string? TagCode { get; set; }

    public TesterNoTagReason? NoTagReason { get; set; }
}

/// <summary>Mirror JSON của <c>TesterGoldenConfirmationStateDto</c> phía backend (US-35) — <c>GET api/v1/tester/golden-confirmation</c>.</summary>
public class TesterGoldenConfirmationStateDto
{
    public bool HasRunningPlan { get; set; }

    public int? ProductionPlanId { get; set; }

    public string Model { get; set; } = string.Empty;

    public string? Revision { get; set; }

    public string? ConfirmedGoldenCrc { get; set; }

    public string? ConfirmedByUserName { get; set; }

    public DateTime? ConfirmedAtUtc { get; set; }
}

/// <summary>Mirror JSON của <c>ConfirmTesterGoldenRequest</c> phía backend (US-35 AC1) — <c>POST api/v1/tester/golden-confirmations</c>.</summary>
public class ConfirmTesterGoldenRequest
{
    public int WorkStationId { get; set; }

    public string GoldenCrc { get; set; } = string.Empty;
}
