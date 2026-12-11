namespace ProductionMES.Application.DTOs.WorkStations;

/// <summary>DTO trả về cho client, đại diện 1 trạm làm việc (US-04).</summary>
public class WorkStationDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int LineId { get; set; }

    public int StageId { get; set; }

    public bool UseArduino { get; set; }

    public string? ComPort { get; set; }

    public int? BaudRate { get; set; }

    public string? CommandProtocol { get; set; }

    /// <summary>Công tắc runtime "Đang sử dụng máy thông điện" (US-11) — chỉ đọc; đổi qua <c>PUT api/v1/tester/enabled</c>, không qua form quản lý trạm.</summary>
    public bool TesterEnabled { get; set; }

    /// <summary>US-33 AC1: lần thông điện — Lần 1 (in tem) / Lần 2 (quét tem có sẵn). Trạm không có máy luôn Lần 1.</summary>
    public ProductionMES.Domain.Enums.TesterRound TesterRound { get; set; }

    public bool IsActive { get; set; }
}
