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
}
